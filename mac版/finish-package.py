"""Convert signed Linux tar to Finder-compatible ZIP, retaining symlinks/modes."""
import hashlib, json, stat, sys, tarfile, zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parent
arch=sys.argv[1];assert arch in ('arm64','x64')
dest=ROOT/'发布';dest.mkdir(exist_ok=True)
label='Apple芯片' if arch=='arm64' else 'Intel芯片'
version=json.loads((ROOT/'app'/'package.json').read_text(encoding='utf-8'))['version']
output=dest/f'四象限便利贴-v{version}-macOS-{label}.zip'
with tarfile.open(ROOT/'build'/f'signed-{arch}.tar') as source, zipfile.ZipFile(output,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    for m in source:
        assert m.name.startswith('四象限便利贴.app') and '..' not in Path(m.name).parts
        name=m.name.rstrip('/')+('/' if m.isdir() else '')
        info=zipfile.ZipInfo(name);info.create_system=3;info.compress_type=zipfile.ZIP_DEFLATED
        kind=stat.S_IFDIR if m.isdir() else stat.S_IFLNK if m.issym() else stat.S_IFREG
        info.external_attr=(kind|m.mode)<<16
        if m.isdir():info.external_attr|=0x10
        data=b'' if m.isdir() else m.linkname.encode() if m.issym() else source.extractfile(m).read()
        z.writestr(info,data)
    z.write(ROOT/'使用说明-macOS.txt','使用说明-macOS.txt')
checksum=hashlib.sha256(output.read_bytes()).hexdigest()
(dest/(output.name+'.sha256')).write_text(f'{checksum}  {output.name}\n',encoding='utf-8')
print(f'{output} ({output.stat().st_size} bytes)\nSHA256 {checksum}')
