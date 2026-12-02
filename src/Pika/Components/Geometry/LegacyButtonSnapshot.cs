using System;
using System.Drawing;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
namespace PlugInSolar {
public sealed class LegacyButtonSnapshotComponent:GH_Component {
 PvCandidateLayoutData saved,pending;PvModuleSpecsData specs,pendingSpecs;string captured;
 public LegacyButtonSnapshotComponent():base("PV Layout Snapshot","Layout Snapshot","Capture a deep copy of a layout and module specifications with the Capture Layout button. Saved inside the GH file and usable after disconnecting inputs. Changes upstream never update the snapshot automatically. Weather and Additional Context must be supplied separately to the energy calculator; inherited layout context is preserved. Baked copies do not edit the snapshot.","Pika","01 Geometry"){}
 public override Guid ComponentGuid=>new Guid("12377454-73c0-4161-b969-530230f41e5c");
 public override GH_Exposure Exposure=>GH_Exposure.hidden;
 protected override Bitmap Icon=>Assets.Icon("02_Pika_Build_PV_Panel");
 protected override void RegisterInputParams(GH_InputParamManager p){int i=p.AddGenericParameter("PV Layout","Layout","Layout to capture, including geometry, original IDs, units and inherited context. Optional after capture; connecting a new layout does not replace stored data until Capture Layout is clicked.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddGenericParameter("Module Specifications","Module Specs","Panel specifications to capture with the layout. Required for capture, optional after capture. Currently one module product per layout.",GH_ParamAccess.item);p[i].Optional=true;}
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Final Layout","Layout","Stored independent layout. Connect to PV Energy Calculator → PV Layout; reconnect weather and any additional context for final calculation.",GH_ParamAccess.item);p.AddBrepParameter("Panels","Panels","Stored panel solids. Bake for visualization; editing the baked copies does not change stored geometry.",GH_ParamAccess.list);p.AddGenericParameter("Module Specifications","Module Specs","Stored module electrical specifications. Connect to the energy calculator and electrical configuration.",GH_ParamAccess.item);p.AddTextParameter("Summary","Summary","Capture time, panel count, front area, product and context count. This text is not calculation data.",GH_ParamAccess.item);}
 public override void CreateAttributes(){m_attributes=new PvActionAttributes(this,()=>"Capture Layout",(c,p)=>Capture());}
 public void Capture(){
  if(pending==null||pendingSpecs==null){AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"Connect a valid nonempty PV Layout and Module Specifications and solve before capture.");return;}
  RecordUndoEvent("Capture PV layout");saved=(PvCandidateLayoutData)pending.Duplicate();specs=new PvModuleSpecsData(pendingSpecs.Data);captured=DateTimeOffset.Now.ToString("o");ExpireSolution(true);
 }
 protected override void SolveInstance(IGH_DataAccess da){ PikaPortNames.Refresh(this);
  pending=null;pendingSpecs=null;foreach(var o in Params.Output)o.ClearData();
  try{IGH_Goo l=null,s=null;if(da.GetData(0,ref l)&&da.GetData(1,ref s)){var layout=PvPanelCatalog.Unwrap<PvCandidateLayoutData>(l);var module=PvPanelCatalog.Unwrap<PvModuleSpecsData>(s);if(!layout.IsValid||layout.Value.Layout.Panels.Count==0)throw new ArgumentException("Cannot capture an empty or invalid layout.");pending=(PvCandidateLayoutData)layout.Duplicate();pendingSpecs=new PvModuleSpecsData(module.Data);}}
  catch(Exception e){pending=null;pendingSpecs=null;AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"Capture input invalid; existing snapshot retained. "+e.Message);}
  if(saved==null||specs==null){Message="Capture a layout";return;}
  da.SetData(0,saved.Duplicate());da.SetDataList(1,saved.Value.Layout.Panels.ConvertAll(b=>b.DuplicateBrep()));da.SetData(2,specs.Duplicate());da.SetData(3,$"Captured {captured}. {saved.Value.Layout.Panels.Count} panels; {saved.Value.Layout.AreaM2:0.###} m² front area; {specs.Data.Model}; {saved.Value.Context.Count} inherited context Breps. IDs retained. No energy results are stored. Rerun PV Energy Calculator with weather and additional context.");Message=saved.Value.Layout.Panels.Count+" captured";
 }
 public override bool Write(GH_IO.Serialization.GH_IWriter w){if(saved!=null&&specs!=null){saved.Write(w.CreateChunk("CapturedLayout"));specs.Write(w.CreateChunk("CapturedSpecs"));w.SetString("CapturedAt",captured??"");}return base.Write(w);}
 public override bool Read(GH_IO.Serialization.GH_IReader r){saved=null;specs=null;pending=null;pendingSpecs=null;if(r.ChunkExists("CapturedLayout")){var l=new PvCandidateLayoutData();var s=new PvModuleSpecsData();if(l.Read(r.FindChunk("CapturedLayout"))&&s.Read(r.FindChunk("CapturedSpecs"))){saved=l;specs=s;captured=r.GetString("CapturedAt");}}return base.Read(r);}
}
}
