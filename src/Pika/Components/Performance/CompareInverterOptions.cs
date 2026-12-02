using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
namespace PlugInSolar {
public sealed class PvInverterOption {
 public PvElectricalSettings Config;
 public PvAcResult Result;
 public string Summary;
}
public sealed class CompareInverterOptionsComponent:GH_Component {
 PvDcResult pendingDc;PvLossSettings pendingLosses;string[] pendingIds;string pendingKey,calculatedKey,chosen;bool zeroLoss;
 readonly List<PvInverterOption> options=new List<PvInverterOption>();readonly List<string> rejected=new List<string>();int gridVoltage=120;
 public CompareInverterOptionsComponent():base("Pika Compare Inverters","Compare Inverters","Compare supported catalog microinverters using the same hourly DC Results and losses. Click Compare; choose a candidate from the same menu. Default AC target is 120 V / 60 Hz USA/Canada; change the target in the right-click menu. Products on a different AC voltage are excluded, not ranked as interchangeable. Independent one-panel inputs only. Results are energy estimates, not cost optimization or installation approval.","Pika", "03 PV Generation"){}
 public override Guid ComponentGuid=>new Guid("541a6bdd-06c0-46a9-acdb-d5cbad400a39");
 protected override Bitmap Icon=>Assets.Icon("03_Pika_Compare_Inverters");
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("DC Results","DC","Selected or recomputed grouped DC Results, containing hourly panel power, original IDs and module specifications. Selection/recalculation status is propagated to the report.",GH_ParamAccess.item);int i=p.AddGenericParameter("Losses","Losses","Optional shared PV Loss Assumptions. Empty explicitly assumes zero DC/AC wiring loss. Soiling is already in DC Results and is not applied twice.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddTextParameter("Product IDs","IDs","Optional exact catalog IDs to compare. Empty compares products compatible with the selected AC target. Unknown IDs are errors, unsupported pairings are reported individually.",GH_ParamAccess.list);p[i].Optional=true;}
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Inverter Specifications","Inverter Specs","Selected candidate product specifications. Choose a candidate after Compare; no automatic claim of optimality.",GH_ParamAccess.item);p.AddGenericParameter("Electrical Config","Config","Selected candidate channel assignments. Connect with the SAME DC Results and Losses to PV AC Calculator to reproduce the comparison.",GH_ParamAccess.item);p.AddTextParameter("Comparison","Comparison","Rows: product | count | per-unit W | total W | period AC kWh | clipping kWh and % of input DC | screening status. Values are energy-model comparisons, not economic rankings.",GH_ParamAccess.list);p.AddTextParameter("Report","Report","Target AC system, rejected products, loss assumptions, efficiency-model limitations and filtered-result status. Changed inputs invalidate old choices until Compare is run again.",GH_ParamAccess.item);}
 public override void CreateAttributes(){m_attributes=new PvActionAttributes(this,()=>chosen==null?"Compare inverter options ▾":"Selected: "+chosen+" ▾",(c,p)=>{var menu=new ContextMenuStrip();var run=new ToolStripMenuItem("Compare current inputs"){Enabled=pendingDc!=null};run.Click+=(s,e)=>CompareNow();menu.Items.Add(run);foreach(var option in options){string id=option.Config.Inverter.ProductId;var item=new ToolStripMenuItem(option.Summary){Checked=chosen==id,Enabled=pendingKey==calculatedKey};item.Click+=(s,e)=>{SelectOption(id);};menu.Items.Add(item);}menu.Closed+=(s,e)=>menu.Dispose();menu.Show(c,p);});}
 protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu){base.AppendAdditionalComponentMenuItems(menu);foreach(int voltage in new[]{120,240}){int v=voltage;Menu_AppendItem(menu,$"USA/Canada {v} V / 60 Hz"+(v==240?" split-phase":""),(s,e)=>{RecordUndoEvent("AC system target");gridVoltage=v;Invalidate();ExpireSolution(true);},true,gridVoltage==v);}}
 public void SelectOption(string id){if(pendingKey!=calculatedKey||!options.Any(o=>o.Config.Inverter.ProductId==id))throw new ArgumentException("Run Compare with current inputs before choosing this candidate.");RecordUndoEvent("Choose inverter option");chosen=id;ExpireSolution(true);}
 void Invalidate(){options.Clear();rejected.Clear();calculatedKey=null;chosen=null;}
 public void CompareNow(){
  if(pendingDc==null||pendingLosses==null)return;RecordUndoEvent("Compare inverter options");Invalidate();
  foreach(string id in pendingIds){try{var inv=PvInverterCatalog.Get(id);if(Math.Abs(inv.AcVoltage-gridVoltage)>.01)throw new ArgumentException($"AC {inv.AcVoltage} V does not match target {gridVoltage} V.");var config=PvInverterValidation.Configure(pendingDc.PanelIds,pendingDc.Module,inv);var result=PvAcEngine.Calculate(pendingDc,config,pendingLosses);int count=config.Connections.Select(x=>x.InverterId).Distinct().Count();double pct=result.InputDcKwh>0?result.ClippingLossKwh/result.InputDcKwh*100:0;string status=inv.MaximumShortCircuitCurrent.HasValue?"STC screened; design checks pending":"Short-circuit rating unknown";if(config.ValidationNote.Contains("Partial-input"))status+="; partial-input operation unverified";options.Add(new PvInverterOption{Config=config,Result=result,Summary=$"{id} | {count} units | {inv.AcPowerW} W/unit | {count*inv.AcPowerW} W total | {result.TotalAcKwh:0.###} kWh AC | clipping {result.ClippingLossKwh:0.###} kWh ({pct:0.##}%) | {status}"});}catch(Exception e){rejected.Add(id+": "+e.Message);}}
  calculatedKey=pendingKey;ExpireSolution(true);
 }
 protected override void SolveInstance(IGH_DataAccess da){ PikaPortNames.Refresh(this);foreach(var o in Params.Output)o.ClearData();pendingDc=null;pendingLosses=null;pendingKey=null;try{
  IGH_Goo d=null,l=null;if(!da.GetData(0,ref d)){Invalidate();return;}var dc=PvPanelCatalog.Unwrap<PvDcData>(d).Data;var loss=new PvLossSettings();bool has=da.GetData(1,ref l);if(has)loss=PvPanelCatalog.Unwrap<PvLossData>(l).Data;else if(Params.Input[1].SourceCount>0)throw new ArgumentException("Connected Losses is empty/invalid.");loss.Validate();if(has&&Math.Abs(loss.SoilingPct-dc.SoilingPct)>1e-9)throw new ArgumentException("Losses soiling differs from DC Results. Recalculate DC with the same Losses before comparing.");
  var ids=new List<string>();da.GetDataList(2,ids);if(ids.Count==0)ids.AddRange(PvInverterCatalog.Ids);var canonical=ids.Select(id=>PvInverterCatalog.Get(id).ProductId).Distinct().ToArray();
  string key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(dc)+JsonSerializer.Serialize(loss)+string.Join("|",canonical)+gridVoltage)));
  pendingDc=dc;pendingLosses=loss;pendingIds=canonical;pendingKey=key;zeroLoss=!has;
  if(calculatedKey!=key){Invalidate();Message="Click Compare";da.SetData(3,"Inputs changed or no comparison has been run. Click Compare. Target "+gridVoltage+" V / 60 Hz.");return;}
  da.SetDataList(2,options.Select(o=>o.Summary));var option=options.FirstOrDefault(o=>o.Config.Inverter.ProductId==chosen);if(option!=null){da.SetData(0,new PvInverterData(option.Config.Inverter));da.SetData(1,new PvElectricalData(option.Config));}
  da.SetData(3,$"Target: USA/Canada {gridVoltage} V / 60 Hz. {options.Count} modeled candidates. Choose a product from the dropdown; none is automatically declared optimal. "+(zeroLoss?"DC and AC wiring assumed 0%; upstream soiling retained. ":$"DC wiring {loss.DcWiringPct}%, AC wiring {loss.AcWiringPct}%. ")+"\n"+dc.SelectionNote+"\n"+string.Join("\n",options.Select(o=>o.Config.Inverter.ProductId+": "+o.Config.ValidationNote))+"\nExcluded:\n"+string.Join("\n",rejected));Message=options.Count+" candidates";
 }catch(Exception e){Invalidate();AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
 public override bool Write(GH_IO.Serialization.GH_IWriter w){w.SetInt32("GridVoltage",gridVoltage);return base.Write(w);}
 public override bool Read(GH_IO.Serialization.GH_IReader r){gridVoltage=r.ItemExists("GridVoltage")?r.GetInt32("GridVoltage"):120;Invalidate();return base.Read(r);}
}
}
