using System;
using System.Drawing;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Grasshopper.Kernel.Parameters;
namespace PlugInSolar {
public sealed class PvInverterAdvanced {
 public double? ChannelPowerLimitW {get;set;}
 public bool PartialInputVerified {get;set;}
 public double AcVoltage {get;set;}
 public double FrequencyHz {get;set;}
}
public sealed class SelectInverterComponent:GH_Component {
 string selected=PvInverterCatalog.DefaultId;LibraryItem snapshot;ProductInputs presentation;
 public SelectInverterComponent():base("Pika Select Inverter","Inverter","Select a catalog product using the dropdown or Product ID, or define a custom inverter. Custom mode overrides Product ID; otherwise a connected ID overrides the dropdown. Catalog fields are loaded automatically. Module Specifications enables preliminary STC screening, not installation approval. Right-click → Custom advanced inputs for MPPT count, short-circuit limit and optional model settings. String inverter simulation is not yet supported.","Pika", "01 Inputs"){ShowAdvanced(true,false);presentation=new ProductInputs(this,"Module Specifications");presentation.Set(false,false);}
 public override Guid ComponentGuid=>new Guid("af3833c7-ed52-4ce4-a134-b0389eff0716");
 protected override Bitmap Icon=>Assets.Icon("01_Pika_Select_Inverter");
 
