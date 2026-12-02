using System;
using System.Drawing;
using Grasshopper.Kernel;
using Eto.Forms;
namespace PlugInSolar {
public sealed class PikaTemplatesComponent:GH_Component {
 string status="Pick a workflow";Form chooser;
 public PikaTemplatesComponent():base("Pika Templates","Templates","Insert editable, connected Pika workflows with sliders, geometry inputs and numbered Scribbles. Includes Layout, DC Generation and Full Energy & Bill. DC Run and automatic household loading start off.","Pika","01 Inputs"){}
 public override Guid ComponentGuid=>new Guid("a302d1eb-dcd7-41cb-b2dd-e4bb7d072c82");
 protected override Bitmap Icon=>Assets.Icon("00_Pika_Templates");
 protected override void RegisterInputParams(GH_InputParamManager p){}
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddTextParameter("Status","Status","Template insertion status. Created objects appear below existing canvas content, selected. One Undo removes the insertion.",GH_ParamAccess.item);}
 protected override void SolveInstance(IGH_DataAccess da){da.SetData(0,status);Message="3 workflows";}
 public override void CreateAttributes(){m_attributes=new PvActionAttributes(this,()=>"Pick template…",(c,p)=>Open());}
 public void Open(){
  if(chooser!=null){chooser.BringToFront();return;}
  var choice=new DropDown();foreach(var name in PikaTemplates.Names)choice.Items.Add(name);choice.SelectedIndex=0;
  var description=new Label{TextAlignment=TextAlignment.Left,Text=PikaTemplates.Descriptions[0],Wrap=WrapMode.Word};
  var example=new CheckBox{Text="Include example mounting surface (6 × 4 m)",Checked=true};
  var insert=new Button{Text="Insert into canvas"};var cancel=new Button{Text="Close"};
  var notice=new Label{TextAlignment=TextAlignment.Left,Text="Inserts below existing objects. DC Run and AutoLoad stay off.\nYour current components are preserved. One Undo removes the inserted workflow.",Wrap=WrapMode.Word};
  var layout=new DynamicLayout{Padding=new Eto.Drawing.Padding(20),Spacing=new Eto.Drawing.Size(10,14)};
  layout.AddRow(new Label{TextAlignment=TextAlignment.Left,Text="Start with a connected Pika workflow"});layout.AddRow(choice);layout.Add(description,true,true);layout.AddRow(example);layout.AddRow(notice);
  var buttons=new DynamicLayout();buttons.AddRow(null,cancel,insert);layout.AddRow(buttons);
  chooser=new Form{Title="Pika · Templates",ClientSize=new Eto.Drawing.Size(610,340),MinimumSize=new Eto.Drawing.Size(550,320),Owner=Rhino.UI.RhinoEtoApp.MainWindow,Topmost=true,Content=layout};
  choice.SelectedIndexChanged+=(s,e)=>description.Text=PikaTemplates.Descriptions[Math.Max(0,choice.SelectedIndex)];cancel.Click+=(s,e)=>chooser?.Close();
  insert.Click+=(s,e)=>{var doc=OnPingDocument();if(doc==null)return;var kind=(PikaTemplateKind)choice.SelectedIndex;bool withExample=example.Checked==true;var units=Rhino.RhinoDoc.ActiveDoc?.ModelUnitSystem??Rhino.UnitSystem.None;insert.Enabled=false;
   doc.ScheduleSolution(1,d=>{try {if(OnPingDocument()!=d)return;var objects=PikaTemplates.Insert(d,kind,withExample,units);status="Inserted "+PikaTemplates.Names[(int)kind]+" below existing objects ("+objects.Count+" objects).";ExpireSolution(false);Grasshopper.Instances.ActiveCanvas?.Invalidate();Application.Instance.AsyncInvoke(()=>chooser?.Close());}catch(Exception ex){Application.Instance.AsyncInvoke(()=>{insert.Enabled=true;MessageBox.Show(chooser,ex.Message,"Template insertion");});}});
  };
  chooser.Closed+=(s,e)=>chooser=null;chooser.Show();chooser.BringToFront();
 }
 public override void RemovedFromDocument(GH_Document document){chooser?.Close();base.RemovedFromDocument(document);}
}
}
