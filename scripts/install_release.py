"""Apply checked source changes and select the built plugin for the next Rhino start."""
from pathlib import Path
import hashlib,json,os,runpy,shutil,datetime
root=Path(__file__).resolve().parents[1]
link=Path.home()/'Library/Application Support/McNeel/Rhinoceros/8.0/Plug-ins/Grasshopper (b45a29b1-4343-4035-989e-044e8580d9cf)/Libraries/Pika.ghlink'
expected=str(Path.home()/'Library/Application Support/Pika/builds/pika-catalogs-20261118')
old=link.read_text().strip()
if old!=expected and 'pika-release-20261130' not in old:raise SystemExit('Pika plugin location has changed. No files changed; review '+str(link))
dist=root/'dist'
manifest=json.loads((dist/'SHA256SUMS.json').read_text())
for rel,digest in manifest.items():
 if hashlib.sha256((dist/rel).read_bytes()).hexdigest()!=digest:raise SystemExit('Build integrity check failed: '+rel)
runpy.run_path(str(root/'scripts/apply_release.py'),run_name='__main__')
destination=Path.home()/'Library/Application Support/Pika/builds'/('pika-release-20261130-'+datetime.datetime.now().strftime('%Y%m%d-%H%M%S-%f'))
shutil.copytree(dist,destination)
for rel,digest in manifest.items():
 if hashlib.sha256((destination/rel).read_bytes()).hexdigest()!=digest:raise RuntimeError('Installed file differs: '+rel)
backup=root/'backups';backup.mkdir(exist_ok=True)
(backup/('Pika.ghlink-'+datetime.datetime.now().strftime('%Y%m%d-%H%M%S'))).write_text(old+'\n')
tmp=link.with_name('Pika.ghlink.new');tmp.write_text(str(destination)+'\n');os.replace(tmp,link)
print('Plugin selected:',destination)
print('Save your open documents, then quit and restart Rhino to load the update.')
print('Previous plugin retained:',old)

cleanup=runpy.run_path(str(root/"scripts/cleanup_builds.py"))
cleanup["cleanup"](destination,old,apply=True)
