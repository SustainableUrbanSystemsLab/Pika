"""Run reuse, exposure selection, graph, layout and geometry checks inside Rhino Python 3."""
from pathlib import Path
import runpy
import System
root = Path(__file__).resolve().parents[1]
names = ['CapacityChecks', 'GenerationGraphChecks', 'LayoutInverterChecks', 'GeometryChecks']
build = runpy.run_path(str(root / 'scripts/build_in_rhino.py'))['build']
path = build(root, 'PikaCapacityChecks_' + System.Guid.NewGuid().ToString('N'), True, names)
assembly = System.Reflection.Assembly.LoadFrom(path)
for name in names:
    print(assembly.GetType(name).GetMethod('Run').Invoke(None, None))
