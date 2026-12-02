using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;

namespace PlugInSolar {
public enum ResStockWorkState { Idle, Loading, Ready, Failed, Cancelled }
public abstract class ResStockAsyncComponent:GH_Component {
    protected ResStockWorkState WorkState {get;private set;}
    protected bool IsWorking => work!=null&&(WorkState==ResStockWorkState.Loading||!work.IsCompleted);
    Task<object> work;CancellationTokenSource cancel;string jobKey;bool suspended;
    protected string WorkStatus="";
    protected ResStockAsyncComponent(string name,string nickname,string description):base(name,nickname,description,"Pika","04 Household Energy"){}
    protected T Request<T>(string key,bool start,Func<CancellationToken,Task<T>> action) where T:class {
        if(jobKey!=null&&jobKey!=key)ResetWork();
        if(suspended){WorkState=ResStockWorkState.Cancelled;WorkStatus="Request cancelled. Click the component button to retry.";return null;}
        if(work==null){if(!start){WorkState=ResStockWorkState.Idle;WorkStatus="Use the component button to load data.";return null;}jobKey=key;cancel=new CancellationTokenSource();var token=cancel.Token;work=Task.Run<object>(async()=>await action(token).ConfigureAwait(false),token);}
        if(!work.IsCompleted){WorkState=ResStockWorkState.Loading;WorkStatus="Loading in background…";Message="Loading…";return null;}
        Message=null;var value=(T)work.GetAwaiter().GetResult();WorkState=ResStockWorkState.Ready;WorkStatus="Ready";return value;
    }
    protected void ResetWork(bool suspend=false){suspended=suspend;WorkState=suspend?ResStockWorkState.Cancelled:ResStockWorkState.Idle;cancel?.Cancel();if(work!=null)_=work.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);work=null;jobKey=null;cancel=null;}
    protected override void AfterSolveInstance(){base.AfterSolveInstance();if(IsWorking){var doc=OnPingDocument();doc?.ScheduleSolution(150,d=>{if(OnPingDocument()==d)ExpireSolution(false);});}}
    protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu){base.AppendAdditionalComponentMenuItems(menu);Menu_AppendItem(menu,"Cancel / reset pending request",(s,e)=>{ResetWork(true);Message=null;ExpireSolution(true);});}
    public override void RemovedFromDocument(GH_Document d){ResetWork();base.RemovedFromDocument(d);}
    public override void DocumentContextChanged(GH_Document d,GH_DocumentContext c){if(c==GH_DocumentContext.Close||c==GH_DocumentContext.Unloaded)ResetWork();base.DocumentContextChanged(d,c);}
    protected void Error(IGH_DataAccess da,int status,Exception e){WorkState=ResStockWorkState.Failed;Message="Failed";string s=e.GetBaseException().Message;da.SetData(status,s);AddRuntimeMessage(GH_RuntimeMessageLevel.Error,s);}
}
public sealed class ResStockSelectComponent:ResStockAsyncComponent {
    List<int> selected=new List<int>();Dictionary<string,string> filters=new Dictionary<string,string>();bool metric=true,requested,lastRefresh;
    ResStockCatalog catalog;string activePath="";int revision;
    List<ResStockModel> snapshots=new List<ResStockModel>();int savedMatchCount;
    public ResStockSelectComponent():base("Pika Select ResStock Household","RS Select","Choose representative Georgia households. Downloads the 2025 AMY2018 baseline catalog once; no manual metadata file is required. Existing PV and batteries are excluded. Click the button to prepare the catalog, then choose households."){}
    public override Guid ComponentGuid=>new Guid("c5480449-0302-4a4a-b869-6024156bf84d");
    protected override Bitmap Icon=>Assets.Icon("04_Pika_Select_ResStock_Household");
    protected override void RegisterInputParams(GH_InputParamManager p){int i=p.AddIntegerParameter("ModelIDs","IDs","Optional exact model IDs override chooser selection, within the supported catalog.",GH_ParamAccess.list);p[i].Optional=true;p[i].DataMapping=GH_DataMapping.Flatten;i=p.AddTextParameter("CatalogPath","File","Optional 2025 AMY2018 baseline CSV, TSV, CSV.gz or official tar-in-gzip metadata. Empty downloads Georgia automatically.",GH_ParamAccess.item);p[i].Optional=true;p.AddBooleanParameter("Refresh","Refresh","False-to-true refreshes the catalog. Button/right-click can retry after an error.",GH_ParamAccess.item,false);}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Models","Models","Source-qualified model references → ResStock Load.",GH_ParamAccess.list);p.AddTextParameter("Summary","Summary","Selected household characteristics.",GH_ParamAccess.list);p.AddIntegerParameter("MatchCount","Count","Catalog records satisfying saved chooser filters.",GH_ParamAccess.item);p.AddTextParameter("Status","Status","Catalog state, source and limitations.",GH_ParamAccess.item);}
    public override void CreateAttributes(){m_attributes=new PvActionAttributes(this,()=>IsWorking?"Loading catalog…":WorkState==ResStockWorkState.Failed?"Retry catalog":catalog==null?"Prepare household catalog…":"Pick household model…",(c,p)=>Choose(),()=>!IsWorking,()=>IsWorking?"Preparing household metadata in the background. Please wait.":"Prepare the catalog once, then choose representative households in the selection window.",()=>IsWorking?PvActionState.Loading:WorkState==ResStockWorkState.Failed?PvActionState.Failed:catalog!=null?PvActionState.Ready:PvActionState.Normal);}
    void Choose(){if(IsWorking)return;if(catalog==null){requested=true;ResetWork();ExpireSolution(true);return;}var dialog=new ResStockChooser(catalog,filters,selected,metric);if(dialog.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow)){RecordUndoEvent("Select ResStock households");selected=dialog.SelectedIds;filters=dialog.Filters;metric=dialog.Metric;ExpireSolution(true);}dialog.Dispose();}
    protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu){base.AppendAdditionalComponentMenuItems(menu);Menu_AppendItem(menu,"Pick household model…",(s,e)=>Choose());Menu_AppendItem(menu,"Refresh catalog",(s,e)=>{revision++;requested=true;catalog=null;ResetWork();ExpireSolution(true);});}
    protected override void SolveInstance(IGH_DataAccess da){ PikaPortNames.Refresh(this);try{
        string path="";da.GetData(1,ref path);bool refresh=false;da.GetData(2,ref refresh);if(refresh&&!lastRefresh){revision++;requested=true;ResetWork();catalog=null;}lastRefresh=refresh;
        if(path!=activePath){activePath=path;catalog=null;selected.Clear();snapshots.Clear();filters.Clear();requested=true;}
        var ids=new List<int>();bool explicitIds=da.GetDataList(0,ids);if(Params.Input[0].SourceCount>0&&!explicitIds)throw new ArgumentException("Connected ModelIDs contains no IDs.");
        if(catalog==null&&!requested&&!explicitIds&&snapshots.Count>0&&revision==0){
            da.SetDataList(0,snapshots.Select(m=>new ResStockModelData(m)));da.SetDataList(1,snapshots.Select(m=>m.ToString()));da.SetData(2,savedMatchCount);da.SetData(3,"Restored saved model metadata without downloading. Click Prepare catalog to browse or refresh.");return;
        }
        bool fetch=requested||explicitIds||selected.Count>0||!string.IsNullOrWhiteSpace(path);
        string key=path+"|"+revision;
        catalog=Request(key,fetch,t=>new ResStockStore().CatalogAsync(path,revision>0,t));
        if(catalog==null){da.SetData(3,WorkStatus);return;}requested=false;
        var selectedIds=(explicitIds?ids:selected).Distinct().OrderBy(x=>x).ToArray();var byId=catalog.Models.ToDictionary(m=>m.Id);
        foreach(int id in selectedIds)if(!byId.ContainsKey(id))throw new ArgumentException("Model "+id+" is absent or excluded (existing PV/battery/failed simulation). Choose an eligible Georgia baseline model.");
        var models=selectedIds.Select(id=>byId[id]).ToArray();snapshots=models.ToList();savedMatchCount=catalog.Filter(filters).Count();da.SetDataList(0,models.Select(m=>new ResStockModelData(m)));da.SetDataList(1,models.Select(m=>m+"\n"+ResStockRelease.Label));da.SetData(2,catalog.Filter(filters).Count());
        da.SetData(3,models.Length==0?"Catalog ready. Click Choose household to select records.":models.Length+" selected. "+ResStockRelease.Label+". Catalog: "+catalog.Source+". Simulated representative households, not address-specific measurements.");
    }catch(Exception e){Error(da,3,e);}}
    public override bool Write(GH_IO.Serialization.GH_IWriter w){w.SetString("Snapshots",JsonSerializer.Serialize(snapshots));w.SetInt32("SavedMatchCount",savedMatchCount);w.SetString("CatalogPath",activePath);w.SetString("SelectedIds",JsonSerializer.Serialize(selected));w.SetString("Filters",JsonSerializer.Serialize(filters));w.SetBoolean("Metric",metric);w.SetString("Release",ResStockRelease.Id);return base.Write(w);}
    public override bool Read(GH_IO.Serialization.GH_IReader r){if(r.ItemExists("Snapshots"))snapshots=JsonSerializer.Deserialize<List<ResStockModel>>(r.GetString("Snapshots"))??new List<ResStockModel>();if(r.ItemExists("SavedMatchCount"))savedMatchCount=r.GetInt32("SavedMatchCount");if(r.ItemExists("CatalogPath"))activePath=r.GetString("CatalogPath");if(r.ItemExists("SelectedIds"))selected=JsonSerializer.Deserialize<List<int>>(r.GetString("SelectedIds"))??new List<int>();if(r.ItemExists("Filters"))filters=JsonSerializer.Deserialize<Dictionary<string,string>>(r.GetString("Filters"))??new Dictionary<string,string>();if(r.ItemExists("Metric"))metric=r.GetBoolean("Metric");return base.Read(r);}
}
public sealed class ResStockLoadComponent:ResStockAsyncComponent {
    bool buttonRequested,selectionChanged;
    string selectionKey;
    string readySummary="";
    bool HasModels => Params.Input[0].VolatileData.AllData(true).Any(x=>x!=null);
    string ButtonLabel => !HasModels?"Select models first":IsWorking?"Loading profiles…":WorkState==ResStockWorkState.Ready?"✓ Loaded · Reload":WorkState==ResStockWorkState.Failed?"Retry loading":WorkState==ResStockWorkState.Cancelled?"Cancelled · Retry":"Load profiles";
    string ButtonTip => !HasModels?"Connect Models from ResStock Select before loading.":WorkState==ResStockWorkState.Ready?readySummary+"\nReload reads the profiles again, reusing cached files when available.":IsWorking?"Loading the selected profiles in the background. Duplicate requests are disabled. Use the right-click menu to cancel.":"Click once to load the selected household profiles. No chooser window opens. AutoLoad=True loads automatically when the selection changes.";
    void LoadNow(){if(!HasModels||IsWorking)return;buttonRequested=true;ResetWork();ExpireSolution(true);}

