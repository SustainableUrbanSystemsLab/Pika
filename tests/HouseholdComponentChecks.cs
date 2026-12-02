using System;
using System.Linq;
using System.Reflection;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using GH_IO.Serialization;
namespace PlugInSolar {
public static class HouseholdComponentChecks {
 static int count;
 static void Check(bool x,string name){if(!x)throw new Exception("FAILED: "+name);count++;}
 static void Good(GH_Component c)=>Check(!c.RuntimeMessages(GH_RuntimeMessageLevel.Error).Any(),c.Name+": "+string.Join(";",c.RuntimeMessages(GH_RuntimeMessageLevel.Error)));
 static T Output<T>(GH_Component c,int i) where T:class=>HouseholdAdapters.Goo<T>(c.Params.Output[i].VolatileData.AllData(true).FirstOrDefault() ?? throw new Exception(c.Name+" output "+i+" empty; "+string.Join(";",c.RuntimeMessages(GH_RuntimeMessageLevel.Error))));
 static void Input(GH_Component c,int i,IGH_Goo value){var p=(Param_GenericObject)c.Params.Input[i];p.PersistentData.Clear();p.PersistentData.Append(value);p.ExpireSolution(false);}
 public static string Run(){
 count=0;using var doc=new GH_Document();doc.Enabled=true;
 var rules=new HouseholdGridRulesComponent();var energy=new HouseholdEnergyBalanceComponent();var hourly=new HouseholdHourlyBalanceComponent();var bill=new HouseholdBillCalculatorComponent();
 foreach(var c in new GH_Component[]{rules,energy,hourly,bill})doc.AddObject(c,false);
 ((Param_String)rules.Params.Input[1]).PersistentData.Append(new GH_String("ga-research-export"));
 var start=new DateTime(2018,1,1);int n=744;
 var profile=new ResStockProfile{Model=new ResStockModel{Id=1},IntervalMinutes=60,IntervalEnds=Enumerable.Range(1,n).Select(i=>start.AddHours(i)).ToArray(),DemandKwh=Enumerable.Repeat(1d,n).ToArray(),Source="Synthetic integration fixture"};
 var ac=new PvAcResult{PanelIds=new[]{"P01"},IntervalStarts=Enumerable.Range(0,n).Select(i=>new DateTimeOffset(start.AddHours(i),TimeSpan.FromHours(-5)).ToString("O")).ToArray(),StepHours=1,PanelPowerW=new[]{Enumerable.Repeat(2000d,n).ToArray()},ArrayPowerW=Enumerable.Repeat(2000d,n).ToArray(),Months=new[]{"2018-01"},MonthlyEnergyKwh=new[]{1488d},InputDcKwh=1488,TotalAcKwh=1488,WeatherSource="Synthetic PV fixture"};
 Input(energy,0,new ResStockProfileData(profile));Input(energy,1,new PvAcData(ac));energy.Params.Input[2].AddSource(rules.Params.Output[0]);hourly.Params.Input[0].AddSource(energy.Params.Output[0]);bill.Params.Input[0].AddSource(energy.Params.Output[0]);bill.Params.Input[1].AddSource(rules.Params.Output[1]);
 doc.NewSolution(false);Good(rules);Check(energy.RuntimeMessages(GH_RuntimeMessageLevel.Error).Any()&&!energy.Params.Output[0].VolatileData.AllData(true).Any(x=>x!=null),"unknown weather requires explicit acceptance; inputs="+string.Join(",",energy.Params.Input.Select(p=>p.Name+":"+p.VolatileDataCount))+"; rules="+rules.Params.Output[3].VolatileData.AllData(true).FirstOrDefault()+"; errors="+string.Join(";",energy.RuntimeMessages(GH_RuntimeMessageLevel.Error)));
 energy.ConfigureScenario(true,false);doc.NewSolution(false);Good(energy);Good(hourly);Check(bill.RuntimeMessages(GH_RuntimeMessageLevel.Error).Any(),"blank bundled rates reject billing");
 var report=Output<HouseholdReportData>(energy,0);Check(report.Value.Summary.Export==744&&report.Value.Summary.Import==0,"wired hourly balance");Check(hourly.Params.Output[0].VolatileDataCount==744&&hourly.Params.Output[4].VolatileDataCount==744,"hourly output count");Check(energy.Params.Output[2].VolatileDataCount==1,"monthly output count");
 var tariff=HouseholdChecks.Copy(Output<HouseholdTariffData>(rules,1).Value);tariff.PriceMode="manual";tariff.Basis="user_assumption";tariff.ImportRate=.15;tariff.ExportRate=.05;tariff.FixedBefore=10;tariff.FixedAfter=12;
 bill.Params.Input[1].RemoveAllSources();Input(bill,1,new HouseholdTariffData(tariff));doc.NewSolution(false);Good(bill);Check(Math.Abs(Output<HouseholdBillData>(bill,0).Value.Savings.Value-146.8)<1e-8,"wired bill savings");
 var archive=new GH_Archive();Check(archive.AppendObject(report,"Report"),"serialize report");var restored=new HouseholdReportData();Check(archive.ExtractObject(restored,"Report")&&restored.Value.Hours.Length==744,"restore hourly report");var duplicate=(HouseholdReportData)report.Duplicate();duplicate.Value.Hours[0].Demand=99;Check(report.Value.Hours[0].Demand==1,"report deep duplicate");
 var settingsOnly=new HouseholdEnergyBalanceComponent();settingsOnly.ConfigureScenario(true,false);var settings=new GH_LooseChunk("Energy");Check(settingsOnly.Write(settings),"write scenario settings");var clone=new HouseholdEnergyBalanceComponent();Check(clone.Read(settings),"read scenario settings");doc.AddObject(clone,false);Input(clone,0,new ResStockProfileData(profile));Input(clone,1,new PvAcData(ac));clone.Params.Input[2].AddSource(rules.Params.Output[0]);doc.NewSolution(false);Good(clone);Check(clone.Params.Output[0].VolatileDataCount==1,"weather acceptance persists");
 ((Param_String)rules.Params.Input[1]).PersistentData.Clear();((Param_String)rules.Params.Input[1]).PersistentData.Append(new GH_String("missing-id"));rules.Params.Input[1].ExpireSolution(false);doc.NewSolution(false);Check(!rules.Params.Output[0].VolatileData.AllData(true).Any(x=>x!=null)&&!energy.Params.Output[0].VolatileData.AllData(true).Any(x=>x!=null),"invalid rule clears downstream results");
 var acComponent=new PvAcCalculatorComponent();Check(acComponent.Params.Output.Count==9&&acComponent.Params.Output[7].Name=="AC Power Data","additive AC structured output");
 // Exercise actual DC -> AC component -> household adapter, not only a synthetic AC wrapper.
 doc.AddObject(acComponent,false);var module=new PvModuleSpecs{Model="Fixture",Manufacturer="Fixture",PowerW=410,EfficiencyPct=21,GammaPmaxPctPerC=-.36,Vmp=31.38,Voc=37.41,Imp=13.07,Isc=13.9};
 var dc=new PvDcResult{Module=module,PanelIds=new[]{"P01"},IntervalStarts=ac.IntervalStarts,StepHours=1,PanelPowerW=new[]{Enumerable.Repeat(100d,n).ToArray()},WeatherSource="fixture.epw"};
 var config=PvInverterValidation.Configure(dc.PanelIds,module,PvInverterCatalog.Get("EZ1-LV"),new[]{"INV01 | 1 | S1 | P01"});
 Input(acComponent,0,new PvDcData(dc));Input(acComponent,1,new PvElectricalData(config));doc.NewSolution(false);Good(acComponent);var actual=Output<PvAcData>(acComponent,7).Data;Check(actual.WeatherSource=="fixture.epw","weather provenance reaches AC output");Check(Math.Abs(HouseholdAdapters.Ac(actual).EnergyKwh.Sum()-actual.TotalAcKwh)<1e-8,"actual AC power to kWh adapter");
 var legacy=new LegacyCompactAcCalculatorComponent();doc.AddObject(legacy,false);
 Check(legacy.Params.Output[5].Name=="AC Power Data","legacy household output position retained");
 Input(legacy,0,new PvDcData(dc));Input(legacy,1,new PvElectricalData(config));doc.NewSolution(false);Good(legacy);
 Check(Math.Abs(Output<PvAcData>(legacy,5).Data.TotalAcKwh-actual.TotalAcKwh)<1e-8,"legacy household AC equals current AC");
 ((Param_GenericObject)energy.Params.Input[1]).PersistentData.Clear();energy.Params.Input[1].AddSource(acComponent.Params.Output[7]);
 ((Param_String)rules.Params.Input[1]).PersistentData.Clear();((Param_String)rules.Params.Input[1]).PersistentData.Append(new GH_String("ga-research-export"));rules.Params.Input[1].ExpireSolution(false);rules.ExpireSolution(false);
 doc.NewSolution(false);Good(energy);Check(Math.Abs(Output<HouseholdReportData>(energy,0).Value.Summary.AvailablePv-actual.TotalAcKwh)<1e-8,"current AC wired into household preserves energy");
 return "PASSED "+count+" Grasshopper household checks.";
 }
 public static string ShowChooser(){
 using var chooser=new PolicyChooser(PolicyCatalog.Read(),PolicyCatalog.Read()[0]);Exception failure=null;
 var timer=new Eto.Forms.UITimer{Interval=1};timer.Elapsed+=(s,e)=>{timer.Stop();try{typeof(PolicyChooser).GetMethod("Apply",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(chooser,null);if(chooser.Selection==null)throw new Exception("Chooser Apply did not produce a selection");}catch(Exception error){failure=error;chooser.Close(false);}finally{timer.Dispose();}};timer.Start();
 bool selected=chooser.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow);if(failure!=null)throw failure;Check(selected&&chooser.Selection.ExportMode=="zero_export","chooser renders and applies selection");return "Chooser passed. Total checks: "+count;
 }
}
}
