using System;using System.Collections.Generic;using System.Linq;using Grasshopper.Kernel;using Grasshopper.Kernel.Parameters;using Grasshopper.Kernel.Types;
namespace PlugInSolar {
// Retains the actual parameter instances; connected or edited inputs cannot be hidden.
public sealed class ProductInputs {
 readonly GH_Component owner;readonly string primary;List<IGH_Param> all;
 public ProductInputs(GH_Component owner,string primary){this.owner=owner;this.primary=primary;all=owner.Params.Input.ToList();}
 public bool Advanced=>owner.Params.Input.Any(p=>p.Name!=primary);
 public void Rebind(){foreach(var p in owner.Params.Input){int i=all.FindIndex(x=>x.Name==p.Name);if(i>=0)all[i]=p;else all.Add(p);}}
 public void Set(bool show,bool notify=true){if(show==Advanced)return;
  if(!show&&owner.Params.Input.Where(p=>p.Name!=primary).Any(HasValue)){owner.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"Advanced inputs contain connections or values. Clear them before hiding; existing values have been preserved.");return;}
  if(notify)owner.RecordUndoEvent("Advanced inputs");
  foreach(var p in owner.Params.Input.ToList())owner.Params.UnregisterInputParameter(p,false);
  foreach(var p in all.Where(p=>show||p.Name==primary))owner.Params.RegisterInputParam(p);
  owner.Params.OnParametersChanged();owner.Attributes?.ExpireLayout();if(notify)owner.ExpireSolution(true);
 }
 static bool HasValue(IGH_Param p){if(p.SourceCount>0)return true;if(p is Param_Number n)return n.PersistentDataCount>0;if(p is Param_Integer i)return i.PersistentDataCount>0;if(p is Param_String s)return s.PersistentDataCount>0&&!(p.Name=="Inverter Type"&&s.PersistentData.AllData(true).All(x=>x is GH_String text&&text.Value=="Microinverter"));if(p is Param_Boolean b)return b.PersistentData.AllData(true).Any(x=>x is GH_Boolean flag&&flag.Value);if(p is Param_GenericObject g)return g.PersistentDataCount>0;return false;}
 public static int Index(GH_Component c,string name)=>c.Params.Input.FindIndex(p=>p.Name==name);
 public static bool Get<T>(GH_Component c,IGH_DataAccess da,string name,ref T value){int i=Index(c,name);return i>=0&&da.GetData(i,ref value);}
 public static bool Supplied(GH_Component c,string name){int i=Index(c,name);return i>=0&&HasValue(c.Params.Input[i]);}
 public static Dictionary<string,string> External(GH_Component c,string[] names,string[] keys){var result=new Dictionary<string,string>();for(int j=0;j<names.Length;j++){int i=Index(c,names[j]);if(i>=0&&Supplied(c,names[j]))result[keys[j]]=c.Params.Input[i].VolatileData.AllData(true).FirstOrDefault()?.ToString()??"Connected (no value)";}return result;}
}
}
