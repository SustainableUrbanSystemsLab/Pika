using System;
using System.Linq;
using Grasshopper.Kernel.Types;
namespace PlugInSolar {
public abstract class HouseholdGoo<T>:ResStockGoo<T> where T:class {
    public override string TypeDescription=>"Pika household-energy structured data; values, assumptions and provenance";
}
public sealed class HouseholdRulesData:HouseholdGoo<HouseholdPolicy>{public HouseholdRulesData(){}public HouseholdRulesData(HouseholdPolicy p){Value=HouseholdChecks.Copy(p);}public override IGH_Goo Duplicate()=>new HouseholdRulesData{Value=Copy()};public override string TypeName=>"Grid Rules";}
public sealed class HouseholdTariffData:HouseholdGoo<HouseholdPolicy>{public HouseholdTariffData(){}public HouseholdTariffData(HouseholdPolicy p){Value=HouseholdChecks.Copy(p);}public override IGH_Goo Duplicate()=>new HouseholdTariffData{Value=Copy()};public override string TypeName=>"Local Tariff";}
public sealed class HouseholdReportData:HouseholdGoo<HouseholdReport>{public HouseholdReportData(){}public HouseholdReportData(HouseholdReport p){Value=p;}public override IGH_Goo Duplicate()=>new HouseholdReportData{Value=Copy()};public override string TypeName=>"Energy Balance Report";}
public sealed class HouseholdRatiosData:HouseholdGoo<HouseholdRatios>{public HouseholdRatiosData(){}public HouseholdRatiosData(HouseholdRatios p){Value=p;}public override IGH_Goo Duplicate()=>new HouseholdRatiosData{Value=Copy()};public override string TypeName=>"Energy Ratios";}
public sealed class HouseholdSummaryData:HouseholdGoo<HouseholdSummary>{public HouseholdSummaryData(){}public HouseholdSummaryData(HouseholdSummary p){Value=p;}public override IGH_Goo Duplicate()=>new HouseholdSummaryData{Value=Copy()};public override string TypeName=>"Monthly Energy Balance";public override string ToString()=>Value==null?"Empty monthly balance":Value+"\n"+Value.Ratios+"\n"+(Value.CompleteMonth?"Complete month":"Partial month");}
public sealed class HouseholdHourData:HouseholdGoo<HouseholdHour>{public HouseholdHourData(){}public HouseholdHourData(HouseholdHour p){Value=p;}public override IGH_Goo Duplicate()=>new HouseholdHourData{Value=Copy()};public override string TypeName=>"Hourly Energy Balance";}
public sealed class HouseholdBillData:HouseholdGoo<HouseholdBillReport>{public HouseholdBillData(){}public HouseholdBillData(HouseholdBillReport p){Value=p;}public override IGH_Goo Duplicate()=>new HouseholdBillData{Value=Copy()};public override string TypeName=>"Electricity Bill Report";}
public sealed class HouseholdBillMonthData:HouseholdGoo<HouseholdBillMonth>{public HouseholdBillMonthData(){}public HouseholdBillMonthData(HouseholdBillMonth p){Value=p;}public override IGH_Goo Duplicate()=>new HouseholdBillMonthData{Value=Copy()};public override string TypeName=>"Monthly Electricity Bill";}
public static class HouseholdAdapters {
    public static T Goo<T>(IGH_Goo input) where T:class{object value=input;if(value is GH_ObjectWrapper w)value=w.Value;if(value is T result)return result;throw new ArgumentException("Expected "+typeof(T).Name+" from the corresponding Pika component; formatted text and numeric totals are not structured inputs.");}
    public static HouseholdSeries Demand(ResStockProfile p){
        if(p==null||p.Model==null||p.IntervalEnds==null||p.DemandKwh==null)throw new ArgumentException("Invalid ResStock profile.");
        p.Model.Validate();if(p.TimeConvention!="Fixed EST (UTC-05:00), interval end; no DST conversion")throw new ArgumentException("Unsupported demand time convention.");
        return new HouseholdSeries{Starts=p.IntervalEnds.Select(t=>new DateTimeOffset(DateTime.SpecifyKind(t,DateTimeKind.Unspecified),TimeSpan.FromHours(-5)).AddMinutes(-p.IntervalMinutes)).ToArray(),EnergyKwh=p.DemandKwh.ToArray(),Minutes=p.IntervalMinutes,Source=p.Source+" | "+p.Model.Key,Weather=p.Weather};
    }
    public static HouseholdSeries Ac(PvAcResult p){
        p.Validate();if(Math.Abs(p.StepHours-1)>1e-9)throw new ArgumentException("Initial household workflow requires hourly Pika AC Results.");
        double total=p.ArrayPowerW.Sum()*p.StepHours/1000;if(Math.Abs(total-p.TotalAcKwh)>Math.Max(1e-6,total*1e-8))throw new ArgumentException("AC power series does not reconcile with its energy ledger.");
        return new HouseholdSeries{Starts=p.IntervalStarts.Select(HouseholdChecks.Time).ToArray(),EnergyKwh=p.ArrayPowerW.Select(w=>w*p.StepHours/1000).ToArray(),Source=p.WeatherSource??"Unknown EPW source (legacy AC results)",Weather=p.WeatherSource??"Unknown",Minutes=60};
    }
}
}
