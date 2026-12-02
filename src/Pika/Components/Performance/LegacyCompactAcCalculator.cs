using System;
using Grasshopper.Kernel;
namespace PlugInSolar {
public sealed class LegacyCompactAcCalculatorComponent:PvAcCalculatorComponent {
 public override Guid ComponentGuid=>new Guid("abe10a84-1999-4c35-b2dc-3fb93b84f1f1");
 public override GH_Exposure Exposure=>GH_Exposure.hidden;
 protected override bool ReorderedOutputs=>false;
 protected override bool ChartOutputs=>false;
}
}
