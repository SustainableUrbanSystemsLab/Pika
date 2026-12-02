using System;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Text.Json;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using GH_IO.Serialization;
namespace PlugInSolar {
public static class ResultsViewerChecks {
 static int count;static void Check(bool x,string name){if(!x)throw new Exception(name);count++;}
 public static string Run(){count=0;
 var start=new DateTimeOffset(2018,1,1,0,0,0,TimeSpan.FromHours(-5));var module=PvPanelCatalog.Specifications(PvPanelCatalog.DefaultModel);
 var dc=new PvDcResult{PanelIds=Enumerable.Range(0,240).Select(i=>"P"+i.ToString("000")).ToArray(),IntervalStarts=Enumerable.Range(0,48).Select(i=>start.AddHours(i).ToString("O")).ToArray(),StepHours=1,PanelPowerW=Enumerable.Range(0,240).Select(p=>Enumerable.Range(0,48).Select(i=>(i%24>=8&&i%24<18)?(double)(p+100):0).ToArray()).ToArray(),Module=module,WeatherSource="synthetic fixture"};
 var result=PikaResults.Dc(dc);result.Validate();Check(result.PanelIds.Length==240,"large layout retained");Check(Math.Abs(result.Metrics[0].Values.Sum().Value-dc.PanelPowerW.Sum(p=>p.Sum())/1000)<1e-9,"DC energy conservation");
 var wrapped=new PikaResultsData(result);var chunk=new GH_LooseChunk("Results");Check(wrapped.Write(chunk),"write results");var restored=new PikaResultsData();Check(restored.Read(chunk),"read results");Check(restored.Value.PanelIds.Length==240,"roundtrip panels");var duplicate=(PikaResultsData)wrapped.Duplicate();duplicate.Value.PanelPowerW[0][0]=99;Check(result.PanelPowerW[0][0]==0,"immutable snapshot copy");
 var policy=new HouseholdPolicy{ConfigId="fixture",Version="1",State="GA",Name="Fixture",Scope="test",ExportMode="unrestricted",Basis="user_assumption",ImportRate=.15,ExportRate=.05,FixedBefore=0,FixedAfter=0,UploadedDate="2026-11-30"};
 var report=new HouseholdReport{ModelKey="fixture",Rules=policy,Hours=Enumerable.Range(0,48).Select(i=>new HouseholdHour{Start=start.AddHours(i),Demand=i%2==0?1:9,AvailablePv=2,DirectUse=i%2==0?1:2,Import=i%2==0?0:7,Export=i%2==0?1:0,Surplus=i%2==0?1:0}).ToArray()};var balance=PikaResults.Balance(report);balance.Validate();Check(balance.Metrics.Single(m=>m.Key=="ss").Aggregation=="ratio","ratio aggregation metadata");Check(report.Summary.Ratios.SelfSufficiency==30,"weighted ratio fixture");
 var zero=new HouseholdSummary{Demand=4,AvailablePv=10,DeliveredPv=4,DirectUse=4,Curtailed=6};Check(zero.Ratios.AvailableSelfConsumption==40,"available PV basis includes curtailed energy");Check(zero.Ratios.SelfConsumption==100,"legacy delivered ratio preserved");Check(new HouseholdSummary().Ratios.AvailableSelfConsumption==null,"zero available PV undefined");Check(typeof(PikaResults).Assembly.GetType("PlugInSolar.PvGenerationGraphComponent")==null,"generation graph removed");
 var bill=PikaResults.Bill(HouseholdEngine.Bill(report,policy));bill.Validate();Check(bill.Kind=="bill"&&bill.Times.Length==1,"monthly bill packet");
 var partial=new HouseholdBillReport{ModelKey="partial",Tariff=policy,Months=new[]{new HouseholdBillMonth{Month="2018-01",BaselineEnergyCharge=10,ImportCharge=5,FixedBefore=null,FixedAfter=null}}};Check(PikaResults.Bill(partial).Metrics[0].Values[0]==null,"unknown fixed costs remain null");
 var profile=new ResStockProfile{Model=new ResStockModel{Id=1},IntervalMinutes=15,IntervalEnds=new[]{new DateTime(2018,1,1,0,15,0)},DemandKwh=new[]{.25}};var pr=PikaResults.Profile(profile);Check(pr.Times[0]=="2018-01-01T00:00:00-05:00"&&pr.StepHours==.25,"interval end converted exactly");
 Check(new HouseholdHourlyBalanceComponent().Exposure==GH_Exposure.hidden,"hourly compatibility hidden");Check(new HouseholdEnergyBalanceComponent().Params.Output[0].Name=="Report"&&new HouseholdEnergyBalanceComponent().Params.Output[4].Name=="Viewer Data","balance outputs preserved");Check(new PvAcCalculatorComponent().Params.Output[7].Name=="AC Power Data"&&new PvAcCalculatorComponent().Params.Output[8].Name=="Viewer Data","AC outputs preserved");Check(new PvEnergyCalculatorComponent().Params.Output[6].Name=="DC Results"&&new PvEnergyCalculatorComponent().Params.Output[8].Name=="Viewer Data","DC outputs preserved");
 Check(new ResStockLoadComponent().Params.Output[0].Name==new HouseholdEnergyBalanceComponent().Params.Input[0].Name,"matching demand ports");Check(new PvAcCalculatorComponent().Params.Output[7].Name==new HouseholdEnergyBalanceComponent().Params.Input[1].Name,"matching AC ports");
 var types=typeof(PikaResults).Assembly.GetTypes().Where(t=>!t.IsAbstract&&typeof(GH_Component).IsAssignableFrom(t));var visible=types.Select(t=>(GH_Component)Activator.CreateInstance(t)).Where(c=>c.Exposure!=GH_Exposure.hidden).ToArray();Check(visible.Length==20,"20 visible components including Viewer, excluding Hourly");
 foreach(var c in visible){Check(c.Name.StartsWith("Pika "),"name "+c.Name);Check(new[]{"01 Inputs","02 Geometry","03 PV Generation","04 Household Energy","05 Visualization"}.Contains(c.SubCategory),"category "+c.Name);var prop=c.GetType().GetProperty("Icon",BindingFlags.Instance|BindingFlags.NonPublic);using var icon=(System.Drawing.Bitmap)prop.GetValue(c);Check(icon!=null&&icon.Width==24,"icon "+c.Name);}
 File.WriteAllText("/Users/igayeon/Documents/ChatGPT/Building GH template/pika-release-20261130/viewer-fixture.json",JsonSerializer.Serialize(new[]{result,balance,bill,pr}));
 return "PASSED "+count+" Results checks";
 }
}
}
