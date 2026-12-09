"""Prepare a macOS bundle ZIP without losing original Unix modes/symlinks."""
import io, json, plistlib, stat, sys, zipfile
from pathlib import Path
from PIL import Image, ImageDraw
ROOT=Path(__file__).resolve().parent
version=json.loads((ROOT/'app'/'package.json').read_text(encoding='utf-8'))['version']
arch=sys.argv[1]
assert arch in ('arm64','x64')
out=ROOT/'build'; out.mkdir(exist_ok=True)
icon=Image.new('RGBA',(1024,1024))
draw=ImageDraw.Draw(icon)
draw.rounded_rectangle((65,65,959,959),radius=210,fill='#405849')
for box,color in zip([(223,223,473,473),(551,223,801,473),(223,551,473,801),(551,551,801,801)],['#dfb0a7','#b7d1b9','#ead4a1','#c2c3d6']):
    draw.rounded_rectangle(box,radius=42,fill=color)
icon.save(out/'quadrant.icns',format='ICNS')
icon.resize((256,256)).save(out/'quadrant.png')
appname='四象限便利贴.app'
prefix=appname+'/Contents/'
with zipfile.ZipFile(ROOT/'tools'/f'electron-v45.0.0-darwin-{arch}.zip') as src, zipfile.ZipFile(out/f'unsigned-{arch}.zip','w',compression=zipfile.ZIP_STORED) as dest:
    for original in src.infolist():
        if not original.filename.startswith('Electron.app/'): continue
        name=original.filename.replace('Electron.app/',appname+'/',1)
        if name==prefix+'Resources/default_app.asar':continue
        info=zipfile.ZipInfo(name,date_time=original.date_time)
        info.external_attr=original.external_attr; info.create_system=3
        data=src.read(original)
        if name==prefix+'Info.plist':
            p=plistlib.loads(data)
            p.update(CFBundleDisplayName='四象限便利贴',CFBundleName='四象限便利贴',CFBundleIdentifier='local.quadrantnotes.desktop',CFBundleShortVersionString=version,CFBundleVersion=version.replace('.',''),CFBundleIconFile='quadrant.icns',LSApplicationCategoryType='public.app-category.productivity',NSHumanReadableCopyright='四象限便利贴',CFBundleDevelopmentRegion='zh_CN',CFBundleLocalizations=['zh_CN','en'])
            for key in list(p):
                if key.startswith(('NSAudio','NSBluetooth','NSCamera','NSMicrophone')) or key=='ElectronAsarIntegrity':p.pop(key)
            data=plistlib.dumps(p)
            print(json.dumps({'arch':arch,'minimumMacOS':p['LSMinimumSystemVersion'],'bundleId':p['CFBundleIdentifier']},ensure_ascii=False))
        elif name.endswith('.app/Contents/Info.plist') and '/Frameworks/' in name:
            p=plistlib.loads(data)
            helper=name.split('/Contents/Frameworks/')[1].split('.app/')[0]
            p['CFBundleExecutable']=helper
            p['CFBundleIdentifier']=p['CFBundleIdentifier'].replace('com.github.Electron','local.quadrantnotes.desktop')
            data=plistlib.dumps(p)
        dest.writestr(info,data)
    def add_file(name,data):
        entry=zipfile.ZipInfo(name);entry.create_system=3;entry.external_attr=(stat.S_IFREG|0o644)<<16;dest.writestr(entry,data)
    add_file(prefix+'Resources/quadrant.icns',(out/'quadrant.icns').read_bytes())
    for file in sorted((ROOT/'app').rglob('*')):
        rel=file.relative_to(ROOT/'app').as_posix()
        if rel.startswith('node_modules/@koromix/') and not rel.startswith(f'node_modules/@koromix/koffi-darwin-{arch}/'):continue
        if file.is_file():add_file(prefix+'Resources/app/'+file.relative_to(ROOT/'app').as_posix(),file.read_bytes())
    for name in ('LICENSE','LICENSES.chromium.html'):
        if name in src.namelist():add_file(prefix+'Resources/'+name,src.read(name))
entitlements={'com.apple.security.cs.allow-jit':True,'com.apple.security.cs.allow-unsigned-executable-memory':True,'com.apple.security.cs.disable-library-validation':True}
(out/'entitlements.plist').write_bytes(plistlib.dumps(entitlements))
print(out/f'unsigned-{arch}.zip')
