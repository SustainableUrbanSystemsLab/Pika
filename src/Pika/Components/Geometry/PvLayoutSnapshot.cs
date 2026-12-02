using System;
using System.Drawing;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
namespace PlugInSolar {
public sealed class PvLayoutSnapshotComponent:GH_Component {
 PvCandidateLayoutData saved,pending; PvModuleSpecsData specs,pendingSpecs;
 string captured; bool lastCapture;
 public PvLayoutSnapshotComponent():base("Pika PV Layout Snapshot","Layout Snapshot","Connect PV Layout and Module Specifications, then switch Capture from False to True to store a snapshot. After capture, disconnect both inputs and use the stored layout and specifications independently to reduce wires. The snapshot is saved with the GH file. Toggle Capture off and on to replace it, or connect a momentary Button. Weather and additional context are supplied separately; baked geometry edits do not alter this snapshot.","Pika", "02 Geometry"){}
 public override Guid ComponentGuid=>new Guid("106d970e-7181-4b47-aae3-b2c2462f1540");
 protected override Bitmap Icon=>Assets.Icon("02_Pika_PV_Layout_Snapshot");
 protected override void RegisterInputParams(GH_InputParamManager p){
  int i=p.AddGenericParameter("PV Layout","Layout","Layout to capture, including geometry, IDs and inherited context. Disconnect after capture for independent use.",GH_ParamAccess.item);p[i].Optional=true;
  i=p.AddGenericParameter("Module Specifications","Module Specs","Module specifications to store. Disconnect after capture; changing inputs does not automatically replace stored data.",GH_ParamAccess.item);p[i].Optional=true;
  p.AddBooleanParameter("Capture","Capture","False → True captures once. A held True does not overwrite on upstream changes. Toggle False then True to recapture, or connect a Button. Failed capture retains the last valid snapshot.",GH_ParamAccess.item,false);
 }
 protected override void RegisterOutputParams(GH_OutputParamManager p){
  p.AddGenericParameter("Final Layout","Layout","Stored independent layout. Reconnect weather to PV Energy Calculator for calculation.",GH_ParamAccess.item);
  p.AddBrepParameter("Panels","Panels","Stored solids; Bake supported. Baked edits do not modify the snapshot.",GH_ParamAccess.list);
  p.AddGenericParameter("Module Specifications","Module Specs","Stored independent module specifications.",GH_ParamAccess.item);
  p.AddTextParameter("Summary","Summary","Capture time, panel count, product and context. Status also appears below the component.",GH_ParamAccess.item);
 }
 void Store(){
  if(pending==null||pendingSpecs==null)throw new ArgumentException("Connect valid PV Layout and Module Specifications before capture. Existing snapshot retained.");
  RecordUndoEvent("Capture PV layout"); saved=(PvCandidateLayoutData)pending.Duplicate();specs=new PvModuleSpecsData(pendingSpecs.Data);captured=DateTimeOffset.Now.ToString("o");
 }
 // Programmatic capture is retained for examples and automation; the canvas uses the Boolean input.
 public void Capture(){try{Store();ExpireSolution(true);}catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,e.Message);}}
 protected override void SolveInstance(IGH_DataAccess da){ PikaPortNames.Refresh(this);
  pending=null;pendingSpecs=null;
  bool trigger=false;da.GetData(2,ref trigger);bool rising=trigger&&!lastCapture;lastCapture=trigger;
  string failure=null;bool didCapture=false;
  try{
   IGH_Goo l=null,s=null;bool hasLayout=da.GetData(0,ref l),hasSpecs=da.GetData(1,ref s);
   if(hasLayout&&hasSpecs){var layout=PvPanelCatalog.Unwrap<PvCandidateLayoutData>(l);var module=PvPanelCatalog.Unwrap<PvModuleSpecsData>(s);if(!layout.IsValid||layout.Value.Layout.Panels.Count==0||!module.IsValid)throw new ArgumentException("Empty or invalid capture inputs.");pending=layout;pendingSpecs=module;}
   if(rising){Store();didCapture=true;}
  }catch(Exception e){failure=e.Message;AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,e.Message);}
  if(saved==null||specs==null){Message=failure==null?"No snapshot":"Capture failed";return;}
  int n=saved.Value.Layout.Panels.Count;
  da.SetData(0,saved.Duplicate());da.SetDataList(1,saved.Value.Layout.Panels.ConvertAll(b=>b.DuplicateBrep()));da.SetData(2,specs.Duplicate());
  da.SetData(3,$"Captured {captured}. {n} panels; {saved.Value.Layout.AreaM2:0.###} m²; {specs.Data.Model}; {saved.Value.Context.Count} inherited context Breps. Stored independently in this GH file; input wires may be disconnected. Energy is not stored. "+(failure==null?"":"Last recapture failed; prior snapshot retained. "+failure));
  Message=failure!=null?$"Capture failed · {n} stored":$"{(didCapture?"Captured":"Stored")} · {n} panels";
 }
 public override bool Write(GH_IO.Serialization.GH_IWriter w){w.SetBoolean("CaptureWasTrue",lastCapture);if(saved!=null&&specs!=null){saved.Write(w.CreateChunk("CapturedLayout"));specs.Write(w.CreateChunk("CapturedSpecs"));w.SetString("CapturedAt",captured??"");}return base.Write(w);}
 public override bool Read(GH_IO.Serialization.GH_IReader r){saved=null;specs=null;pending=null;pendingSpecs=null;lastCapture=r.ItemExists("CaptureWasTrue")&&r.GetBoolean("CaptureWasTrue");if(r.ChunkExists("CapturedLayout")&&r.ChunkExists("CapturedSpecs")){var l=new PvCandidateLayoutData();var s=new PvModuleSpecsData();if(l.Read(r.FindChunk("CapturedLayout"))&&s.Read(r.FindChunk("CapturedSpecs"))){saved=l;specs=s;captured=r.GetString("CapturedAt");}}return base.Read(r);}
}
}
