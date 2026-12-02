using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using Rhino;
using Rhino.Geometry;
namespace PlugInSolar {
public enum PikaTemplateKind { Layout, Generation, Full }
public static class PikaTemplates {
 public static readonly string[] Names={"PV Layout","PV Generation · through DC","Full Energy & Bill"};
 public static readonly string[] Descriptions={
  "Choose a PV panel → build panel → generate candidate layout.\nIncludes mounting surface, obstacles, tilt/gap/setback sliders and instructions.",
  "Layout → weather → DC energy → exposure map + Results Viewer.\nSupply an EPW file and geometry, then switch Run on. Map colors indicate irradiation, not electrical energy.",
  "Layout + DC → inverter configuration → AC → household balance → bill.\nChoose a household, load its profile, review Grid Rules and tariff, then inspect all results in one Viewer."};
 public static List<IGH_DocumentObject> Build(PikaTemplateKind kind,bool example,UnitSystem units) {
  if(!Enum.IsDefined(typeof(PikaTemplateKind),kind))throw new ArgumentOutOfRangeException(nameof(kind));
  var all=new List<IGH_DocumentObject>();var stage=new List<Guid>();
  T Add<T>(T o,float x,float y) where T:IGH_DocumentObject {o.CreateAttributes();o.Attributes.Pivot=new PointF(x,y);o.Attributes.PerformLayout();all.Add(o);stage.Add(o.InstanceGuid);return o;}
  void Note(string text,float x,float y){Add(new GH_Scribble{Text=text,Font=new Font(FontFamily.GenericSansSerif,12)},x,y);}
  void Group(string title){var g=new GH_Group{NickName=title,Colour=Color.FromArgb(65,84,146,132)};g.CreateAttributes();foreach(var id in stage)g.AddObject(id);all.Add(g);stage.Clear();}
  IGH_Param Input(GH_Component c,string name)=>c.Params.Input.Single(p=>p.Name==name);
  IGH_Param Output(GH_Component c,string name)=>c.Params.Output.Single(p=>p.Name==name);
  void Wire(GH_Component a,string output,GH_Component z,string input){var s=Output(a,output);var d=Input(z,input);if(s.Type!=d.Type)throw new InvalidOperationException("Template port type mismatch: "+output+" → "+input);d.AddSource(s);}
  void Param(IGH_Param a,GH_Component z,string input)=>Input(z,input).AddSource(a);
  void Slider(string name,double min,double max,double value,GH_Component dest,string input,float x,float y,int decimals=2){var s=Add(new GH_NumberSlider(),x,y);s.NickName=name;s.Slider.Minimum=(decimal)min;s.Slider.Maximum=(decimal)max;s.Slider.DecimalPlaces=decimals;s.SetSliderValue((decimal)value);Param(s,dest,input);}
  Note("PIKA / "+Names[(int)kind]+"\nRead numbered groups from left to right. Components and wires are editable.\n"+(example?"Example roof: 6 × 4 m, converted to Rhino document units. Replace it for your project.":"Supply your mounting surface before calculating. Sliders use meters and degrees.")+"\nKeep DC Run off while setting up. Undo removes the entire inserted template.",40,0);
  Group("START HERE");
  var panel=Add(new SelectPvPanelComponent(),180,260);
  var geometry=Add(new PvGeometryGeneratorComponent(),640,260);
  var layout=Add(new PvCandidateLayoutComponent(),1150,430);
  Note("01 / PANEL & GEOMETRY\nClick 'Pick product…' on Select PV Panel.\nChoose the module first; its dimensions feed Build PV Panel.",40,110);
  Note("Right-click Mounting Surface → Set one surface.\nUse a planar face; check its outward normal.\nShading Obstacles: optional, right-click → Set multiple Breps.\nDo not include the mounting face itself as an obstacle.",400,570);
  var surface=Add(new Param_Surface{NickName="Mounting Surface"},660,470);
  if(example){double scale=RhinoMath.UnitScale(UnitSystem.Meters,units);if(!double.IsFinite(scale)||scale<=0||units==UnitSystem.None)throw new ArgumentException("Set Rhino model units before inserting example geometry.");surface.PersistentData.Append(new GH_Surface(new PlaneSurface(Plane.WorldXY,new Interval(0,6*scale),new Interval(0,4*scale))));}
  Param(surface,layout,"Mounting Surface");var obstacles=Add(new Param_Brep{NickName="Shading Obstacles (optional)"},660,520);Param(obstacles,layout,"Building and Obstacles");
  Wire(panel,"Panel Dimensions",geometry,"Panel Dimensions");Wire(geometry,"Panel Template",layout,"Panel Template");
  Slider("Tilt from surface (deg)",-80,80,20,layout,"Tilt from Surface",650,740,0);
  Slider("Column gap (m)",0,2,.1,layout,"Column Gap",650,790);
  Slider("Row gap (m)",0,3,.2,layout,"Row Gap",650,840);
  Slider("Mounting offset (m)",0,1,.05,layout,"Mounting Offset",650,890);
  Slider("Edge setback (m)",0,1,.1,layout,"Edge Setback",650,940);
  Note("Inspect Candidate Panels and Panel Count.\nRight-click Candidate Layout to flip the mounting direction.\nThis is geometric placement, not energy optimization.",1000,720);
  Group("01 / PV layout");
  if(kind==PikaTemplateKind.Layout)return all;
  Note("02 / WEATHER & DC\nEPW file: right-click the path parameter → Set one file path.\nCheck geometry, North and grid size; then double-click DC Run.\nSet Run back to False before editing a large layout.",1450,110);
  var weather=Add(new PvWeatherComponent(),1720,320);
  var epw=Add(new Param_FilePath{NickName="EPW weather file"},1460,320);Param(epw,weather,"EPW");
  var dc=Add(new PvEnergyCalculatorComponent(),2200,470);
  Wire(layout,"Candidate Layout",dc,"PV Layout");Wire(panel,"Module Specifications",dc,"Module Specifications");Wire(weather,"Weather",dc,"Weather");
  var extra=Add(new Param_Brep{NickName="Additional shading (optional)"},1700,590);Param(extra,dc,"Additional Context");
  Note("Layout obstacles already pass to DC automatically.\nUse Additional shading only for extra context.",1470,630);
  var run=Add(new GH_BooleanToggle{NickName="DC Run — start after setup",Value=false},1720,760);Param(run,dc,"Run");
  Slider("North clockwise (deg)",0,360,0,dc,"North",1720,820,0);Slider("Solar exposure grid size (m)",.05,1,.1,dc,"Grid Size",1720,880);
  var losses=Add(new PvLossAssumptionsComponent(),2200,850);Wire(losses,"Losses",dc,"Losses");Group("02 / Weather and DC energy");
  var exposure=Add(new PvExposureMapComponent(),2720,280);Wire(dc,"Solar Exposure Results",exposure,"Solar Exposure Results");
  var viewer=Add(new PikaResultsViewerComponent(),2720,650);Wire(dc,"Viewer Data",viewer,"Viewer Data");
  Note("03 / CHECK RESULTS\nExposure Map colors = incident irradiation (kWh/m²).\nDC energy = electricity (kWh); these are different quantities.\nAfter calculation, click 'Open Results Viewer…'.\nPick a source, metric and time period; use Table for exact values.",2500,100);
  Group("03 / Results and irradiation map");
  if(kind==PikaTemplateKind.Generation)return all;
  Note("04 / INVERTER & AC\nClick 'Pick product…' to choose an inverter.\nCheck Compatibility Report and Electrical Config validation.\nThe default mapping uses one panel per MPPT.\nAC Power Data goes to Energy Balance; Viewer Data goes to Viewer.",40,1160);
  var inverter=Add(new SelectInverterComponent(),240,1410);var config=Add(new PvElectricalConfigComponent(),790,1410);var ac=Add(new PvAcCalculatorComponent(),1280,1410);
  Wire(panel,"Module Specifications",inverter,"Module Specifications");Wire(layout,"Candidate Layout",config,"PV Layout");Wire(panel,"Module Specifications",config,"Module Specifications");Wire(inverter,"Inverter Specifications",config,"Inverter Specifications");Wire(config,"Electrical Config",ac,"Electrical Config");Wire(dc,"DC Results",ac,"DC Results");Wire(losses,"Losses",ac,"Losses");Wire(ac,"Viewer Data",viewer,"Viewer Data");Group("04 / AC conversion");
  Note("05 / HOUSEHOLD\n1. Click 'Prepare household catalog…'; wait until ready.\n2. Click 'Pick household model…'; select a ResStock household.\n3. Click 'Load profiles' on Pika Load ResStock Profile; wait for Ready.\nAutoLoad starts False. Loading needs internet or cached files.\nDemand Profile carries consumption and time together.",40,1750);
  var select=Add(new ResStockSelectComponent(),240,2010);var load=Add(new ResStockLoadComponent(),790,2010);Wire(select,"Models",load,"Models");Wire(load,"Viewer Data",viewer,"Viewer Data");Group("05 / Household selection and loading");
  Note("06 / BALANCE & BILL\nClick the Grid Rules button; choose and review your scenario.\nCheck export limits, tariff and missing prices.\nResStock and EPW may represent different weather years; read Status.\nViewer: choose Balance or Bill; inspect assumptions in Notes.",1510,1750);
  var rules=Add(new HouseholdGridRulesComponent(),1730,2040);var balance=Add(new HouseholdEnergyBalanceComponent(),2240,1960);var bill=Add(new HouseholdBillCalculatorComponent(),2780,1960);
  Wire(load,"Demand Profile",balance,"Demand Profile");Wire(ac,"AC Power Data",balance,"AC Power Data");Wire(rules,"GridRules",balance,"GridRules");Wire(balance,"Report",bill,"EnergyReport");Wire(rules,"Tariff",bill,"LocalTariff");Wire(balance,"Viewer Data",viewer,"Viewer Data");Wire(bill,"Viewer Data",viewer,"Viewer Data");Group("06 / Household balance and electricity bill");
  return all;
 }
 public static List<IGH_DocumentObject> Insert(GH_Document doc,PikaTemplateKind kind,bool example,UnitSystem units) {
  var objects=Build(kind,example,units);float bottom=doc.Objects.Count==0?0:doc.Objects.Max(o=>{o.Attributes.PerformLayout();return o.Attributes.Bounds.Bottom;})+180;
  foreach(var o in objects.Where(o=>!(o is GH_Group))){var p=o.Attributes.Pivot;o.Attributes.Pivot=new PointF(p.X,p.Y+bottom);o.Attributes.ExpireLayout();}
  var added=new List<IGH_DocumentObject>();
  try {foreach(var o in objects){doc.AddObject(o,false);added.Add(o);}doc.UndoUtil.RecordAddObjectEvent("Insert Pika "+Names[(int)kind],objects);}
  catch {foreach(var o in added.AsEnumerable().Reverse())doc.RemoveObject(o,false);throw;}
  doc.DeselectAll();foreach(var o in objects)o.Attributes.Selected=true;return objects;
 }
}
}
