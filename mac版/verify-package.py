"""Structural, Mach-O page-hash and resource-seal checks; not Apple's codesign/Gatekeeper."""
import hashlib, json, plistlib, posixpath, stat, struct, sys, zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parent
arch=sys.argv[1];label='Apple芯片' if arch=='arm64' else 'Intel芯片'
version=json.loads((ROOT/'app'/'package.json').read_text(encoding='utf-8'))['version']
file=ROOT/'发布'/f'四象限便利贴-v{version}-macOS-{label}.zip'
expected_cpu={'arm64':0x100000c,'x64':0x1000007}[arch]
prefix='四象限便利贴.app/Contents/'
be=lambda b,o:struct.unpack_from('>I',b,o)[0]
machos={};resource_count=0;link_count=0;code_pages=0
with zipfile.ZipFile(file) as z:
    assert z.testzip() is None
    names=set(z.namelist());main=plistlib.loads(z.read(prefix+'Info.plist'))
    assert main['CFBundleShortVersionString']==version
    def resolve(name):
        for _ in range(32):
            parts=name.split('/');changed=False
            for i in range(1,len(parts)+1):
                candidate='/'.join(parts[:i])
                if candidate in names and stat.S_ISLNK(z.getinfo(candidate).external_attr>>16):
                    name=posixpath.normpath(posixpath.join(posixpath.dirname(candidate),z.read(candidate).decode(),*parts[i:]))
                    changed=True;break
            if not changed:return name
        raise AssertionError('symlink cycle')
    assert main['CFBundleIdentifier']=='local.quadrantnotes.desktop'
    assert main['LSMinimumSystemVersion']=='13.0'
    for info in z.infolist():
        mode=info.external_attr>>16
        if stat.S_ISLNK(mode):
            link_count+=1;target=z.read(info).decode();assert not target.startswith('/')
            resolved=resolve(posixpath.normpath(posixpath.join(posixpath.dirname(info.filename),target)))
            assert resolved in names or resolved+'/' in names,(info.filename,target)
            continue
        if info.is_dir():continue
        b=z.read(info)
        if not b.startswith(b'\xcf\xfa\xed\xfe'):continue
        assert struct.unpack_from('<I',b,4)[0]==expected_cpu,info.filename
        commands=struct.unpack_from('<I',b,16)[0];offset=32;signature=None
        for _ in range(commands):
            cmd,size=struct.unpack_from('<II',b,offset)
            if cmd==0x1d:signature=struct.unpack_from('<II',b,offset+8)
            offset+=size
        assert signature,('unsigned',info.filename)
        sig=b[signature[0]:signature[0]+signature[1]];assert be(sig,0)==0xfade0cc0
        blobs={};directories=[]
        for i in range(be(sig,8)):
            kind,at=struct.unpack_from('>II',sig,12+8*i);blob=sig[at:at+be(sig,at+4)];blobs[kind]=blob
            if be(blob,0)==0xfade0c02:directories.append(blob)
        assert directories
        cdhashes=[]
        for cd in directories:
            hash_at,ident_at,special,count,limit=struct.unpack_from('>IIIII',cd,16)
            hash_size,hash_type,platform,shift=struct.unpack_from('>BBBB',cd,36)
            algorithm={1:'sha1',2:'sha256',3:'sha256',4:'sha384'}[hash_type]
            digest=lambda value:hashlib.new(algorithm,value).digest()[:hash_size]
            page=1<<shift if shift else limit
            assert count==(limit+page-1)//page
            for n in range(count):
                assert digest(b[n*page:min(limit,(n+1)*page)])==cd[hash_at+n*hash_size:hash_at+(n+1)*hash_size],('page',info.filename,n)
            code_pages+=count
            for kind in (2,5,7):
                if kind in blobs and kind<=special:
                    assert digest(blobs[kind])==cd[hash_at-kind*hash_size:hash_at-(kind-1)*hash_size],('special',info.filename,kind)
            # Verify Info.plist and CodeResources for executables inside .app/Contents/MacOS.
            if '/Contents/MacOS/' in info.filename:
                contents=info.filename.rsplit('/MacOS/',1)[0]
                for slot,rel in ((1,'Info.plist'),(3,'_CodeSignature/CodeResources')):
                    assert slot<=special
                    assert digest(z.read(contents+'/'+rel))==cd[hash_at-slot*hash_size:hash_at-(slot-1)*hash_size],('sealed',info.filename,rel)
                assert mode&0o111,('not executable',info.filename)
            cdhashes.append(hashlib.new(algorithm,cd).digest()[:20])
        machos[info.filename]=cdhashes
    for name in sorted(names):
        if not name.endswith('/_CodeSignature/CodeResources'):continue
        base=name.rsplit('/_CodeSignature/',1)[0]
        resources=plistlib.loads(z.read(name))
        for rel,entry in resources.get('files2',{}).items():
            target=posixpath.normpath(base+'/'+rel)
            if 'symlink' in entry:
                assert stat.S_ISLNK(z.getinfo(target).external_attr>>16)
                assert z.read(target).decode()==entry['symlink']
            for key,algorithm in (('hash','sha1'),('hash2','sha256')):
                if key in entry:assert hashlib.new(algorithm,z.read(resolve(target))).digest()==entry[key],('resource',target)
            if 'cdhash' in entry:
                candidates=[h for p,hashes in machos.items() if p==target or p.startswith(target+'/') for h in hashes]
                assert entry['cdhash'] in candidates,('nested seal',target)
            resource_count+=1
    for p in (ROOT/'app').rglob('*'):
        if not p.is_file():continue
        rel=p.relative_to(ROOT/'app').as_posix()
        if rel.startswith('node_modules/@koromix/') and not rel.startswith(f'node_modules/@koromix/koffi-darwin-{arch}/'):continue
        target=prefix+'Resources/app/'+rel
        if p.suffix=='.node':
            # Signing changes Mach-O headers and signatures. The page hashes and
            # architecture of the packaged native module were checked above.
            assert target in machos,('native module missing or unsigned',rel)
        else:assert z.read(target)==p.read_bytes(),('source mismatch',rel)
    assert not any('/koffi-win32-' in name or f'/koffi-darwin-{"x64" if arch=="arm64" else "arm64"}/' in name for name in names)
    assert link_count==14
    assert len(machos)>=10
report={'architecture':arch,'minimumMacOS':'13.0','machOFiles':len(machos),'verifiedCodePages':code_pages,'resourceEntries':resource_count,'symlinks':link_count,'sourceMatches':True,'signature':'ad-hoc','appleCodesignVerified':False,'macNativeRun':False}
(ROOT/'发布'/f'校验-{arch}.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False))
