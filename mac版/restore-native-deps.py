"""Restore SHA-512-locked Koffi packages; --download fetches missing archives."""
import argparse, base64, hashlib, json, tarfile, urllib.request
from pathlib import Path, PurePosixPath
ROOT=Path(__file__).resolve().parent
parser=argparse.ArgumentParser()
parser.add_argument('--download',action='store_true',help='Download missing locked packages from npm')
args=parser.parse_args()
for record in json.loads((ROOT/'tools/koffi/manifest.json').read_text(encoding='utf-8-sig')):
    archive=ROOT/'tools/koffi'/record['file']
    if not archive.exists() and args.download:
        assert record['url'].startswith('https://registry.npmjs.org/')
        with urllib.request.urlopen(record['url'],timeout=60) as response:
            data=response.read(32*1024*1024+1)
        assert len(data)<=32*1024*1024
        integrity='sha512-'+base64.b64encode(hashlib.sha512(data).digest()).decode()
        assert integrity==record['integrity'],('download integrity',record['name'])
        archive.parent.mkdir(parents=True,exist_ok=True)
        archive.write_bytes(data)
    integrity='sha512-'+base64.b64encode(hashlib.sha512(archive.read_bytes()).digest()).decode()
    assert integrity==record['integrity'],('package integrity',record['name'])
    target=ROOT/'app/node_modules'/record['name']
    with tarfile.open(archive) as source:
        for member in source:
            parts=PurePosixPath(member.name).parts
            assert parts and parts[0]=='package' and '..' not in parts
            assert not member.issym() and not member.islnk()
            dest=target.joinpath(*parts[1:])
            if member.isfile():
                dest.parent.mkdir(parents=True,exist_ok=True)
                dest.write_bytes(source.extractfile(member).read())
    print(record['name'],record['version'],'integrity verified')
