using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Text.Json;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Eto.Forms;
namespace PlugInSolar {
public sealed class PikaResultsViewerComponent:GH_Component {
 readonly List<PikaResult> results=new List<PikaResult>(); ResultsWindow window;
 public PikaResultsViewerComponent():base("Pika Results Viewer","Results Viewer","Pick and check DC, AC, household balance and bills. Connect one or several structured Results. Dates, tables, panel distributions, comparisons and PNG/CSV export are available in the window. No simulation is rerun.","Pika","05 Visualization"){}
 public override Guid ComponentGuid=>new Guid("79723de1-c403-4d22-95f2-a9f58c89e13e");
 protected override System.Drawing.Bitmap Icon=>Assets.Icon("05_Pika_Results_Viewer");
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Viewer Data","Viewer Data","Connect matching Viewer Data outputs. Existing DC/AC calculation data, Balance Report, BillReport and ResStock Profile are also accepted. Connect directly, not through a text Panel.",GH_ParamAccess.tree);p[0].Optional=true;}
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddTextParameter("Status","Status","Connected result sources and validation errors.",GH_ParamAccess.item);}
 public override void CreateAttributes(){m_attributes=new PvActionAttributes(this,()=>"Open Results Viewer…",(c,p)=>Open());}
 public void Open(){if(window==null){window=new ResultsWindow();window.Closed+=(s,e)=>window=null;window.Show();}window.Update(results);window.BringToFront();}
 protected override void BeforeSolveInstance(){results.Clear();base.BeforeSolveInstance();}
 protected override void SolveInstance(IGH_DataAccess da){ PikaPortNames.Refresh(this);
  var errors=new List<string>();if(da.GetDataTree<IGH_Goo>(0,out var tree))foreach(var item in tree.AllData(true)){try{var r=PikaResults.Unwrap(item);r.Validate();results.Add(r);}catch(Exception e){errors.Add(e.Message);}}
  foreach(var e in errors.Distinct())AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,e);
  da.SetData(0,results.Count+" result sources. "+string.Join("\n",errors));Message=results.Count+" sources";
 }
 protected override void AfterSolveInstance(){base.AfterSolveInstance();var snapshot=results.ToArray();if(window!=null)Application.Instance.AsyncInvoke(()=>window?.Update(snapshot));}
 public override void RemovedFromDocument(GH_Document document){window?.Close();base.RemovedFromDocument(document);}
}
public sealed class ResultsWindow:Form {
 readonly WebView web=new WebView();string data="[]";bool ready;
 public ResultsWindow(){
  Title="Pika · Results Viewer";
  Owner=Rhino.UI.RhinoEtoApp.MainWindow;
  // Grasshopper is itself a floating window on macOS; keep this modeless viewer above it.
  Topmost=true;
  var area=Screen.PrimaryScreen.WorkingArea;
  ClientSize=new Eto.Drawing.Size(Math.Min(1180,(int)area.Width-60),Math.Min(780,(int)area.Height-80));
  MinimumSize=new Eto.Drawing.Size(Math.Min(850,ClientSize.Width),Math.Min(550,ClientSize.Height));
  Location=new Eto.Drawing.Point((int)(area.X+(area.Width-ClientSize.Width)/2),(int)(area.Y+(area.Height-ClientSize.Height)/2));
  var png=new Button{Text="Export PNG"};var csv=new Button{Text="Export CSV"};var save=new Button{Text="Save comparison session"};var load=new Button{Text="Load comparison session"};
  png.Click+=async(s,e)=>{try{var v=await web.ExecuteScriptAsync("return JSON.stringify(pikaExport('png'))");Export(v,true);}catch(Exception ex){MessageBox.Show(this,ex.Message);}};
  csv.Click+=async(s,e)=>{try{var v=await web.ExecuteScriptAsync("return JSON.stringify(pikaExport('csv'))");Export(v,false);}catch(Exception ex){MessageBox.Show(this,ex.Message);}};
  save.Click+=async(s,e)=>{try{var v=await web.ExecuteScriptAsync("return JSON.stringify(pikaSession())");using var dlg=new SaveFileDialog{Title="Save pinned comparisons",FileName="pika-comparisons.json"};if(dlg.ShowDialog(this)==DialogResult.Ok)File.WriteAllText(dlg.FileName,v);}catch(Exception ex){MessageBox.Show(this,ex.Message);}};
  load.Click+=async(s,e)=>{try{using var dlg=new OpenFileDialog{Title="Load pinned comparisons"};if(dlg.ShowDialog(this)!=DialogResult.Ok)return;var json=File.ReadAllText(dlg.FileName);using var parsed=JsonDocument.Parse(json);await web.ExecuteScriptAsync("pikaLoadSession("+parsed.RootElement.GetRawText()+")");}catch(Exception ex){MessageBox.Show(this,ex.Message);}};
  // Nest the toolbar: sharing its five columns constrained WebView to the first button's width.
  var toolbar=new DynamicLayout{Spacing=new Eto.Drawing.Size(6,6)};
  toolbar.AddRow(png,csv,save,load,null);
  var layout=new DynamicLayout{Padding=new Eto.Drawing.Padding(8),Spacing=new Eto.Drawing.Size(6,6)};
  layout.AddRow(toolbar);
  layout.Add(web,xscale:true,yscale:true);
  Content=layout;
  web.DocumentLoaded+=(s,e)=>{ready=true;web.ExecuteScript("pikaUpdate("+data+")");};
  using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("PlugInSolar.Assets.results-viewer.html");using var reader=new StreamReader(stream);web.LoadHtml(reader.ReadToEnd());
 }
 public void Update(IEnumerable<PikaResult> values){data=JsonSerializer.Serialize(values);if(ready)web.ExecuteScript("pikaUpdate("+data+")");}
 void Export(string json,bool png){
  using var doc=JsonDocument.Parse(json);var root=doc.RootElement;if(root.TryGetProperty("error",out var error))throw new Exception(error.GetString());
  using var dialog=new SaveFileDialog{Title=png?"Export chart":"Export current table",FileName=png?"pika-results.png":"pika-results.csv"};if(dialog.ShowDialog(this)!=DialogResult.Ok)return;
  var content=root.GetProperty("content").GetString();if(png)File.WriteAllBytes(dialog.FileName,Convert.FromBase64String(content.Substring(content.IndexOf(',')+1)));else File.WriteAllText(dialog.FileName,content,new System.Text.UTF8Encoding(true));
 }
}
}