 protected override void RegisterInputParams(GH_InputParamManager p){
  int i=p.AddTextParameter("Product ID","ID","Exact catalog ID, e.g. EZ1-LV. Optional; overrides dropdown unless Custom Inverter is True. Unknown or blank supplied IDs are errors.",GH_ParamAccess.item);p[i].Optional=true;
  p.AddBooleanParameter("Custom Inverter","Custom","False loads all ratings from the product catalog. True ignores Product ID and requires the six custom numeric ratings below.",GH_ParamAccess.item,false);
  p.AddTextParameter("Inverter Type","Type","Custom mode: Microinverter or String inverter. Only one module per independent microinverter MPPT is simulated in this release. String type can be described but cannot be used in AC calculation.",GH_ParamAccess.item,"Microinverter");
  string[] names={"AC Rated Power","Nominal Efficiency","Maximum DC Voltage","MPPT Minimum Voltage","MPPT Maximum Voltage","Maximum Operating Current"};
  string[] help={"Continuous output per PHYSICAL inverter, W; not per panel/channel. VA ratings assume unity power factor.","Model conversion efficiency, percent. PVWatts generic part-load curve uses this value; do not confuse MPPT efficiency with conversion efficiency.","Absolute maximum input DC voltage, V; compare against cold string Voc for final design (only STC is checked here).","Minimum tracking voltage, V. Panel/string Vmp must be within the tracking window.","Maximum tracking voltage, V; must not exceed absolute maximum DC voltage.","Maximum operating current per independent MPPT, A. Multiple equal channels use this same limit; current limiting is not dynamically modeled."};
  for(int j=0;j<names.Length;j++){i=p.AddNumberParameter(names[j],names[j],help[j]+" Required only in custom mode.",GH_ParamAccess.item);p[i].Optional=true;}
  i=p.AddGenericParameter("Module Specifications","Module Specs","Optional Select PV Panel output for preliminary STC voltage/current screening. A failed pairing is explained in Compatibility Report; product specifications remain available for inspection.",GH_ParamAccess.item);p[i].Optional=true;
 }
 protected override void RegisterOutputParams(GH_OutputParamManager p){
  p.AddGenericParameter("Inverter Specifications","Inverter Specs","Structured product and channel ratings. Connect to PV Electrical Config. This output alone does not certify module compatibility.",GH_ParamAccess.item);
  p.AddTextParameter("Product","Product","Manufacturer, exact model, AC output rating/voltage, MPPT count and DC tracking range.",GH_ParamAccess.item);
  p.AddTextParameter("Available Products","Catalog","Stable supported catalog IDs, usable as Product ID input. See dropdown for ratings; regional AC versions are distinct.",GH_ParamAccess.list);
  p.AddTextParameter("Datasheet","Source","Source URL/revision and model assumptions. Published peak or CEC efficiency used as a model proxy is explicitly identified.",GH_ParamAccess.item);
  p.AddTextParameter("Compatibility Report","Report","Human-readable STC checks and unknown conditions. Does not replace Electrical Config or DC Results and cannot be connected as AC calculation data.",GH_ParamAccess.item);
 }
 public override void CreateAttributes(){m_attributes=new PvActionAttributes(this,()=>"Pick product… · "+(snapshot?.Name??selected),(c,p)=>ChooseProduct());}
 bool HasExternal=>ProductInputs.Supplied(this,"Product ID");
 public ContextMenuStrip CreateProductMenu(){var menu=new ContextMenuStrip();foreach(string id in PvInverterCatalog.Ids){string choice=id;var spec=PvInverterCatalog.Get(id);var item=new ToolStripMenuItem(PvInverterCatalog.Label(spec)){Checked=selected==id,Enabled=!HasExternal,ToolTipText=PvInverterCatalog.Details(spec)};item.Click+=(s,e)=>{RecordUndoEvent("Select inverter");selected=choice;snapshot=null;Attributes.ExpireLayout();ExpireSolution(true);};menu.Items.Add(item);}return menu;}
 public void ShowAdvanced(bool show,bool notify=true){
  if(presentation!=null){presentation.Set(show,notify);return;}
  bool current=Params.Input.Count>10;if(show==current)return;if(notify)RecordUndoEvent("Custom advanced inverter inputs");
  if(show){Params.RegisterInputParam(new Param_Integer{Name="MPPT Count",NickName="MPPTs",Description="Custom only: independent identical tracking channels, 1–32. Default 1 when empty. One panel per channel is currently simulated.",Access=GH_ParamAccess.item,Optional=true});Params.RegisterInputParam(new Param_Number{Name="Maximum Short-Circuit Current",NickName="Max Isc",Description="Custom only: allowed short-circuit current per MPPT, A. Empty means unknown, not unlimited; validation reports incomplete data.",Access=GH_ParamAccess.item,Optional=true});Params.RegisterInputParam(new Param_String{Name="Advanced Specifications",NickName="Advanced",Description="Optional custom JSON object. Supported fields: ChannelPowerLimitW (known AC-equivalent per-channel cap), PartialInputVerified (manufacturer confirmed), AcVoltage, FrequencyHz. Example: {\"AcVoltage\":120,\"FrequencyHz\":60}. Unequal channels and arbitrary circuit models are not supported; unknown fields are rejected.",Access=GH_ParamAccess.item,Optional=true});}
  else {if(Params.Input.Skip(10).Any(p=>p.SourceCount>0)){AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"Disconnect advanced inputs before hiding them.");return;}while(Params.Input.Count>10)Params.UnregisterInputParameter(Params.Input[Params.Input.Count-1],true);}
  Params.OnParametersChanged();Attributes?.ExpireLayout();if(notify)ExpireSolution(true);
 }
 protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu){base.AppendAdditionalComponentMenuItems(menu);Menu_AppendItem(menu,"Advanced inputs",(s,e)=>ShowAdvanced(!presentation.Advanced),true,presentation.Advanced);Menu_AppendItem(menu,"Pick product…",(s,e)=>ChooseProduct());}
 protected override void SolveInstance(IGH_DataAccess da){ PikaPortNames.Refresh(this);foreach(var o in Params.Output)o.ClearData();try{
 bool custom=false;ProductInputs.Get(this,da,"Custom Inverter",ref custom);string id=null;bool supplied=!custom&&ProductInputs.Get(this,da,"Product ID",ref id);if(!custom&&!supplied&&HasExternal)throw new ArgumentException("Connected Product ID has no valid value.");
 var item=supplied?UserLibrary.Inverters().SingleOrDefault(x=>x.Id==id||x.Name==id):snapshot;if(supplied&&item==null)throw new ArgumentException("Unknown product ID: "+id);
 var inv=item!=null?JsonSerializer.Deserialize<PvInverterSpec>(item.Payload):PvInverterCatalog.Get(selected);
 if(custom)inv=new PvInverterSpec();
 var values=ProductForms.UnpackInverter(JsonSerializer.Serialize(inv));var keys=new[]{"AcPowerW","EfficiencyPct","MaximumVoltage","MpptMinimum","MpptMaximum","MaximumCurrent"};
 for(int i=0;i<keys.Length;i++){double v=0;bool got=ProductInputs.Get(this,da,ProductForms.InverterInputs[i],ref v);if(!got&&(custom||ProductInputs.Supplied(this,ProductForms.InverterInputs[i])))throw new ArgumentException("Supply "+ProductForms.InverterInputs[i]+".");if(got)values[keys[i]]=EntryEditor.N(v);}
 string type="Microinverter";if(custom||ProductInputs.Supplied(this,"Inverter Type")){ProductInputs.Get(this,da,"Inverter Type",ref type);values["Type"]=type;}
 inv=JsonSerializer.Deserialize<PvInverterSpec>(ProductForms.PackInverter(values));
 int n=1;if(ProductInputs.Get(this,da,"MPPT Count",ref n))inv.MpptCount=n;else if(custom)inv.MpptCount=1;
 double isc=0;if(ProductInputs.Get(this,da,"Maximum Short-Circuit Current",ref isc))inv.MaximumShortCircuitCurrent=isc;else if(custom)inv.MaximumShortCircuitCurrent=null;
 string json=null;if(ProductInputs.Get(this,da,"Advanced Specifications",ref json)){var a=JsonSerializer.Deserialize<PvInverterAdvanced>(json,new JsonSerializerOptions{UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow})??throw new ArgumentException("Advanced Specifications must be a JSON object.");inv.ChannelPowerLimitW=a.ChannelPowerLimitW;inv.PartialInputVerified=a.PartialInputVerified;inv.AcVoltage=a.AcVoltage;inv.FrequencyHz=a.FrequencyHz;}
  inv.Validate();string report="Module Specifications not connected: no module compatibility screening performed. ";IGH_Goo module=null;
  if(ProductInputs.Get(this,da,"Module Specifications",ref module)){try{PvInverterValidation.Check(PvPanelCatalog.Unwrap<PvModuleSpecsData>(module).Data,inv);report="Basic STC screening passed. ";}catch(Exception e){report="Pairing excluded from current model: "+e.Message+" ";AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,report);}}
  else if(ProductInputs.Supplied(this,"Module Specifications"))report="Connected Module Specifications is empty/invalid; compatibility not checked. ";
  if(inv.Type!="Microinverter")report+="String inverter AC simulation is unsupported. ";report+=PvInverterValidation.Notes(inv);
  da.SetData(0,new PvInverterData(inv));da.SetData(1,PvInverterCatalog.Label(inv));da.SetDataList(2,UserLibrary.Inverters().Select(x=>x.Id));da.SetData(3,(inv.Source??"User supplied")+"\n"+inv.ModelNote+(item?.UserEdited==true?"\nUser-edited model snapshot":""));da.SetData(4,report);Message=custom?"Custom":null;
 }catch(Exception e){Message=null;AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
 System.Collections.Generic.Dictionary<string,string> ExternalFields(){var values=ProductInputs.External(this,ProductForms.InverterInputs.Concat(new[]{"MPPT Count","Maximum Short-Circuit Current","Inverter Type"}).ToArray(),new[]{"AcPowerW","EfficiencyPct","MaximumVoltage","MpptMinimum","MpptMaximum","MaximumCurrent","MpptCount","MaximumShortCircuitCurrent","Type"});if(ProductInputs.Supplied(this,"Advanced Specifications")){int index=ProductInputs.Index(this,"Advanced Specifications");string json=Params.Input[index].VolatileData.AllData(true).FirstOrDefault()?.ToString();try{var a=JsonSerializer.Deserialize<PvInverterAdvanced>(json);values["ChannelPowerLimitW"]=EntryEditor.N(a.ChannelPowerLimitW);values["PartialInputVerified"]=a.PartialInputVerified?"true":"false";values["AcVoltage"]=EntryEditor.N(a.AcVoltage);values["FrequencyHz"]=EntryEditor.N(a.FrequencyHz);}catch{foreach(var key in new[]{"ChannelPowerLimitW","PartialInputVerified","AcVoltage","FrequencyHz"})values[key]="External JSON (invalid or empty)";}}return values;}
 void ChooseProduct(){try{if(HasExternal){AddRuntimeMessage(GH_RuntimeMessageLevel.Remark,"Product ID supplies the selection. Disconnect or clear it to choose a different product.");return;}var all=UserLibrary.Inverters();using var dialog=new ProductPicker("inverter",all,snapshot??all.First(x=>x.Id==selected),ProductForms.InverterFields,ProductForms.UnpackInverter,ProductForms.PackInverter,ExternalFields());if(dialog.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow)){RecordUndoEvent("Select inverter");snapshot=dialog.Selection;Attributes?.ExpireLayout();ExpireSolution(true);}}catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
 public override bool Write(GH_IO.Serialization.GH_IWriter w){w.SetString("SelectedProduct",selected);w.SetString("ProductSnapshot",JsonSerializer.Serialize(snapshot));w.SetBoolean("PickerAdvanced",presentation.Advanced);w.SetBoolean("ShowAdvanced",presentation.Advanced);return base.Write(w);}
 public override bool Read(GH_IO.Serialization.GH_IReader r){presentation.Set(!r.ItemExists("PickerAdvanced")||r.GetBoolean("PickerAdvanced"),false);if(r.ItemExists("SelectedProduct"))selected=r.GetString("SelectedProduct");if(r.ItemExists("ProductSnapshot"))snapshot=JsonSerializer.Deserialize<LibraryItem>(r.GetString("ProductSnapshot"));bool result=base.Read(r);presentation.Rebind();return result;}
}
}
