using System;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Parameters;
using Rhino;
namespace PlugInSolar {
public static class TemplateChecks {
 static int count;static void Check(bool value,string text){if(!value)throw new Exception(text);count++;}
 public static string Run(){count=0;
 foreach(PikaTemplateKind kind in Enum.GetValues(typeof(PikaTemplateKind)))foreach(bool example in new[]{false,true}) {
  using(var doc=new GH_Document()) {
   var anchor=new PikaTemplatesComponent();doc.AddObject(anchor,false);anchor.Attributes.PerformLayout();float bottom=anchor.Attributes.Bounds.Bottom;
   var objects=PikaTemplates.Insert(doc,kind,example,UnitSystem.Millimeters);
   Check(objects.Select(o=>o.InstanceGuid).Distinct().Count()==objects.Count,"unique IDs");Check(doc.Objects.Contains(anchor),"preserved existing object");
   Check(objects.Where(o=>!(o is GH_Group)).All(o=>o.Attributes.Pivot.Y>bottom),"placed below existing objects");
   var surface=objects.OfType<Param_Surface>().Single();Check(surface.PersistentDataCount==(example?1:0),"example optional");
   if(example)Check(Math.Abs(((Grasshopper.Kernel.Types.GH_Surface)surface.PersistentData.AllData(true).First()).Value.GetBoundingBox(true).Diagonal.X-6000)<.01,"meters converted to millimeters");
   Check(objects.OfType<GH_Scribble>().Count()>=3,"workflow instructions");Check(objects.OfType<GH_NumberSlider>().Count()>=5,"layout sliders");
   foreach(var slider in objects.OfType<GH_NumberSlider>())Check(slider.Slider.DecimalPlaces==(slider.NickName.Contains("(deg)")?0:2),"precision "+slider.NickName);
   if(kind!=PikaTemplateKind.Layout){var grid=objects.OfType<GH_NumberSlider>().Single(x=>x.NickName=="Solar exposure grid size (m)");Check(grid.CurrentValue==0.1m,"grid default 0.10 m");}
   if(kind==PikaTemplateKind.Full)Check(objects.OfType<GH_Scribble>().Any(n=>n.Text.Contains("Prepare household catalog")&&n.Text.Contains("Pick household model")&&n.Text.Contains("Load profiles")),"household preparation sequence");
   var components=objects.OfType<GH_Component>().ToArray();
   foreach(var c in components)foreach(var p in c.Params.Input.Concat(c.Params.Output)){if(p.Name=="Module Specifications")Check(p.NickName=="Module Specs","module nickname");if(p.Name=="Inverter Specifications")Check(p.NickName=="Inverter Specs","inverter nickname");}var ids=objects.Select(o=>o.InstanceGuid).ToHashSet();
   Check(components.SelectMany(c=>c.Params.Input).SelectMany(p=>p.Sources).All(p=>ids.Contains(p.Attributes.GetTopLevel.DocObject.InstanceGuid)),"all wires internal");
   Check(components.OfType<PvEnergyCalculatorComponent>().Count()==(kind==PikaTemplateKind.Layout?0:1),"workflow extent");
   Check(objects.OfType<GH_BooleanToggle>().All(t=>!t.Value),"no automatic simulation");
   if(kind==PikaTemplateKind.Full){Check(components.OfType<PikaResultsViewerComponent>().Single().Params.Input[0].SourceCount==5,"all five Viewer sources");Check(!((Grasshopper.Kernel.Types.GH_Boolean)((Param_Boolean)components.OfType<ResStockLoadComponent>().Single().Params.Input[1]).PersistentData.AllData(true).First()).Value,"no automatic download");}
   var flat=objects.Where(o=>!(o is GH_Group)).ToArray();foreach(var o in flat)o.Attributes.PerformLayout();Check(!flat.SelectMany((o,i)=>flat.Skip(i+1).Select(z=>o.Attributes.Bounds.IntersectsWith(z.Attributes.Bounds))).Any(x=>x),"no overlapping notes or components");
   var archive=new GH_IO.Serialization.GH_Archive();Check(archive.AppendObject(doc,"Definition"),"serializable template");
   Check(doc.Undo(),"single undo");Check(doc.Objects.Count==1&&doc.Objects.Contains(anchor),"undo restores existing canvas");
  }
 }
 return "PASSED "+count+" template checks";
 }
}
}
