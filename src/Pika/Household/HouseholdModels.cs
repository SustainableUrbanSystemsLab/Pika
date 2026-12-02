using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PlugInSolar {
public static class HouseholdChecks {
    public static void Nonnegative(double x,string name){if(!double.IsFinite(x)||x<0)throw new ArgumentException(name+" must be a finite nonnegative value.");}
    public static DateTimeOffset Time(string s){if(s==null||!Regex.IsMatch(s,@"(Z|[+-]\d{2}:\d{2})$")||!DateTimeOffset.TryParse(s,CultureInfo.InvariantCulture,DateTimeStyles.None,out var t))throw new ArgumentException("Use an ISO timestamp with explicit offset, e.g. 2018-01-01T00:00:00-05:00.");return t;}
    public static string Number(double? x,string suffix="")=>x.HasValue?x.Value.ToString("0.###",CultureInfo.InvariantCulture)+suffix:"N/A";
    public static T Copy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value));
}
public sealed class HouseholdPolicy {
    public string PriceMode {get;set;}="manual"; public string PricePeriod {get;set;} public string PriceRetrievedUtc {get;set;} public string PriceSource {get;set;} public string RuleEvidence {get;set;}="user_assumption";
    public string ConfigId {get;set;} public string Version {get;set;} public string State {get;set;} public string Name {get;set;} public string Scope {get;set;}
    public string ExportMode {get;set;} public double? ExportLimitKw {get;set;} public string ControlBasis {get;set;}
    public string BillingMethod {get;set;}="flat_buy_sell";
    public double? ImportRate {get;set;} public double? ExportRate {get;set;} public double? FixedBefore {get;set;} public double? FixedAfter {get;set;}
    public string ScenarioDate {get;set;} public string Basis {get;set;} public string EffectiveFrom {get;set;} public string EffectiveTo {get;set;} public string Source {get;set;} public string ReviewedDate {get;set;} public string UploadedDate {get;set;}
    public void ValidateRules(){
        if(!new[]{"manual","eia_average"}.Contains(PriceMode))throw new ArgumentException("Unknown price mode.");
        if(!new[]{"user_assumption","official_source"}.Contains(RuleEvidence))throw new ArgumentException("Unknown rule evidence.");
        if(RuleEvidence=="official_source"&&(string.IsNullOrWhiteSpace(Source)||string.IsNullOrWhiteSpace(ReviewedDate)||string.IsNullOrWhiteSpace(EffectiveFrom)))throw new ArgumentException("Official-source rules need a source, review date and effective start. This does not certify applicability to an installation.");
        if(string.IsNullOrWhiteSpace(ConfigId)||string.IsNullOrWhiteSpace(Version)||string.IsNullOrWhiteSpace(State)||string.IsNullOrWhiteSpace(Name)||string.IsNullOrWhiteSpace(Scope))throw new ArgumentException("Configuration ID, version, state, name and scope are required.");
        if(!new[]{"unrestricted","limited","zero_export"}.Contains(ExportMode))throw new ArgumentException("Unknown export_mode; use unrestricted, limited or zero_export.");
        if(!new[]{"verified","state_average","user_assumption"}.Contains(Basis))throw new ArgumentException("Information basis must be verified, state_average or user_assumption.");
        if(ExportMode=="limited"){if(!ExportLimitKw.HasValue)throw new ArgumentException("Limited export requires an export_limit_kw.");HouseholdChecks.Nonnegative(ExportLimitKw.Value,"Export limit");}
        if(ExportMode!="unrestricted"&&!new[]{"confirmed","assumed"}.Contains(ControlBasis))throw new ArgumentException("Limited/zero export needs confirmed or explicitly assumed export control.");
        if(Basis=="verified"&&(string.IsNullOrWhiteSpace(Source)||string.IsNullOrWhiteSpace(ReviewedDate)||string.IsNullOrWhiteSpace(EffectiveFrom)))throw new ArgumentException("Verified records require sources, review date and effective start.");
        foreach(var pair in new[]{(ScenarioDate,"scenario date"),(UploadedDate,"upload date"),(ReviewedDate,"review date"),(EffectiveFrom,"effective start"),(EffectiveTo,"effective end")})if(!string.IsNullOrEmpty(pair.Item1)&&!DateTime.TryParseExact(pair.Item1,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))throw new ArgumentException("Invalid "+pair.Item2+"; use yyyy-MM-dd.");
        if(string.IsNullOrEmpty(UploadedDate))throw new ArgumentException("Information upload date is required.");
        if(!string.IsNullOrEmpty(EffectiveFrom)&&!string.IsNullOrEmpty(EffectiveTo)&&string.CompareOrdinal(EffectiveFrom,EffectiveTo)>0)throw new ArgumentException("Effective end precedes start.");
    }
    public void ValidateTariff(){
        ValidateRules();if(PriceMode=="manual"&&Basis=="state_average"&&(Source??"").IndexOf("EIA",StringComparison.OrdinalIgnoreCase)>=0&&(FixedBefore>0||FixedAfter>0))throw new ArgumentException("This CSV combines an EIA average price with separate fixed charges. Open Grid Rules and use stored EIA pricing, or supply a utility energy-only rate in manual mode.");if(PriceMode=="eia_average"&&(FixedBefore!=0||FixedAfter!=0))throw new ArgumentException("EIA average already includes fixed-charge effects. Separate fixed charges must be zero in average-price mode.");if(BillingMethod!="flat_buy_sell")throw new ArgumentException("Unsupported billing method. Initial support: flat_buy_sell only; no net-metering rollover, tiers, TOU or minimum bills.");
        if(!ImportRate.HasValue||!FixedBefore.HasValue||!FixedAfter.HasValue)throw new ArgumentException("Pricing incomplete: supply import_rate, fixed_charge_before and fixed_charge_after. Missing is not zero.");
        HouseholdChecks.Nonnegative(ImportRate.Value,"Purchase rate");HouseholdChecks.Nonnegative(FixedBefore.Value,"Baseline fixed charge");HouseholdChecks.Nonnegative(FixedAfter.Value,"Post-PV fixed charge");
        if(ExportRate.HasValue)HouseholdChecks.Nonnegative(ExportRate.Value,"Export rate");
    }
    public void CheckPeriod(DateTimeOffset start,DateTimeOffset end){
        if(!string.IsNullOrEmpty(ScenarioDate)){start=new DateTimeOffset(DateTime.ParseExact(ScenarioDate,"yyyy-MM-dd",CultureInfo.InvariantCulture),start.Offset);end=start.AddDays(1);}
        if(!string.IsNullOrEmpty(EffectiveFrom)&&start.Date<DateTime.ParseExact(EffectiveFrom,"yyyy-MM-dd",CultureInfo.InvariantCulture))throw new ArgumentException("Analysis begins before the configuration's effective date.");
        if(!string.IsNullOrEmpty(EffectiveTo)&&end.DateTime>DateTime.ParseExact(EffectiveTo,"yyyy-MM-dd",CultureInfo.InvariantCulture).AddDays(1))throw new ArgumentException("Analysis extends beyond the configuration's effective end date.");
    }
    public string Info()=>"Price mode: "+PriceMode+(PriceMode=="eia_average"?" — EIA state-average estimate; fixed charges not added separately.\nPrice period: "+PricePeriod+"; retrieved: "+PriceRetrievedUtc+"\nPrice source: U.S. Energy Information Administration (EIA), "+PriceSource:"")+"\nRule evidence: "+RuleEvidence+"\n"+Name+" · "+State+" · "+Scope+"\nBasis: "+Basis+"; export: "+ExportMode+"; control: "+ControlBasis+"\nPurchase: "+HouseholdChecks.Number(ImportRate.HasValue?ImportRate*100:null," ¢/kWh")+"; export: "+HouseholdChecks.Number(ExportRate.HasValue?ExportRate*100:null," ¢/kWh")+"\nMonthly charges before/after: "+HouseholdChecks.Number(FixedBefore," USD")+" / "+HouseholdChecks.Number(FixedAfter," USD")+"\nEffective: "+EffectiveFrom+" through "+EffectiveTo+"\nScenario date (optional): "+ScenarioDate+"\nSource: "+Source+"\nLast reviewed: "+ReviewedDate+"\nInformation uploaded: "+UploadedDate+"\nConfiguration: "+ConfigId+" @ "+Version;
    public override string ToString()=>Info();
}
public sealed class HouseholdSeries {
    public DateTimeOffset[] Starts {get;set;}=Array.Empty<DateTimeOffset>();
    public double[] EnergyKwh {get;set;}=Array.Empty<double>();
    public int Minutes {get;set;}=60;
    public string Source {get;set;}
    public string Weather {get;set;}
    // Only populate with an independently established identical weather source identity.
    public string WeatherIdentity {get;set;}
    public void Validate(){
        if(Starts==null||EnergyKwh==null||Starts.Length==0||Starts.Length!=EnergyKwh.Length||Minutes<=0||Minutes>60||60%Minutes!=0)throw new ArgumentException("Profile requires aligned timestamps, energy and an interval dividing one hour.");
        for(int i=0;i<Starts.Length;i++){HouseholdChecks.Nonnegative(EnergyKwh[i],"Interval energy");if(Starts[i].Second!=0||Starts[i].Ticks%TimeSpan.TicksPerMinute!=0||Starts[i].Minute%Minutes!=0)throw new ArgumentException("Profile intervals are not aligned to the clock.");if(i>0&&(Starts[i]-Starts[i-1]!=TimeSpan.FromMinutes(Minutes)||Starts[i].Offset!=Starts[0].Offset))throw new ArgumentException("Profile has gaps, duplicate/unsorted timestamps or changing UTC offsets.");}
    }
    public HouseholdSeries Hourly(){Validate();if(Minutes==60)return this;int n=60/Minutes;if(Starts.Length%n!=0||Starts[0].Minute!=0)throw new ArgumentException("Hourly aggregation requires complete clock hours.");var result=new HouseholdSeries{Starts=new DateTimeOffset[Starts.Length/n],EnergyKwh=new double[Starts.Length/n],Source=Source,Weather=Weather,WeatherIdentity=WeatherIdentity};for(int i=0;i<result.Starts.Length;i++){result.Starts[i]=Starts[i*n];for(int j=0;j<n;j++)result.EnergyKwh[i]+=EnergyKwh[i*n+j];}return result;}
}
public sealed class HouseholdHour {
    public DateTimeOffset Start {get;set;} public double Demand {get;set;} public double AvailablePv {get;set;} public double DirectUse {get;set;} public double Import {get;set;} public double Export {get;set;} public double Surplus {get;set;} public double Curtailed {get;set;}
    public double DeliveredPv=>AvailablePv-Curtailed;
    public double Balance=>AvailablePv-Demand;
    public double? SelfSufficiency=>Demand>0?100*DirectUse/Demand:(double?)null;
    public override string ToString()=>Start.ToString("O")+" | demand "+Demand.ToString("0.###")+" | AC PV "+AvailablePv.ToString("0.###")+" | direct "+DirectUse.ToString("0.###")+" | import "+Import.ToString("0.###")+" | export "+Export.ToString("0.###")+" | curtailed "+Curtailed.ToString("0.###")+" kWh";
}
public sealed class HouseholdRatios {
    public double? SelfSufficiency {get;set;} public double? SelfConsumption {get;set;} public double? AvailableSelfConsumption {get;set;} public double? PvToDemand {get;set;} public double? CurtailedShare {get;set;}
    public override string ToString()=>"Self-sufficiency: "+HouseholdChecks.Number(SelfSufficiency,"%")+"\nPV self-consumption (before curtailment): "+HouseholdChecks.Number(AvailableSelfConsumption,"%")+"\nSelf-consumption after curtailment: "+HouseholdChecks.Number(SelfConsumption,"%")+"\nDelivered PV / demand: "+HouseholdChecks.Number(PvToDemand,"%")+"\nCurtailed / available PV: "+HouseholdChecks.Number(CurtailedShare,"%");
}
public sealed class HouseholdSummary {
    public DateTimeOffset Start {get;set;} public DateTimeOffset End {get;set;} public bool CompleteMonth {get;set;}
    public double Demand {get;set;} public double AvailablePv {get;set;} public double DeliveredPv {get;set;} public double DirectUse {get;set;} public double Import {get;set;} public double Export {get;set;} public double Surplus {get;set;} public double Curtailed {get;set;}
    public HouseholdRatios Ratios=>new HouseholdRatios{SelfSufficiency=Demand>0?100*DirectUse/Demand:(double?)null,AvailableSelfConsumption=AvailablePv>0?100*DirectUse/AvailablePv:(double?)null,SelfConsumption=DeliveredPv>0?100*DirectUse/DeliveredPv:(double?)null,PvToDemand=Demand>0?100*DeliveredPv/Demand:(double?)null,CurtailedShare=AvailablePv>0?100*Curtailed/AvailablePv:(double?)null};
    public static HouseholdSummary From(IEnumerable<HouseholdHour> source){var a=source.ToArray();if(a.Length==0)throw new ArgumentException("Empty reporting period.");var start=a.First().Start;var end=a.Last().Start.AddHours(1);return new HouseholdSummary{Start=start,End=end,CompleteMonth=start.Day==1&&start.TimeOfDay==TimeSpan.Zero&&end==start.AddMonths(1),Demand=a.Sum(h=>h.Demand),AvailablePv=a.Sum(h=>h.AvailablePv),DeliveredPv=a.Sum(h=>h.DeliveredPv),DirectUse=a.Sum(h=>h.DirectUse),Import=a.Sum(h=>h.Import),Export=a.Sum(h=>h.Export),Surplus=a.Sum(h=>h.Surplus),Curtailed=a.Sum(h=>h.Curtailed)};}
    public override string ToString()=>"Period: "+Start.ToString("O")+" → "+End.ToString("O")+" (end exclusive)\nDemand: "+Demand.ToString("0.###")+" kWh\nAvailable AC PV: "+AvailablePv.ToString("0.###")+" kWh\nDelivered AC PV: "+DeliveredPv.ToString("0.###")+" kWh\nDirect PV use: "+DirectUse.ToString("0.###")+" kWh\nGrid import / export: "+Import.ToString("0.###")+" / "+Export.ToString("0.###")+" kWh\nSurplus / curtailed PV: "+Surplus.ToString("0.###")+" / "+Curtailed.ToString("0.###")+" kWh";
}
public sealed class HouseholdReport {
    public string ModelKey {get;set;} public string DemandSource {get;set;} public string PvSource {get;set;}
    public HouseholdPolicy Rules {get;set;} public string[] Notes {get;set;}=Array.Empty<string>();
    public HouseholdHour[] Hours {get;set;}=Array.Empty<HouseholdHour>();
    public HouseholdSummary Summary=>HouseholdSummary.From(Hours);
    public HouseholdSummary[] Monthly=>Hours.GroupBy(h=>h.Start.ToString("yyyy-MM",CultureInfo.InvariantCulture)).Select(g=>HouseholdSummary.From(g)).ToArray();
    public override string ToString()=>"Household: "+ModelKey+"\n"+Summary+"\n"+string.Join("\n",Notes);
}
public sealed class HouseholdBillMonth {
    public string Month {get;set;} public bool Complete {get;set;} public double BaselineEnergyCharge {get;set;} public double ImportCharge {get;set;} public double ExportCredit {get;set;}
    public double? FixedBefore {get;set;} public double? FixedAfter {get;set;}
    public double? Before=>FixedBefore.HasValue?BaselineEnergyCharge+FixedBefore.Value:(double?)null;
    public double? After=>FixedAfter.HasValue?ImportCharge-ExportCredit+FixedAfter.Value:(double?)null;
    public double? Savings=>Before-After;
    public override string ToString()=>Month+(Complete?"":Before.HasValue&&After.HasValue?" (partial month; zero fixed charges)":" (partial month — totals withheld)")+" | before "+HouseholdChecks.Number(Before," USD")+" | after "+HouseholdChecks.Number(After," USD")+" | savings "+HouseholdChecks.Number(Savings," USD")+" | energy charges before/import/export credit "+BaselineEnergyCharge.ToString("0.##")+" / "+ImportCharge.ToString("0.##")+" / "+ExportCredit.ToString("0.##")+" USD";
}
public sealed class HouseholdBillReport {
    public HouseholdPolicy Tariff {get;set;} public string ModelKey {get;set;} public HouseholdBillMonth[] Months {get;set;}
    public double? Before=>Months.All(m=>m.Before.HasValue)?Months.Sum(m=>m.Before.Value):(double?)null;
    public double? After=>Months.All(m=>m.After.HasValue)?Months.Sum(m=>m.After.Value):(double?)null;
    public double? Savings=>Before-After;
    public override string ToString()=>(Tariff.Basis=="verified"?"Modeled electricity bill":"Electricity cost estimate — "+Tariff.Basis)+"\nHousehold: "+ModelKey+"\nBefore PV: "+HouseholdChecks.Number(Before," USD")+"\nAfter PV: "+HouseholdChecks.Number(After," USD")+"\nSavings: "+HouseholdChecks.Number(Savings," USD")+"\nImport charges: "+Months.Sum(m=>m.ImportCharge).ToString("0.##")+" USD\nExport credit: "+Months.Sum(m=>m.ExportCredit).ToString("0.##")+" USD\nFixed charges before/after: "+HouseholdChecks.Number(Months.All(m=>m.FixedBefore.HasValue)?Months.Sum(m=>m.FixedBefore.Value):(double?)null," USD")+" / "+HouseholdChecks.Number(Months.All(m=>m.FixedAfter.HasValue)?Months.Sum(m=>m.FixedAfter.Value):(double?)null," USD");
}
}
