using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PlugInSolar {
public static class HouseholdEngine {
    public static (DateTimeOffset? Start,DateTimeOffset? End) Period(string value){
        if(string.IsNullOrWhiteSpace(value))return (null,null);var parts=value.Split('/');if(parts.Length!=2)throw new ArgumentException("Period must be start/end, using ISO timestamps with offsets; end is exclusive.");
        var start=HouseholdChecks.Time(parts[0].Trim());var end=HouseholdChecks.Time(parts[1].Trim());if(start>=end||start.Minute!=0||end.Minute!=0||start.Second!=0||end.Second!=0||start.Ticks%TimeSpan.TicksPerHour!=0||end.Ticks%TimeSpan.TicksPerHour!=0)throw new ArgumentException("Period requires increasing whole-hour boundaries.");return(start,end);
    }
    public static HouseholdReport Calculate(HouseholdSeries demand,HouseholdSeries pv,HouseholdPolicy rules,string modelKey,string period="",bool allowMixedWeather=false,bool calendarAlignment=false){
        rules.ValidateRules();demand=demand.Hourly();pv=pv.Hourly();
        bool matched=!string.IsNullOrEmpty(demand.WeatherIdentity)&&demand.WeatherIdentity==pv.WeatherIdentity;
        if(!matched&&!allowMixedWeather)throw new ArgumentException("Demand/PV weather compatibility is unknown or different. Explicitly enable 'Allow mixed/unknown weather' in Energy Balance's menu to calculate a reference scenario.");
        if(calendarAlignment&&!allowMixedWeather)throw new ArgumentException("Calendar-year mapping requires explicit mixed-weather scenario acceptance.");
        var notes=new List<string>{matched?"Matching weather identity supplied.":"Mixed/unknown weather reference scenario: demand was not resimulated for the PV EPW.","Hourly, no battery; ideal export control within each hour. Not instantaneous export-compliance verification.","PV self-consumption uses available AC PV before curtailment. After-curtailment self-consumption is a separate diagnostic; it reaches 100% under zero export whenever delivered PV is positive."};
        var offset=demand.Starts[0].Offset;var requested=Period(period);
        Dictionary<string,double> calendar=null;Dictionary<DateTimeOffset,double> exact=null;
        string CalendarKey(DateTimeOffset t)=>t.ToOffset(offset).ToString("MM-dd-HH",CultureInfo.InvariantCulture);
        if(calendarAlignment){calendar=new Dictionary<string,double>();for(int i=0;i<pv.Starts.Length;i++)if(!calendar.TryAdd(CalendarKey(pv.Starts[i]),pv.EnergyKwh[i]))throw new ArgumentException("PV calendar mapping has duplicate month/day/hour keys (multiple years). Select one representative year.");notes.Add("Explicit calendar mapping: PV month/day/hour aligned to demand in "+offset+" standard-time offset; source years are different scenarios, not synchronized weather.");}
        else exact=pv.Starts.Select((t,i)=>(t,i)).ToDictionary(x=>x.t,x=>pv.EnergyKwh[x.i]);
        bool Contains(DateTimeOffset t)=>calendarAlignment?calendar.ContainsKey(CalendarKey(t)):exact.ContainsKey(t);
        var available=demand.Starts.Where(Contains).ToArray();if(available.Length==0)throw new ArgumentException("Demand and AC output have no matching hours. If comparing different reference years, enable explicit calendar mapping; do not align by list position.");
        var start=requested.Start?.ToOffset(offset)??available.First();var end=requested.End?.ToOffset(offset)??available.Last().AddHours(1);
        if(start<demand.Starts.First()||end>demand.Starts.Last().AddHours(1))throw new ArgumentException("Requested period extends outside demand coverage.");
        rules.CheckPeriod(start,end);
        var hours=new List<HouseholdHour>();
        for(int i=0;i<demand.Starts.Length;i++){
            var time=demand.Starts[i];if(time<start||time>=end)continue;
            if(!Contains(time))throw new ArgumentException("PV coverage is missing hour "+time.ToString("O")+". Missing hours are not filled with zero.");
            double l=demand.EnergyKwh[i],g=calendarAlignment?calendar[CalendarKey(time)]:exact[time],direct=Math.Min(l,g),surplus=Math.Max(g-l,0);
            double export=rules.ExportMode=="unrestricted"?surplus:rules.ExportMode=="zero_export"?0:Math.Min(surplus,rules.ExportLimitKw.Value);
            hours.Add(new HouseholdHour{Start=time,Demand=l,AvailablePv=g,DirectUse=direct,Import=Math.Max(l-g,0),Export=export,Surplus=surplus,Curtailed=surplus-export});
        }
        if(hours.Count==0||hours[0].Start!=start||hours.Last().Start.AddHours(1)!=end)throw new ArgumentException("Requested period does not have complete hourly coverage.");
        if(!requested.Start.HasValue&&(start!=demand.Starts.First()||end!=demand.Starts.Last().AddHours(1)))notes.Add("Default period uses shared coverage only; this is a partial demand-year comparison.");
        if(!string.IsNullOrEmpty(rules.ScenarioDate))notes.Add("Rules held fixed at scenario date "+rules.ScenarioDate+"; profile weather/calendar year does not specify the policy year.");
        notes.Add("Configuration "+rules.ConfigId+" @ "+rules.Version+" ("+rules.Basis+"). Uploaded "+rules.UploadedDate+"; reviewed "+rules.ReviewedDate+".");
        var result=new HouseholdReport{ModelKey=modelKey,DemandSource=demand.Source,PvSource=pv.Source,Rules=HouseholdChecks.Copy(rules),Hours=hours.ToArray(),Notes=notes.ToArray()};Validate(result);return result;
    }
    public static void Validate(HouseholdReport report){
        if(report?.Hours==null||report.Hours.Length==0||report.Rules==null)throw new ArgumentException("Missing structured Energy Balance report.");report.Rules.ValidateRules();
        for(int i=0;i<report.Hours.Length;i++){
            var h=report.Hours[i];foreach(var x in new[]{h.Demand,h.AvailablePv,h.DirectUse,h.Import,h.Export,h.Surplus,h.Curtailed,h.DeliveredPv})HouseholdChecks.Nonnegative(x,"Energy report value");
            if(i>0&&(h.Start-report.Hours[i-1].Start!=TimeSpan.FromHours(1)||h.Start.Offset!=report.Hours[0].Start.Offset))throw new ArgumentException("Report has inconsistent hourly timestamps.");
            double tol=1e-8*Math.Max(1,Math.Max(h.Demand,h.AvailablePv));
            if(Math.Abs(h.Demand-h.DirectUse-h.Import)>tol||Math.Abs(h.AvailablePv-h.DirectUse-h.Export-h.Curtailed)>tol||Math.Abs(h.DirectUse-Math.Min(h.Demand,h.AvailablePv))>tol||Math.Abs(h.Surplus-Math.Max(h.AvailablePv-h.Demand,0))>tol)throw new ArgumentException("Energy report conservation or direct-use calculation is invalid.");
            if(report.Rules.ExportMode=="zero_export"&&h.Export>tol||report.Rules.ExportMode=="limited"&&h.Export>report.Rules.ExportLimitKw.Value+tol)throw new ArgumentException("Report export exceeds its recorded rule.");
        }
        var sum=report.Summary;foreach(var x in new[]{sum.Demand,sum.AvailablePv,sum.Import,sum.Export,sum.Curtailed})HouseholdChecks.Nonnegative(x,"Period total");
    }
    public static HouseholdHour[] View(HouseholdReport report,string period){Validate(report);var p=Period(period);var start=p.Start??report.Hours.First().Start;var end=p.End??report.Hours.Last().Start.AddHours(1);if(start<report.Hours.First().Start||end>report.Hours.Last().Start.AddHours(1))throw new ArgumentException("ViewPeriod is outside the calculated report.");return report.Hours.Where(h=>h.Start>=start&&h.Start<end).ToArray();}
    public static HouseholdBillReport Bill(HouseholdReport report,HouseholdPolicy tariff){
        Validate(report);tariff.ValidateTariff();tariff.CheckPeriod(report.Hours.First().Start,report.Hours.Last().Start.AddHours(1));
        if(tariff.State!=report.Rules.State)throw new ArgumentException("Tariff state differs from the report's Grid Rules state.");
        if(report.Hours.Any(h=>h.Export>0)&&!tariff.ExportRate.HasValue)throw new ArgumentException("Exports exist but export compensation is unknown. Supply an explicit rate, including zero for an unpaid-export assumption.");
        var months=report.Monthly.Select(m=>new HouseholdBillMonth{Month=m.Start.ToString("yyyy-MM",CultureInfo.InvariantCulture),Complete=m.CompleteMonth,BaselineEnergyCharge=m.Demand*tariff.ImportRate.Value,ImportCharge=m.Import*tariff.ImportRate.Value,ExportCredit=m.Export*(tariff.ExportRate??0),FixedBefore=m.CompleteMonth||tariff.FixedBefore==0?tariff.FixedBefore:null,FixedAfter=m.CompleteMonth||tariff.FixedAfter==0?tariff.FixedAfter:null}).ToArray();
        foreach(var m in months)foreach(var value in new[]{m.BaselineEnergyCharge,m.ImportCharge,m.ExportCredit})HouseholdChecks.Nonnegative(value,"Bill charge");
        return new HouseholdBillReport{Tariff=HouseholdChecks.Copy(tariff),ModelKey=report.ModelKey,Months=months};
    }
}
}
