using System;
using System.Text.Json;
using Grasshopper.Kernel.Types;
namespace PlugInSolar {
public abstract class ResStockGoo<T> : GH_Goo<T> where T:class {
    public override bool IsValid => Value!=null;
    public override string TypeName => typeof(T).Name;
    public override string TypeDescription => "ResStock source-qualified data";
    public override string ToString()=>Value?.ToString()??"Empty ResStock data";
    public override bool Write(GH_IO.Serialization.GH_IWriter w){if(Value==null)return false;w.SetString("Json",JsonSerializer.Serialize(Value));return true;}
    public override bool Read(GH_IO.Serialization.GH_IReader r){try{Value=JsonSerializer.Deserialize<T>(r.GetString("Json"));return IsValid;}catch{return false;}}
    protected T Copy()=>Value==null?null:JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(Value));
}
public sealed class ResStockModelData:ResStockGoo<ResStockModel> {
    public ResStockModelData(){} public ResStockModelData(ResStockModel value){Value=value;}
    public override IGH_Goo Duplicate()=>new ResStockModelData(Copy());
}
public sealed class ResStockProfileData:ResStockGoo<ResStockProfile> {
    public ResStockProfileData(){} public ResStockProfileData(ResStockProfile value){Value=value;}
    public override IGH_Goo Duplicate()=>new ResStockProfileData(Copy());
}
}
