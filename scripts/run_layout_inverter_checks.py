"""Run in Rhino 8 Python 3 ScriptEditor with Grasshopper started."""
from pathlib import Path
import runpy
import System
root = Path(__file__).resolve().parents[1]
build = runpy.run_path(str(root / "scripts/build_in_rhino.py"))["build"]
path = build(root, "PikaChecks_" + System.Guid.NewGuid().ToString("N"), True,
             ["LayoutInverterChecks", "GeometryChecks"])
assembly = System.Reflection.Assembly.LoadFrom(path)
for name in ["LayoutInverterChecks", "GeometryChecks"]:
    print(assembly.GetType(name).GetMethod("Run").Invoke(None, None))
