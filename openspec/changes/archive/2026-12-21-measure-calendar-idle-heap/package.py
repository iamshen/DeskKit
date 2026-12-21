import sys,zipfile,hashlib,json,subprocess
from pathlib import Path
p=Path(__file__).parent
base=Path('../DeskKit/publish/DeskKit-e2d938c-win-x64-portable.zip')
meta={}
with zipfile.ZipFile(base) as orig:
 data={n:orig.read(n) for n in orig.namelist()}
for arm in ['baseline','candidate']:
 msi=p/'input'/(arm+'.msi')
 if arm=='candidate':
  other=(p/'app/DeskKit.exe').read_bytes()
  assert other!=data['DeskKit.exe']
  data['DeskKit.exe']=other
  dest=p/'candidate.zip'
  with zipfile.ZipFile(dest,'x',zipfile.ZIP_DEFLATED) as z:
   for n,v in data.items():z.writestr(n,v)
  subprocess.run([sys.executable,'scripts/package-installer.py','--version','1.0.16','--wix',p.parent/'DeskKit-build-wix4/wix.exe','--portable',dest,'--output',msi],check=True)
 hashes={k+'_sha256':hashlib.sha256(data[n]).hexdigest() for k,n in zip(['exe','cli','guard','sqlite'],['DeskKit.exe','deskkit-cli.exe','DeskKit.Guard.exe','e_sqlite3.dll'])}
 hashes['msi_sha256']=hashlib.sha256(msi.read_bytes()).hexdigest()
 meta[arm]=hashes
(p/'input/payloads.json').write_text(json.dumps(meta,indent=2)+'\n')
