"""Prune reproducible Pika build directories; keep active and rollback builds."""
from pathlib import Path
import json,re,shutil
ROOT=Path(__file__).resolve().parents[1]
REPO=Path('/Users/igayeon/Documents/GitHub/Pika')
def cleanup(active,rollback,apply=False):
 keep={Path(active).resolve(),Path(rollback).resolve()}
 # Retain every path selected by any Rhino-version Grasshopper link.
 for link in (Path.home()/'Library/Application Support/McNeel/Rhinoceros').glob('*/Plug-ins/*/Libraries/*.ghlink'):
  try:
   for line in link.read_text().splitlines():
    if line.strip():keep.add(Path(line.strip()).expanduser().resolve())
  except (OSError,UnicodeError):pass
 build_file=ROOT/'latest-ui-fix-build.txt'
 if build_file.exists():keep.add(Path(build_file.read_text().strip()).parent.resolve())
 removed=[];skipped=[]
 for base in [REPO/'build',Path.home()/'Library/Application Support/Pika/builds',ROOT/'build']:
  if not base.exists():continue
  for folder in base.iterdir():
   if not folder.is_dir() or folder.is_symlink() or not folder.name.startswith('pika-') or folder.resolve() in keep:continue
   # Only folders containing a compiled plugin and known build output types.
   if not list(folder.glob('*.gha')) and not list(folder.glob('Pika*Checks*.dll')):continue
   files=list(folder.rglob('*'))
   if any(p.is_symlink() or (p.is_file() and p.suffix.lower() not in {'.gha','.dll','.py','.json','.so','.dylib','.pdb','.xml','.txt'}) for p in files):
    skipped.append(str(folder));continue
   removed.append(str(folder))
   if apply:shutil.rmtree(folder)
 report={'applied':apply,'removed_builds':removed,'protected':sorted(map(str,keep)),'skipped_unknown_contents':skipped}
 (ROOT/'cleanup-report.json').write_text(json.dumps(report,indent=2))
 print(('Removed' if apply else 'Would remove'),len(removed),'obsolete build directories; active and rollback builds retained.')
 return report
if __name__=='__main__':
 import argparse
 parser=argparse.ArgumentParser();parser.add_argument('--active',required=True);parser.add_argument('--rollback',required=True);parser.add_argument('--apply',action='store_true');args=parser.parse_args();cleanup(args.active,args.rollback,args.apply)
