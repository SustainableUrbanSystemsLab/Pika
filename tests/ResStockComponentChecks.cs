using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using GH_IO.Serialization;
namespace PlugInSolar {
public static class ResStockComponentChecks {
    static GH_Document doc;
    static ResStockSelectComponent select;
    static ResStockLoadComponent load;
    static string root;
    static int stage;
    static int checks;
    static Task<ResStockCatalog> catalogTask;
    static ResStockChooser chooser;
    static void Check(bool condition,string name){if(!condition)throw new Exception("FAILED: "+name);checks++;}
    public static string Start(string folder) {
        root=folder;stage=0;checks=0;
        doc=new GH_Document();doc.Enabled=true;select=new ResStockSelectComponent();load=new ResStockLoadComponent();
        doc.AddObject(select,false);doc.AddObject(load,false);
        ((Param_Integer)select.Params.Input[0]).PersistentData.Append(new GH_Integer(100010));
        ((Param_String)select.Params.Input[1]).PersistentData.Append(new GH_String(Path.Combine(root,"build/resstock-research/GA.csv.gz")));
        load.Params.Input[0].AddSource(select.Params.Output[0]);
        // Fixture is already downloaded: seed this one profile in the normal user cache for UI integration.
        var store=new ResStockStore();Directory.CreateDirectory(Path.Combine(store.CacheRoot,"profiles"));
        File.Copy(Path.Combine(root,"build/resstock-research/100010-0.parquet"),Path.Combine(store.CacheRoot,"profiles/100010-0.parquet"),true);
        ((Param_Boolean)load.Params.Input[1]).PersistentData.Clear();((Param_Boolean)load.Params.Input[1]).PersistentData.Append(new GH_Boolean(true));
        ((Param_Boolean)load.Params.Input[3]).PersistentData.Clear();((Param_Boolean)load.Params.Input[3]).PersistentData.Append(new GH_Boolean(true));
        doc.NewSolution(false);
        catalogTask=Task.Run(()=>ResStockCatalog.Read(Path.Combine(root,"build/resstock-research/GA.csv.gz"),"live check",CancellationToken.None));
        return "Started isolated GH document; no user canvas changed.";
    }
    public static string Poll() {
        select.ExpireSolution(false);load.ExpireSolution(false);doc.NewSolution(false);
        foreach(var component in new GH_Component[]{select,load}) {
            var errors=component.RuntimeMessages(GH_RuntimeMessageLevel.Error);
            if(errors.Count>0)throw new Exception(component.Name+": "+string.Join("; ",errors));
        }
        if(select.Params.Output[0].VolatileDataCount==0)return "Waiting for selector";
        if(load.Params.Output[0].VolatileDataCount==0)return "Waiting for profile";
        if(stage==0){
            Check(select.Params.Output[0].VolatileDataCount==1,"one selected model");
            Check(load.Params.Output[1].VolatileDataCount==8760,"8760 hourly values wired through GH");
            var first=load.Params.Output[0].VolatileData.AllData(true).First();
            if(first is GH_ObjectWrapper wrapper)first=(IGH_Goo)wrapper.Value;
            var profile=first as ResStockProfileData;
            Check(profile!=null&&profile.Value.Model.Id==100010,"structured profile identity");
            Check(Math.Abs(profile.Value.TotalKwh-10915.687718980014)<0.00001,"profile annual total");
            Check(load.Params.Output[2].VolatileData.AllData(true).First().ToString()=="2018-01-01T01:00:00-05:00","explicit fixed EST timestamp");
            var archive=new GH_Archive();Check(archive.AppendObject(select,"Select"),"serialize selector");
            var restored=new ResStockSelectComponent();Check(archive.ExtractObject(restored,"Select"),"restore selector");
            // Remove persisted ID override; saved metadata snapshot must restore without file access.
            ((Param_Integer)restored.Params.Input[0]).PersistentData.Clear();
            doc.AddObject(restored,false);doc.NewSolution(false);
            Check(restored.Params.Output[0].VolatileDataCount==1,"saved model snapshot restoration");
            var gooArchive=new GH_Archive();Check(gooArchive.AppendObject(profile,"Profile"),"serialize profile");
            var restoredProfile=new ResStockProfileData();Check(gooArchive.ExtractObject(restoredProfile,"Profile"),"restore profile");
            Check(restoredProfile.Value.TotalKwh==profile.Value.TotalKwh,"profile roundtrip energy");
            ((Param_String)load.Params.Input[2]).PersistentData.Clear();((Param_String)load.Params.Input[2]).PersistentData.Append(new GH_String("Native"));load.Params.Input[2].ExpireSolution(false);
            stage=1;return "Passed hourly wiring/serialization; checking native resolution.";
        }
        if(stage==1){
            if(load.Params.Output[1].VolatileDataCount!=35040)return "Waiting for native profile";
            Check(load.Params.Output[1].VolatileDataCount==35040,"native resolution invalidates prior result");
            ((Param_Integer)select.Params.Input[0]).PersistentData.Clear();((Param_Integer)select.Params.Input[0]).PersistentData.Append(new GH_Integer(-1));select.Params.Input[0].ExpireSolution(false);select.ExpireSolution(false);doc.NewSolution(false);
            Check(select.RuntimeMessages(GH_RuntimeMessageLevel.Error).Count>0&&select.Params.Output[0].VolatileDataCount==0,"invalid ID rejects and clears prior models");
            doc.Dispose();stage=2;
            return "PASSED "+checks+" Grasshopper integration checks.";
        }
        return "Complete: "+checks+" checks";
    }
    public static string ShowChooser() {
        if(!catalogTask.IsCompleted)return "Catalog not ready";
        chooser=new ResStockChooser(catalogTask.GetAwaiter().GetResult(),new Dictionary<string,string>(),new[]{100010},true);
        var timer=new Eto.Forms.UITimer{Interval=2.0};timer.Elapsed+=(s,e)=>{timer.Stop();chooser.Close(false);timer.Dispose();};timer.Start();
        bool result=chooser.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow);chooser.Dispose();
        Check(!result,"chooser renders and cancels without committing selection");return "Chooser opened and closed successfully. Total checks: "+checks;
    }
}
}
