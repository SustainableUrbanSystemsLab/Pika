using Grasshopper.Kernel;
using System.Linq;
namespace PlugInSolar {
internal static class PikaPortNames {
 public static void Refresh(GH_Component c) {
  foreach(var p in c.Params.Input.Concat(c.Params.Output)) {
   if(p.Name=="Module Specifications" && p.NickName=="Specs") {p.NickName="Module Specs";p.Attributes?.ExpireLayout();}
   if(p.Name=="Inverter Specifications" && p.NickName=="Inverter") {p.NickName="Inverter Specs";p.Attributes?.ExpireLayout();}
  }
  foreach(var p in c.Params.Output) {
   if(p.Name=="Results") Rename(p,"Viewer Data");
   if(c is PvAcCalculatorComponent && p.Name=="AC Results") Rename(p,"AC Power Data");
   if(c is ResStockLoadComponent && p.Name=="Profile") Rename(p,"Demand Profile");
  }
  foreach(var p in c.Params.Input) {
   if(c is PikaResultsViewerComponent && p.Name=="Results") Rename(p,"Viewer Data");
   if(c is HouseholdEnergyBalanceComponent && p.Name=="Demand") Rename(p,"Demand Profile");
   if(c is HouseholdEnergyBalanceComponent && p.Name=="PV_AC") Rename(p,"AC Power Data");
  }
 }
 static void Rename(IGH_Param p,string name){p.Name=name;p.NickName=name;p.Attributes?.ExpireLayout();}
}
}