    public ResStockLoadComponent():base("Pika Load ResStock Profile","RS Load","Download and cache selected baseline household electricity profiles. Outputs kWh per interval in fixed EST, interval-end timestamps. No weather resimulation. Click Load profiles once, or use AutoLoad=True to load automatically when inputs change."){}
    public override Guid ComponentGuid=>new Guid("e074a40c-594c-4da4-8bb7-8b9864b87a48");
    protected override Bitmap Icon=>Assets.Icon("04_Pika_Load_ResStock_Profile");
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Models","Models","Source-qualified Models from ResStock Select.",GH_ParamAccess.list);p[0].DataMapping=GH_DataMapping.Flatten;p[0].Optional=true;p.AddBooleanParameter("AutoLoad","AutoLoad","True automatically loads when the model selection, resolution or offline setting changes. False uses the button. Completed profiles remain until inputs change.",GH_ParamAccess.item,false);p.AddTextParameter("Resolution","Step","Hourly or Native (15 minutes).",GH_ParamAccess.item,"Hourly");p.AddBooleanParameter("Offline","Offline","Use cached files only; never download.",GH_ParamAccess.item,false);}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Demand Profile","Demand Profile","Structured consumption and timestamps → Pika Energy Balance Demand Profile. One branch per household.",GH_ParamAccess.tree);p.AddNumberParameter("Demand","kWh","Electricity consumption per interval, not kW.",GH_ParamAccess.tree);p.AddTextParameter("Time","Time","ISO 8601 interval ends with fixed -05:00 offset.",GH_ParamAccess.tree);p.AddNumberParameter("AnnualDemand","Annual","Complete-year sum, kWh.",GH_ParamAccess.tree);p.AddTextParameter("Metadata","Meta","Model/source/time/units information.",GH_ParamAccess.tree);p.AddTextParameter("Status","Status","Retrieval state and modeling notes.",GH_ParamAccess.item);p.AddGenericParameter("Viewer Data","Viewer Data","Household metadata and consumption → Pika Results Viewer.",GH_ParamAccess.list);}
    public override void CreateAttributes(){m_attributes=new PvActionAttributes(this,()=>ButtonLabel,(c,p)=>LoadNow(),()=>HasModels&&!IsWorking,()=>ButtonTip,()=>IsWorking?PvActionState.Loading:WorkState==ResStockWorkState.Ready?PvActionState.Ready:WorkState==ResStockWorkState.Failed?PvActionState.Failed:PvActionState.Normal);}
    protected override void SolveInstance(IGH_DataAccess da){ PikaPortNames.Refresh(this);try{
        var items=new List<IGH_Goo>();if(!da.GetDataList(0,items)||items.Count==0){ResetWork();selectionKey=null;selectionChanged=false;readySummary="";Message="No model";da.SetData(5,"Connect Models from ResStock Select, then click Load profiles or enable AutoLoad.");return;}
        var models=new List<ResStockModel>();foreach(var item in items){object v=item is GH_ObjectWrapper w?w.Value:item;if(v is ResStockModelData g)v=g.Value;if(!(v is ResStockModel model))throw new ArgumentException("Models must come from ResStock Select; text/IDs alone are not profiles.");model.Validate();models.Add(model);}
        if(models.Select(m=>m.Key).Distinct().Count()!=models.Count)throw new ArgumentException("Duplicate model references.");
        bool load=false,offline=false;string resolution="Hourly";da.GetData(1,ref load);da.GetData(2,ref resolution);da.GetData(3,ref offline);
        if(!string.Equals(resolution,"Hourly",StringComparison.OrdinalIgnoreCase)&&!string.Equals(resolution,"Native",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Resolution must be Hourly or Native.");bool hourly=resolution.Equals("Hourly",StringComparison.OrdinalIgnoreCase);
        string key=string.Join("|",models.Select(m=>m.Key+":"+m.CatalogHash))+"|"+hourly+"|"+offline;
        selectionChanged=selectionKey!=null&&selectionKey!=key||selectionChanged;selectionKey=key;
        var profiles=Request(key,load||buttonRequested,async t=>{var store=new ResStockStore();var list=new List<ResStockProfile>();foreach(var model in models)list.Add(await store.LoadAsync(model,hourly,offline,t).ConfigureAwait(false));return list;});buttonRequested=false;
        if(profiles==null){Message=IsWorking?"Loading…":WorkState==ResStockWorkState.Cancelled?"Cancelled":selectionChanged?"Selection changed":"Not loaded";da.SetData(5,WorkStatus);return;}
        selectionChanged=false;
        var pTree=new GH_Structure<IGH_Goo>();var demand=new GH_Structure<GH_Number>();var time=new GH_Structure<GH_String>();var annual=new GH_Structure<GH_Number>();var meta=new GH_Structure<GH_String>();
        for(int i=0;i<profiles.Count;i++){var p=profiles[i];var branch=new GH_Path(i);pTree.Append(new ResStockProfileData(p),branch);demand.AppendRange(p.DemandKwh.Select(x=>new GH_Number(x)),branch);time.AppendRange(p.IntervalEnds.Select(x=>new GH_String(x.ToString("yyyy-MM-ddTHH:mm:ss")+"-05:00")),branch);if(p.IsFullYear)annual.Append(new GH_Number(p.TotalKwh),branch);meta.Append(new GH_String(JsonSerializer.Serialize(new{Model=p.Model,Unit="kWh/interval",p.IntervalMinutes,p.TimeConvention,p.Weather,p.Source,p.SourceHash,p.RetrievedUtc})),branch);}
        readySummary=string.Join("\n",profiles.Select(p=>"Model "+p.Model.Id+" · "+p.DemandKwh.Length.ToString("N0")+" × "+p.IntervalMinutes+" min · "+p.TotalKwh.ToString("N1")+" kWh/year"));
        Message=profiles.Count+ (profiles.Count==1?" home":" homes")+" · "+profiles[0].DemandKwh.Length.ToString("N0")+(hourly?" hours":" intervals");
        da.SetDataList(6,profiles.Select(p=>new PikaResultsData(PikaResults.Profile(p))));da.SetDataTree(0,pTree);da.SetDataTree(1,demand);da.SetDataTree(2,time);da.SetDataTree(3,annual);da.SetDataTree(4,meta);da.SetData(5,"Loaded: "+profiles.Count+" households.\n"+readySummary+"\n"+string.Join(" ",profiles.SelectMany(p=>p.Notes).Distinct()));
    }catch(Exception e){Error(da,5,e);}finally{buttonRequested=false;}}
    public override bool Read(GH_IO.Serialization.GH_IReader reader){
        bool result=base.Read(reader);
        // Rename in place after GH restores old parameter labels; preserve IDs, data and wires.
        var input=Params.Input[1];input.Name="AutoLoad";
        if(input.NickName=="Load"||input.NickName=="AutoLoad")input.NickName="AutoLoad";
        input.Description="True automatically loads when inputs change. False uses the Load profiles button. Completed profiles remain until inputs change.";
        Params.Input[0].Optional=true;return result;
    }
}
}
