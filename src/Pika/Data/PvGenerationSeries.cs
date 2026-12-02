using System;
using System.Linq;
using System.Globalization;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
namespace PlugInSolar {
public sealed class PvGenerationSeries {
 public string Kind {get;set;}
 public string[] PanelIds {get;set;}
 public string[] IntervalStarts {get;set;}
 public double StepHours {get;set;}
 public double[][] PanelPowerW {get;set;}
 public double[] SolarElevation {get;set;}
 public double? Latitude {get;set;}
 public double? Longitude {get;set;}
 public string Attribution {get;set;}
 public void Validate(){
  if(Kind!="DC"&&Kind!="AC")throw new ArgumentException("Series kind must be DC or AC.");
  PvSeries.ValidateTime(IntervalStarts,StepHours);
  if(PanelIds==null||PanelIds.Length==0||PanelIds.Any(string.IsNullOrWhiteSpace)||PanelIds.Distinct().Count()!=PanelIds.Length||PanelPowerW==null||PanelPowerW.Length!=PanelIds.Length)throw new ArgumentException("Series needs unique nonempty panel IDs and aligned power rows.");
  foreach(var row in PanelPowerW)PvSeries.Array(row,IntervalStarts.Length,"Panel power",0);
  if(SolarElevation!=null)PvSeries.Array(SolarElevation,IntervalStarts.Length,"Solar elevation",-90,90);
  if(Latitude.HasValue)PvSeries.Check(Latitude.Value,"Latitude",-90,90);
  if(Longitude.HasValue)PvSeries.Check(Longitude.Value,"Longitude",-180,180);
 }
 public static PvGenerationSeries FromDc(PvDcResult d){d.Validate();return new PvGenerationSeries{Kind="DC",PanelIds=d.PanelIds,IntervalStarts=d.IntervalStarts,StepHours=d.StepHours,PanelPowerW=d.PanelPowerW,SolarElevation=d.SolarElevation,Latitude=d.Latitude,Longitude=d.Longitude,Attribution="Modeled module DC before inverter and wiring losses. "+d.SelectionNote};}
 public static PvGenerationSeries FromAc(PvAcResult d){d.Validate();return new PvGenerationSeries{Kind="AC",PanelIds=d.PanelIds,IntervalStarts=d.IntervalStarts,StepHours=d.StepHours,PanelPowerW=d.PanelPowerW,SolarElevation=d.SolarElevation,Latitude=d.Latitude,Longitude=d.Longitude,Attribution="Allocated shares of physical inverter AC after conversion, per-channel limits when specified, inverter clipping and wiring losses; not independently measured panel AC."};}
 public static GH_Structure<GH_String> HourlyText(string[] ids,string[] starts,double[][] values){
  var tree=new GH_Structure<GH_String>();
  for(int p=0;p<ids.Length;p++)tree.AppendRange(values[p].Select((v,t)=>new GH_String(ids[p]+" | "+starts[t]+" | "+v.ToString("0.###",CultureInfo.InvariantCulture)+" W")),new GH_Path(p));
  return tree;
 }
}
public sealed class PvGenerationData:PvJsonData<PvGenerationSeries> {
 public PvGenerationData(){} public PvGenerationData(PvGenerationSeries s):base(s){}
 protected override void Validate(PvGenerationSeries s)=>s.Validate();
 public override string TypeName=>"PV Generation Series";
 public override string TypeDescription=>"Common DC/AC panel series: interval starts, hourly mean W, duration, monthly integration and solar metadata";
 public override IGH_Goo Duplicate()=>IsValid?new PvGenerationData(Data):new PvGenerationData();
 public override string ToString(){if(!IsValid)return "Invalid generation series";var s=Data;return $"PV {s.Kind} · {s.PanelIds.Length} panels × {s.IntervalStarts.Length} intervals";}
}
}
