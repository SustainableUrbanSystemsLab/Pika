using System;
using Grasshopper.Kernel;
namespace PlugInSolar {
public sealed class LegacyEnergyCalculatorComponent:PvEnergyCalculatorComponent {
 public override Guid ComponentGuid=>new Guid("b2eaed5c-05c4-4091-8e17-e286f03b35cf");
 public override GH_Exposure Exposure=>GH_Exposure.hidden;
 protected override bool ChartOutputs=>false;
}
}
