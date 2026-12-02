using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Grasshopper.GUI;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using GH_IO.Serialization;
namespace PlugInSolar {
public static class ButtonInteractionChecks {
    static int count,stage;
    static GH_Document document;
    static ResStockLoadComponent load;
    static GH_Canvas canvas;
    static void Check(bool ok,string label){if(!ok)throw new Exception("FAILED: "+label);count++;}
    static object Field(object o,string name)=>o.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);
    static string Label()=> (string)typeof(ResStockLoadComponent).GetProperty("ButtonLabel",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(load);
    static RectangleF Button(PvActionAttributes a){a.PerformLayout();return (RectangleF)Field(a,"button");}
    static GH_CanvasMouseEvent Mouse(PointF p,MouseButtons b=MouseButtons.Left,int clicks=1)=>new GH_CanvasMouseEvent(Point.Round(p),p,b,clicks,0);
    static PointF Inside(PvActionAttributes a){var b=Button(a);return new PointF(b.Left+15,b.Top+13);}
    static void Click(PvActionAttributes a){var p=Inside(a);a.RespondToMouseDown(canvas,Mouse(p));a.RespondToMouseUp(canvas,Mouse(p));}
    static void Render(PvActionAttributes a,string path){using var b=new Bitmap(680,340);using var g=Graphics.FromImage(b);g.Clear(Color.FromArgb(225,224,220));typeof(PvActionAttributes).GetMethod("Render",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(a,new object[]{canvas,g,GH_CanvasChannel.Objects});b.Save(path);}
    public static string Start(string folder){
        count=0;stage=0;Directory.CreateDirectory(folder);canvas=new GH_Canvas();
        int hits=0;bool enabled=true;
        var owner=new HouseholdGridRulesComponent();owner.CreateAttributes();owner.Attributes.Pivot=new PointF(250,100);owner.Attributes.PerformLayout();
        var a=new PvActionAttributes(owner,()=>"Browse electricity policies…",(c,p)=>hits++,()=>enabled,()=>"Open the policy chooser.");a.Pivot=new PointF(250,100);a.PerformLayout();var point=Inside(a);
        Render(a,Path.Combine(folder,"normal.png"));
        Check(a.InvalidateCanvas(canvas,Mouse(point,MouseButtons.None)),"hover requests redraw");Render(a,Path.Combine(folder,"hover.png"));
        Check(a.RespondToMouseDown(canvas,Mouse(point))==GH_ObjectResponse.Capture&&hits==0,"press captures without executing");Render(a,Path.Combine(folder,"pressed.png"));
        Check(a.RespondToMouseUp(canvas,Mouse(point))==GH_ObjectResponse.Release&&hits==1,"release inside executes once");
        a.RespondToMouseDown(canvas,Mouse(point));a.RespondToMouseMove(canvas,Mouse(new PointF(-20,-20)));a.RespondToMouseUp(canvas,Mouse(new PointF(-20,-20)));Check(hits==1,"drag out cancels");
        a.RespondToMouseDown(canvas,Mouse(point,MouseButtons.Left,2));a.RespondToMouseUp(canvas,Mouse(point));Check(hits==1,"double-click does not duplicate action");
        enabled=false;Click(a);Check(hits==1,"disabled button does not execute");enabled=true;owner.Locked=true;Click(a);Check(hits==1,"locked button does not execute");owner.Locked=false;
        a.InvalidateCanvas(canvas,Mouse(new PointF(-20,-20),MouseButtons.None));Check(!(bool)Field(a,"hovered"),"hover clears outside");
        Check(!File.ReadAllBytes(Path.Combine(folder,"normal.png")).SequenceEqual(File.ReadAllBytes(Path.Combine(folder,"hover.png")))&&!File.ReadAllBytes(Path.Combine(folder,"hover.png")).SequenceEqual(File.ReadAllBytes(Path.Combine(folder,"pressed.png"))),"normal hover pressed render distinctly");
        var old=new ResStockLoadComponent();old.Params.Input[1].Name="Load";old.Params.Input[1].NickName="Load";var id=old.Params.Input[1].InstanceGuid;
        var boolean=(Param_Boolean)old.Params.Input[1];boolean.PersistentData.Clear();boolean.PersistentData.Append(new GH_Boolean(true));
        var archive=new GH_LooseChunk("Load");Check(old.Write(archive),"serialize legacy Load parameter");var restored=new ResStockLoadComponent();Check(restored.Read(archive),"read legacy Load parameter");
        Check(restored.Params.Input[1].Name=="AutoLoad"&&restored.Params.Input[1].NickName=="AutoLoad","legacy name migrates");
        Check(restored.Params.Input[1].InstanceGuid==id&&((GH_Boolean)((Param_Boolean)restored.Params.Input[1]).PersistentData.AllData(true).First()).Value,"parameter ID and True retained");
        Check(new ResStockLoadComponent().ComponentGuid==old.ComponentGuid,"component identity retained");
        document=new GH_Document{Enabled=true};load=new ResStockLoadComponent();document.AddObject(load,false);document.NewSolution(false);
        Check(Label()=="Select models first"&&load.Message=="No model","missing model state");
        Check(!((GH_Boolean)((Param_Boolean)load.Params.Input[1]).PersistentData.AllData(true).First()).Value,"AutoLoad defaults false");
        SetModel(100010);SetBool(3,true);document.NewSolution(false);Check(Label()=="Load profiles"&&load.Message=="Not loaded","manual selection waits for click");
        Click((PvActionAttributes)load.Attributes);Check(Label()=="Loading profiles…","click starts async loading visibly");
        var work=typeof(ResStockAsyncComponent).GetField("work",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(load);Click((PvActionAttributes)load.Attributes);
        Check(ReferenceEquals(work,typeof(ResStockAsyncComponent).GetField("work",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(load)),"loading click cannot replace request");
        return "Started: "+count+" checks; poll asynchronously.";
    }
    static void SetModel(int id){var p=(Param_GenericObject)load.Params.Input[0];p.PersistentData.Clear();p.PersistentData.Append(new ResStockModelData(new ResStockModel{Id=id}));p.ExpireSolution(false);}
    static void SetBool(int i,bool v){var p=(Param_Boolean)load.Params.Input[i];p.PersistentData.Clear();p.PersistentData.Append(new GH_Boolean(v));p.ExpireSolution(false);}
    public static string Poll(){
        load.ExpireSolution(false);document.NewSolution(false);
        if(Label()=="Loading profiles…")return "Waiting for async profile read";
        if(stage==0){
            Check(Label()=="✓ Loaded · Reload"&&load.Message.Contains("8,760 hours"),"loaded state and count");Check(load.Params.Output[1].VolatileDataCount==8760,"hourly results populated");
            Check(load.Params.Output[5].VolatileData.AllData(true).First().ToString().Contains("Model 100010"),"status identifies loaded model");
            load.ExpireSolution(false);document.NewSolution(false);Check(Label()=="✓ Loaded · Reload","manual result survives recompute");
            SetModel(269354);document.NewSolution(false);Check(Label()=="Load selected profiles"&&load.Params.Output[0].VolatileDataCount==0,"selection change clears old profile and waits");
            SetBool(1,true);document.NewSolution(false);stage=1;return "Checking AutoLoad after selection change";
        }
        if(stage==1){
            Check(Label()=="✓ Loaded · Reload","AutoLoad completes");Check(load.Params.Output[5].VolatileData.AllData(true).First().ToString().Contains("269354"),"new selection loaded");
            SetModel(2147483000);document.NewSolution(false);stage=2;return "Checking offline failure";
        }
        if(stage==2){
            Check(Label()=="Retry loading"&&load.Message=="Failed","failure visible with retry");Check(load.RuntimeMessages(GH_RuntimeMessageLevel.Error).Count>0,"failure retains diagnostic");
            SetBool(1,false);SetModel(100010);document.NewSolution(false);Click((PvActionAttributes)load.Attributes);stage=3;return "Checking recovery after failure";
        }
        Check(Label()=="✓ Loaded · Reload","retry recovers");document.Dispose();canvas.Dispose();return "PASSED "+count+" button/loading checks.";
    }
}
}
