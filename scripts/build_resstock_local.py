"""Compile against installed Rhino's runtime with a supplied SDK csc.dll.
Does not install or replace the active plugin. Intended for local Mac validation.
Usage: python3 scripts/build_resstock_local.py /path/to/dotnet /path/to/sdk/Roslyn/bincore/csc.dll
"""
from pathlib import Path
import subprocess,sys,shutil,platform,tempfile,filecmp
root=Path(__file__).resolve().parents[1]
rhino=Path('/Applications/Rhino 8.app/Contents/Frameworks/RhCore.framework/Resources')
arch='arm64' if platform.machine()=='arm64' else 'x86_64'
runtime=max((rhino/('dotnet/'+arch+'/shared/Microsoft.NETCore.App')).iterdir(),key=lambda p:tuple(int(x) for x in p.name.split('.')))
name=sys.argv[3] if len(sys.argv)>3 else 'Pika'
with_tests=name!='Pika'
filename=name+('.dll' if with_tests else '.gha')
out=root/('build/'+name if with_tests else 'build/resstock-local');out.mkdir(parents=True,exist_ok=True)
deps=root/'build/resstock-dependencies'
refs={p.name:p for p in runtime.glob('*.dll')}
for name in ['RhinoCommon.dll','Rhino.UI.dll','Eto.dll','System.Drawing.Common.dll','System.Windows.Forms.dll','System.Windows.Forms.Primitives.dll']:
 refs[name]=rhino/name
for name in ['Grasshopper.dll','GH_IO.dll']:refs[name]=rhino/'ManagedPlugIns/GrasshopperPlugin.rhp'/name
for p in deps.glob('*.dll'):refs[p.name]=p
scratch=tempfile.TemporaryDirectory(prefix='pika-compile-')
snapshot=Path(scratch.name)
args=['-nologo','-target:library','-optimize+','-out:"'+str(snapshot/filename)+'"']
args+=['-r:"'+str(p)+'"' for p in refs.values()]
for i,p in enumerate((root/'src/Pika').rglob('*.cs')):
 if {'obj','bin'}&set(p.parts):continue
 copy=snapshot/(str(i)+'-'+p.name);copy.write_text(p.read_text());args.append('"'+str(copy)+'"')
if with_tests:
 for test in [root/'tests/ResStockComponentChecks.cs',root/'tests/HouseholdComponentChecks.cs',root/'tests/LayoutInverterChecks.cs',root/'tests/LibraryUpdateChecks.cs']:
  if test.exists():
   copy=snapshot/test.name;copy.write_text(test.read_text());args.append('"'+str(copy)+'"')
args+=['-resource:"'+str(p)+'",PlugInSolar.Assets.'+p.name for p in list((root/'src/Pika/Assets').glob('*-24.png'))+[root/'src/Pika/Assets/grid-rules.csv',root/'src/Pika/Assets/eia-residential.json']]
response=out/'build.rsp';response.write_text('\n'.join(args))
subprocess.run([sys.argv[1],sys.argv[2],'@'+str(response)],check=True)
shutil.copy2(snapshot/filename,out/filename)
scratch.cleanup()
def copy_dependency(source,target):
 if Path(target).exists() and filecmp.cmp(source,target,shallow=False):return str(target)
 return shutil.copy2(source,target)
for p in deps.glob('*.dll'):copy_dependency(p,out/p.name)
if (deps/'runtimes').exists():shutil.copytree(deps/'runtimes',out/'runtimes',dirs_exist_ok=True,copy_function=copy_dependency)
for p in (root/'python').glob('*.py'):shutil.copy2(p,out/p.name)
print(out/filename)
