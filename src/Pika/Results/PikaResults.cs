using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.Json;
using Grasshopper.Kernel.Types;
namespace PlugInSolar {
public sealed class ResultMetric {
 public string Key {get;set;} public string Label {get;set;} public string Unit {get;set;}="kWh";
 public string Definition {get;set;} public string Aggregation {get;set;}="sum";
 public string Numerator {get;set;} public string Denominator {get;set;}
 public double?[] Values {get;set;}=Array.Empty<double?>();
}
public sealed class ResultTable {
 public string Name {get;set;} public string[] Columns {get;set;} public string[][] Rows {get;set;}
}
public sealed class PikaResult {
 public int SchemaVersion {get;set;}=1; public string Kind {get;set;} public string Name {get;set;}
 public string[] Times {get;set;}=Array.Empty<string>(); public double StepHours {get;set;}=1;
 public string TimeConvention {get;set;}="Source local interval starts; fixed offset retained (no browser timezone conversion).";
 public string[] Notes {get;set;}=Array.Empty<string>(); public List<ResultMetric> Metrics {get;set;}=new List<ResultMetric>();
 public List<ResultTable> Tables {get;set;}=new List<ResultTable>();
 public string[] PanelIds {get;set;}=Array.Empty<string>(); public double[][] PanelPowerW {get;set;}
 public double? PanelAreaM2 {get;set;} public double? PanelCapacityKw {get;set;}
 public void Validate(){
  if(SchemaVersion!=1||string.IsNullOrEmpty(Kind))throw new ArgumentException("Unsupported Results format.");
  if(Metrics.Select(x=>x.Key).Distinct().Count()!=Metrics.Count)throw new ArgumentException("Duplicate metric keys.");
  foreach(var m in Metrics){if(m.Values.Length!=Times.Length)throw new ArgumentException("Metric/time mismatch: "+m.Label);if(m.Values.Any(v=>v.HasValue&&!double.IsFinite(v.Value)))throw new ArgumentException("Nonfinite metric.");}
  if(PanelPowerW!=null&&(PanelPowerW.Length!=PanelIds.Length||PanelPowerW.Any(x=>x.Length!=Times.Length)))throw new ArgumentException("Panel/time mismatch.");
 }
}
public sealed class PikaResultsData:ResStockGoo<PikaResult> {
 public PikaResultsData(){} public PikaResultsData(PikaResult value){value.Validate();Value=value;}
 public override IGH_Goo Duplicate()=>new PikaResultsData(Copy());
 public override string TypeName=>"Pika Results";
 public override string ToString()=>Value==null?"Empty Results":Value.Name+" · "+Value.Times.Length+" records · connect to Pika Results Viewer";
}
public static class PikaResults {
 static string N(double x)=>x.ToString("G17",CultureInfo.InvariantCulture);
 static ResultMetric Metric(string key,string label,IEnumerable<double> values,string unit="kWh",string definition=null,string aggregation="sum")=>new ResultMetric{Key=key,Label=label,Unit=unit,Definition=definition??label,Aggregation=aggregation,Values=values.Select(x=>(double?)x).ToArray()};
 static void Ratio(PikaResult r,string key,string label,string a,string b){var n=r.Metrics.Single(x=>x.Key==a);var d=r.Metrics.Single(x=>x.Key==b);r.Metrics.Add(new ResultMetric{Key=key,Label=label,Unit="%",Definition="100 × "+n.Label+" / "+d.Label+"; N/A when denominator is zero.",Aggregation="ratio",Numerator=a,Denominator=b,Values=n.Values.Select((v,i)=>d.Values[i]>0?100*v/d.Values[i]:null).ToArray()});}
 public static PikaResult Dc(PvDcResult d,PvExposureResult exposure=null){
  var r=Generation("DC",d.PanelIds,d.IntervalStarts,d.StepHours,d.PanelPowerW,d.WeatherSource);
  r.PanelCapacityKw=d.Module.EffectivePowerW/1000;
  r.Notes=new[]{"DC electricity before wiring/inverter losses. Soiling: "+d.SoilingPct+"%. Weather: "+d.WeatherSource,d.SelectionNote??"", "Solar irradiation (kWh/m²) is incident solar energy per area; it is NOT electrical energy."};
  if(exposure!=null){
   if(exposure.AreaM2.Distinct().Count()==1)r.PanelAreaM2=exposure.AreaM2[0];
   var area=exposure.AreaM2.Sum();
   r.Metrics.Add(Metric("irradiation","Area-weighted solar irradiation",Enumerable.Range(0,r.Times.Length).Select(t=>exposure.Poa.Select((row,i)=>row[t]*exposure.AreaM2[i]).Sum()/area*d.StepHours/1000),"kWh/m²","Area-weighted mean incident irradiation across panel surfaces; not DC generation."));
   r.Tables.Add(new ResultTable{Name="Solar exposure — full calculation period",Columns=new[]{"Panel ID","Area (m²)","Irradiation (kWh/m²)","Incident solar (kWh)","Shading reduction (%)"},Rows=exposure.Ids.Select((id,i)=>new[]{id,N(exposure.AreaM2[i]),N(exposure.Irradiation[i]),N(exposure.AreaM2[i]*exposure.Irradiation[i]),N(exposure.ShadingReductionPct[i])}).ToArray()});
   r.Notes=r.Notes.Concat(new[]{exposure.Report??""}).ToArray();
  }return r;
 }
 static PikaResult Generation(string kind,string[] ids,string[] times,double step,double[][] power,string weather){var r=new PikaResult{Kind="generation",Name="PV "+kind+" Energy",Times=times,StepHours=step,PanelIds=ids,PanelPowerW=power,Notes=new[]{"Weather: "+weather}};var sum=Enumerable.Range(0,times.Length).Select(i=>power.Sum(p=>p[i])).ToArray();r.Metrics.Add(Metric("energy",kind+" Energy",sum.Select(v=>v*step/1000)));r.Metrics.Add(Metric("power",kind+" Power",sum,"W","Interval-average electrical power; aggregated by duration-weighted mean.","mean"));return r;}
 public static PikaResult Ac(PvAcResult a){var r=Generation("AC",a.PanelIds,a.IntervalStarts,a.StepHours,a.PanelPowerW,a.WeatherSource);r.Tables.Add(new ResultTable{Name="Loss ledger — full calculation period",Columns=new[]{"Stage","Energy (kWh)"},Rows=new[]{new[]{"Input DC",N(a.InputDcKwh)},new[]{"DC wiring loss",N(a.DcWiringLossKwh)},new[]{"Conversion loss",N(a.ConversionLossKwh)},new[]{"Clipping loss",N(a.ClippingLossKwh)},new[]{"AC wiring loss",N(a.AcWiringLossKwh)},new[]{"Output AC",N(a.TotalAcKwh)}}});return r;}
 public static PikaResult Balance(HouseholdReport b){
  var r=new PikaResult{Kind="balance",Name="Energy Balance · "+b.ModelKey,Times=b.Hours.Select(h=>h.Start.ToString("O")).ToArray(),Notes=b.Notes.Concat(new[]{"Demand: "+b.DemandSource,"PV: "+b.PvSource,b.Rules.Info(),"Hourly no-battery model. Surplus is before export/curtailment. Ratios use sums over the selected period."}).ToArray()};
  var fields=new (string,string,Func<HouseholdHour,double>)[]{("demand","Demand",h=>h.Demand),("available","Available PV",h=>h.AvailablePv),("delivered","Delivered PV",h=>h.DeliveredPv),("direct","Direct PV use",h=>h.DirectUse),("import","Grid import",h=>h.Import),("export","Grid export",h=>h.Export),("surplus","Surplus PV",h=>h.Surplus),("curtailed","Curtailed PV",h=>h.Curtailed),("balance","PV minus demand",h=>h.Balance)};
  foreach(var f in fields)r.Metrics.Add(Metric(f.Item1,f.Item2,b.Hours.Select(f.Item3)));
  Ratio(r,"ss","Self-sufficiency","direct","demand");Ratio(r,"sc","Self-consumption after curtailment","direct","delivered");Ratio(r,"sc_available","PV self-consumption","direct","available");Ratio(r,"pv_demand","Delivered PV / demand","delivered","demand");Ratio(r,"curtailed_share","PV curtailment","curtailed","available");return r;
 }
 public static PikaResult Bill(HouseholdBillReport b){var r=new PikaResult{Kind="bill",Name="Electricity Bill · "+b.ModelKey,Times=b.Months.Select(m=>m.Month).ToArray(),TimeConvention="Monthly billing records; partial-month totals remain N/A when fixed charges cannot be allocated.",Notes=new[]{b.ToString(),b.Tariff.Info(),"Flat buy/sell model. No tiers, TOU, taxes/riders or credit rollover. Full monthly records only; daily/hourly bill estimates are not fabricated."}};
 var fields=new (string,string,Func<HouseholdBillMonth,double?>)[]{("before","Before PV",m=>m.Before),("after","After PV",m=>m.After),("savings","Savings",m=>m.Savings),("baseline_energy","Baseline energy charge",m=>m.BaselineEnergyCharge),("import_charge","Import charge",m=>m.ImportCharge),("export_credit","Export credit",m=>m.ExportCredit),("fixed_before","Fixed charge before",m=>m.FixedBefore),("fixed_after","Fixed charge after",m=>m.FixedAfter)};
 foreach(var f in fields)r.Metrics.Add(new ResultMetric{Key=f.Item1,Label=f.Item2,Unit="USD",Definition=f.Item2,Values=b.Months.Select(f.Item3).ToArray()});return r;}
 public static PikaResult Profile(ResStockProfile p){var r=new PikaResult{Kind="profile",Name="Household · "+p.Model.Id,StepHours=p.IntervalMinutes/60.0,Times=p.IntervalEnds.Select(t=>t.AddMinutes(-p.IntervalMinutes).ToString("yyyy-MM-ddTHH:mm:ss")+"-05:00").ToArray(),Notes=p.Notes.Concat(new[]{p.Model.ToString(),p.Source,p.TimeConvention,"Viewer converts interval-end source timestamps to interval starts.","Weather: "+p.Weather}).ToArray()};r.Metrics.Add(Metric("demand","Demand",p.DemandKwh));r.Tables.Add(new ResultTable{Name="Household metadata",Columns=new[]{"Field","Value"},Rows=p.Model.Fields.Select(k=>new[]{k.Key,k.Value}).ToArray()});return r;}
 public static PikaResult Unwrap(object v){while(v is GH_ObjectWrapper w)v=w.Value;if(v is PikaResultsData r)return r.Value;if(v is PvDcData d)return Dc(d.Data);if(v is PvAcData a)return Ac(a.Data);if(v is HouseholdReportData h)return Balance(h.Value);if(v is HouseholdBillData b)return Bill(b.Value);if(v is ResStockProfileData p)return Profile(p.Value);throw new ArgumentException("Connect Pika Results, DC/AC Results, Energy Balance Report, BillReport or ResStock Profile directly. Text Panels are not structured results.");}
}
}
