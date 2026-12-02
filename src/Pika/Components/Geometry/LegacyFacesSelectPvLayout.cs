using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Globalization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
namespace PlugInSolar {
public sealed class LegacyFacesSelectPvLayoutComponent:GH_Component {
 public LegacyFacesSelectPvLayoutComponent():base("Select PV Layout","Select Layout","Select panels using a strict minimum period energy and/or excluded IDs. Original IDs are retained in Panel DC Energy and grouped data. Energy outputs filter the original simulation; they do not recalculate shading. Capture the selected layout, then rerun PV Energy Calculator for final results.","Pika","01 Geometry"){}
 public override Guid ComponentGuid=>new Guid("cefc66ad-a547-48b8-9202-e52c0cf6bd9f");
 public override GH_Exposure Exposure=>GH_Exposure.hidden;
 protected override Bitmap Icon=>Assets.Icon("02_Pika_Build_PV_Panel");
 protected override void RegisterInputParams(GH_InputParamManager p){
  p.AddGenericParameter("Candidate Layout","Layout","Original layout used to calculate DC Results. IDs and geometry must match; order may differ.",GH_ParamAccess.item);
  p.AddGenericParameter("DC Results","DC","PV Energy Calculator grouped DC Results, not Panel DC Energy text. Includes hourly W, interval duration, IDs and module specifications.",GH_ParamAccess.item);
  int i=p.AddNumberParameter("Minimum Panel Energy","Min kWh","Optional kWh per panel over the supplied simulation period (not necessarily a year). Exclude values strictly BELOW this limit; equal values stay. Empty disables this condition.",GH_ParamAccess.item);p[i].Optional=true;
  i=p.AddTextParameter("Exclude Panel IDs","Exclude","Optional exact original IDs, one per list item. These are excluded in addition to the energy condition. Unknown IDs produce an error; retained IDs are never renumbered.",GH_ParamAccess.list);p[i].Optional=true;
 }
 protected override void RegisterOutputParams(GH_OutputParamManager p){
  p.AddGenericParameter("Selected Layout","Layout","Selected geometry, original IDs, units and inherited context. Connect to PV Layout Snapshot or PV Energy Calculator → PV Layout.",GH_ParamAccess.item);
  p.AddBrepParameter("Selected Panels","Panels","Selected panel solids; standard Grasshopper Brep output supports Bake. Bake alone does not preserve the full calculation package.",GH_ParamAccess.list);
  p.AddBrepParameter("Analysis Faces","Faces","Selected panels’ full rectangular front analysis surfaces in document units, in the same order as Selected Panels and Panel DC Energy. Original IDs are retained in Selected Layout. These are not measured active-cell areas; supports Bake.",GH_ParamAccess.list);
  p.AddIntegerParameter("Panel Count","Count","Number of retained panels.",GH_ParamAccess.item);
  p.AddNumberParameter("Total Panel Area","Area","Total retained front analysis area in m², not projected ground area.",GH_ParamAccess.item);
  p.AddNumberParameter("Total DC Energy","DC kWh","Sum of retained panels' ORIGINAL simulation energy, kWh over the supplied period. Not a new shading calculation.",GH_ParamAccess.item);
  p.AddTextParameter("Panel DC Energy","Panel DC","Original ID: energy kWh, one item per retained panel. IDs are preserved, never renumbered. Values come from the original simulation.",GH_ParamAccess.list);
  p.AddGenericParameter("Selected DC Results","DC Results","Structured filtered hourly DC results for PV AC Calculator or Compare Inverter Options. Retains module, timestamps, soiling and original IDs, and flags that removal shading was not recalculated.",GH_ParamAccess.item);
  p.AddTextParameter("Selection Report","Report","Human-readable selection reasons, period and calculation status. This text is NOT an AC-calculator input.",GH_ParamAccess.item);
 }
 protected override void SolveInstance(IGH_DataAccess da){foreach(var o in Params.Output)o.ClearData();try{
  IGH_Goo l=null,d=null;if(!da.GetData(0,ref l)||!da.GetData(1,ref d))return;
  double v=0;bool has=da.GetData(2,ref v);if(!has&&Params.Input[2].SourceCount>0)throw new ArgumentException("Connected Minimum Panel Energy is empty or invalid.");
  var exclude=new List<string>();da.GetDataList(3,exclude);
  var selected=PvLayoutSelection.Select(PvPanelCatalog.Unwrap<PvCandidateLayoutData>(l),PvPanelCatalog.Unwrap<PvDcData>(d).Data,has?(double?)v:null,exclude,out var dc,out var report);
  var energy=dc.PanelPowerW.Select(x=>x.Sum()*dc.StepHours/1000).ToArray();
  da.SetData(0,selected);da.SetDataList(1,selected.Value.Layout.Panels);da.SetDataList(2,selected.Value.Layout.Faces);da.SetData(3,dc.PanelIds.Length);da.SetData(4,selected.Value.Layout.AreaM2);da.SetData(5,energy.Sum());da.SetDataList(6,energy.Select((e,i)=>dc.PanelIds[i]+": "+e.ToString("0.###",CultureInfo.InvariantCulture)+" kWh"));da.SetData(7,new PvDcData(dc));da.SetData(8,report);Message=dc.PanelIds.Length+" selected";
 }catch(Exception e){Message=null;AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
}
}
