"""Optional source rebuild using Rhino 8's bundled Python and C# compiler.
In Rhino ScriptEditor, open this saved file as Python 3 and Run. Start Grasshopper first.
The repository root is discovered from this script's scripts/ folder.
"""
from pathlib import Path
import os
from datetime import datetime
from uuid import uuid4
import System
from System import Array,Func
from System.IO import File,Stream
# Ensure Rhino's bundled compiler is loaded even in a fresh ScriptEditor session.
rhino_resources=Path(System.Type.GetType('Rhino.RhinoApp, RhinoCommon').Assembly.Location).parent
for compiler_dll in ['Microsoft.CodeAnalysis.dll','Microsoft.CodeAnalysis.CSharp.dll']:
    System.Reflection.Assembly.LoadFrom(str(rhino_resources/compiler_dll))
from Microsoft.CodeAnalysis import MetadataReference,SyntaxTree,OutputKind,OptimizationLevel,ResourceDescription
from Microsoft.CodeAnalysis.CSharp import CSharpCompilation,CSharpCompilationOptions,CSharpSyntaxTree

def build(package_root,output_name='Pika',with_tests=False,test_names=None):
    root=Path(package_root);src=root/'src/Pika';out=root/'build'/('pika-'+datetime.now().strftime('%Y%m%d-%H%M%S')+'-'+uuid4().hex[:8]);out.mkdir(parents=True,exist_ok=True)
    print('Collecting compiler references',flush=True)
    paths=set(str(System.AppContext.GetData('TRUSTED_PLATFORM_ASSEMBLIES')).split(os.pathsep))
    for name in ['RhinoCommon.dll','Rhino.UI.dll','Eto.dll','System.Drawing.Common.dll','System.Windows.Forms.dll','System.Windows.Forms.Primitives.dll']:
        paths.add(str(rhino_resources/name))
    resources_root=Path('/Applications/Rhino 8.app/Contents/Frameworks/RhCore.framework/Resources')
    for name in ['Grasshopper.dll','GH_IO.dll']:paths.add(str(resources_root/'ManagedPlugIns/GrasshopperPlugin.rhp'/name))
    dependencies=root/'build/resstock-dependencies'
    if not dependencies.exists(): dependencies=Path('/Users/igayeon/Documents/GitHub/Pika/build/resstock-dependencies')
    if not (dependencies/'Parquet.dll').is_file():
        raise RuntimeError('Run scripts/restore_resstock_dependencies.py before the Rhino build.')
    paths.update(str(p) for p in dependencies.glob('*.dll'))
    paths.add(str(rhino_resources/'Eto.dll'))
    paths.add(str(rhino_resources/'Rhino.UI.dll'))
    unique_refs={Path(p).name.lower():p for p in paths if Path(p).is_file() and not p.endswith('.gha')}
    unique_refs.update({p.name.lower():str(p) for p in dependencies.glob('*.dll')})
    refs=[MetadataReference.CreateFromFile(p) for p in unique_refs.values()]
    trees=[CSharpSyntaxTree.ParseText(File.ReadAllText(str(p)),path=str(p)) for p in sorted(src.rglob('*.cs')) if not {'obj','bin'}&set(p.relative_to(src).parts)]  # an SDK build leaves generated .cs under obj/
    if with_tests:
        for check in sorted((root/'tests').glob('*Checks.cs')):
            if test_names is not None and check.stem not in test_names: continue
            trees.append(CSharpSyntaxTree.ParseText(File.ReadAllText(str(check))))
    resources=[]
    def resource(path):return ResourceDescription('PlugInSolar.Assets.'+path.name,Func[Stream](lambda:File.OpenRead(str(path))),True)
    for p in sorted((src/'Assets').glob('*-24.png')):resources.append(resource(p))
    resources.append(resource(src/'Assets/grid-rules.csv'))
    resources.append(resource(src/'Assets/eia-residential.json'))
    resources.append(resource(src/'Assets/results-viewer.html'))
    comp=CSharpCompilation.Create(output_name).WithOptions(CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithOptimizationLevel(OptimizationLevel.Release)).AddSyntaxTrees(Array[SyntaxTree](trees)).AddReferences(Array[MetadataReference](refs))
    target=out/(output_name+('.dll' if with_tests else '.gha'));staged=target.with_name(target.name+'.new')
    stream=File.Create(str(staged))
    try:result=comp.Emit(stream,manifestResources=Array[ResourceDescription](resources))
    finally:stream.Dispose()
    errors=[str(d) for d in result.Diagnostics if str(d.Severity)=='Error']
    if not result.Success:
        staged.unlink(missing_ok=True);raise RuntimeError('\n'.join(errors))
    os.replace(str(staged),str(target))
    # Explicit byte copies avoid incomplete cloud copyfile clones; publish atomically.
    def copy_verified(source,destination):
        data=source.read_bytes()
        if not data: raise RuntimeError('Empty build dependency: '+str(source))
        destination.parent.mkdir(parents=True,exist_ok=True)
        temp=destination.with_name(destination.name+'.new');temp.write_bytes(data)
        os.replace(str(temp),str(destination))
    for helper in (root/'python').glob('*.py'):copy_verified(helper,out/helper.name)
    for dependency in dependencies.glob('*.dll'):copy_verified(dependency,out/dependency.name)
    for dependency in (dependencies/'runtimes').rglob('*'):
        if dependency.is_file():copy_verified(dependency,out/'runtimes'/dependency.relative_to(dependencies/'runtimes'))
    print('Built:',target)
    print('Compiler runtime:',System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription)
    return str(target)

if __name__=='__main__':
    # Rhino ScriptEditor supplies the saved file's path as __file__.
    build(Path(__file__).resolve().parents[1])
