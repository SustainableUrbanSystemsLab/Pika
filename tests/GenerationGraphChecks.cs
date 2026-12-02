using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using Rhino;
using Rhino.Geometry;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Grasshopper.Kernel.Parameters;
using PlugInSolar;
public static class GenerationGraphChecks {
 static int count;
 static void Check(bool ok,string label){if(!ok)throw new Exception("FAILED: "+label);count++;}
 static void Near(double a,double b,string label)=>Check(Math.Abs(a-b)<1e-8*Math.Max(1,Math.Abs(b)),label);
 static void Throws(Action f,string label){try{f();}catch(ArgumentException){count++;return;}throw new Exception("Expected rejection: "+label);}
 static PvGenerationSeries Series(){return new PvGenerationSeries{Kind="DC",PanelIds=new[]{"P03","P09"},IntervalStarts=Enumerable.Range(0,48).Select(i=>new DateTimeOffset(2001,1,31,0,0,0,TimeSpan.FromHours(-5)).AddHours(i).ToString("o")).ToArray(),StepHours=1,PanelPowerW=new[]{Enumerable.Range(0,48).Select(i=>i%24>=7&&i%24<=17?100d:0).ToArray(),Enumerable.Range(0,48).Select(i=>i%24>=7&&i%24<=17?200d:0).ToArray()},SolarElevation=Enumerable.Range(0,48).Select(i=>i%24>=7&&i%24<=17?30d:-20d).ToArray(),Latitude=33.7,Longitude=-84.4,Attribution="Synthetic checks only"};}
 static Param_GenericObject Generic(GH_Document doc,IGH_Goo value){var p=new Param_GenericObject();p.PersistentData.Append(value);doc.AddObject(p,false);return p;}
 static void Good(GH_Component c)=>Check(!c.RuntimeMessages(GH_RuntimeMessageLevel.Error).Any(),c.Name+": "+string.Join(";",c.RuntimeMessages(GH_RuntimeMessageLevel.Error)));
 static PvCandidateLayoutData Layout(int n){var l=new PvLayoutResult();for(int i=0;i<n;i++){var f=new Plane(new Point3d(i*2,0,0),Vector3d.ZAxis);l.Panels.Add(new Box(f,new Interval(0,1),new Interval(0,2),new Interval(-.04,0)).ToBrep());l.Faces.Add(new PlaneSurface(f,new Interval(0,1),new Interval(0,2)).ToBrep());l.Frames.Add(f);l.Positions.Add(f.Origin);l.Normals.Add(f.ZAxis);l.Ids.Add("P"+i);}l.AreaM2=2*n;return new PvCandidateLayoutData(new PvLayoutBundle{Layout=l,Units=UnitSystem.Meters,Tolerance=1e-6});}
 static void CaptureValue(PvLayoutSnapshotComponent s,bool value){var p=(Param_Boolean)s.Params.Input[2];p.PersistentData.Clear();p.PersistentData.Append(new GH_Boolean(value));p.ExpireSolution(false);s.ExpireSolution(false);}
 public static string Run(){count=0;var s=Series();s.Validate();
  var daily=PvGenerationPlot.Build(s,"01/31","Daily",null,true,"");Check(daily.Lines.Count==2,"one daily series per original ID");Check(daily.Lines.All(x=>x.X.Length==11),"daylight metadata excludes only night");Near(daily.Lines[0].X[0],7.5,"midpoint time");Check(daily.YLabel=="DC power [W]","power units");
  s.PanelPowerW[0][10]=0;daily=PvGenerationPlot.Build(s,"01/31","Daily",null,true,"");Near(daily.Lines[0].Y[3],0,"shaded zero retained in daylight");
  var both=PvGenerationPlot.Build(s,"01/31..02/01","Daily",new[]{"P09"},true,"My title");Check(both.Lines.Count==2&&both.Lines.Select(x=>x.Label).Distinct().Count()==2,"days not averaged");Check(both.Title=="My title","title override");
  var monthly=PvGenerationPlot.Build(s,"","Monthly",null,true,"");Near(monthly.Lines[0].Y[0],1,"monthly energy after zero sample");Near(monthly.Lines[0].Y[1],1.1,"February energy");Near(monthly.Lines[1].Y.Sum(),4.4,"per-panel monthly conservation");Check(monthly.YLabel=="DC energy [kWh]","monthly unit");
  var period=PvGenerationPlot.Build(s,"","Period",null,true,"");Check(period.Lines.Count==4,"period curves split at night gaps");Check(period.Lines[0].X.Last()<period.Lines[1].X.First(),"period retains elapsed time");
  Throws(()=>PvGenerationPlot.Build(s,"02/30","Daily",null,true,""),"invalid date");Throws(()=>PvGenerationPlot.Build(s,"02/01..01/31","Daily",null,true,""),"reversed range");Throws(()=>PvGenerationPlot.Build(s,"03/01","Daily",null,true,""),"empty period");Throws(()=>PvGenerationPlot.Build(s,"","Daily",new[]{"unknown"},true,""),"unknown ID");
  var module=PvPanelCatalog.Specifications(PvPanelCatalog.DefaultModel);
  var dc=new PvDcResult{PanelIds=s.PanelIds,IntervalStarts=s.IntervalStarts,StepHours=s.StepHours,PanelPowerW=s.PanelPowerW,SolarElevation=s.SolarElevation,Latitude=s.Latitude,Longitude=s.Longitude,Module=module};
  var config=PvInverterValidation.Configure(s.PanelIds,module,PvInverterCatalog.Get("EZ1-LV"));
  var ac=PvAcEngine.Calculate(dc,config,new PvLossSettings{DcWiringPct=2,AcWiringPct=3});
  var acSeries=PvGenerationSeries.FromAc(ac);var acMonthly=PvGenerationPlot.Build(acSeries,"","Monthly",null,true,"");
  Near(acMonthly.Lines.Sum(l=>l.Y.Sum()),ac.TotalAcKwh,"AC panel monthly series equals delivered array energy");
  Check(acSeries.SolarElevation.SequenceEqual(s.SolarElevation)&&acSeries.Latitude==s.Latitude,"DC to AC retains solar metadata");
  Check(acSeries.Attribution.Contains("Allocated"),"AC allocation caveat carried with data");
  var hourly=PvGenerationSeries.HourlyText(ac.PanelIds,ac.IntervalStarts,ac.PanelPowerW);
  Check(hourly.Branches[0][0].Value.StartsWith("P03 | 2001-01-31T"),"panel ID and ISO timestamp in hourly text");
  var round=new PvGenerationData(s);var chunk=new GH_IO.Serialization.GH_LooseChunk("Series");Check(round.Write(chunk),"series write");var restored=new PvGenerationData();Check(restored.Read(chunk),"series read");Check(restored.Data.PanelIds.SequenceEqual(s.PanelIds),"IDs survive serialization");Near(restored.Data.PanelPowerW[0][10],0,"values survive serialization");
  var cross=new PvGenerationSeries{Kind="AC",PanelIds=new[]{"PX"},IntervalStarts=new[]{"2001-01-31T23:30:00-05:00"},StepHours=2,PanelPowerW=new[]{new[]{100d}}};
  var m=PvGenerationPlot.Build(cross,"","Monthly",null,true,"");Near(m.Lines[0].Y[0],.05,"month boundary 0.5 h");Near(m.Lines[0].Y[1],.15,"month boundary 1.5 h");var part=PvGenerationPlot.Build(cross,"01/31","Monthly",null,false,"");Near(part.Lines[0].Y[0],.05,"range clips partial interval");Throws(()=>PvGenerationPlot.Build(cross,"","Daily",null,true,""),"missing solar metadata explicit");
  var dark=Series();dark.SolarElevation=dark.SolarElevation.Select(x=>-30d).ToArray();Throws(()=>PvGenerationPlot.Build(dark,"","Daily",null,true,""),"polar night");var zero=Series();zero.PanelPowerW=zero.PanelPowerW.Select(row=>row.Select(x=>0d).ToArray()).ToArray();Near(PvGenerationPlot.Build(zero,"","Daily",null,true,"").YMax,1,"zero range has usable scale");
  using(var doc=new GH_Document()){
   var snapshot=new PvLayoutSnapshotComponent();doc.AddObject(snapshot,false);var layout=Generic(doc,Layout(2));var specs=Generic(doc,new PvModuleSpecsData(PvPanelCatalog.Specifications(PvPanelCatalog.DefaultModel)));snapshot.Params.Input[0].AddSource(layout);snapshot.Params.Input[1].AddSource(specs);doc.Enabled=true;GH_Document.EnableSolutions=true;doc.NewSolution(true);Check(snapshot.Message=="No snapshot"&&!snapshot.Params.Output[0].VolatileData.AllData(true).Any(v=>v is PvCandidateLayoutData),"no automatic capture");
   CaptureValue(snapshot,true);doc.NewSolution(false);Good(snapshot);Check(snapshot.Params.Output[1].VolatileDataCount==2&&snapshot.Message.StartsWith("Captured"),"rising edge captures");
   layout.PersistentData.Clear();layout.PersistentData.Append(Layout(1));layout.ExpireSolution(false);doc.NewSolution(false);Check(snapshot.Params.Output[1].VolatileDataCount==2,"held True does not overwrite");
   CaptureValue(snapshot,false);doc.NewSolution(false);CaptureValue(snapshot,true);doc.NewSolution(false);Check(snapshot.Params.Output[1].VolatileDataCount==1,"new rising edge replaces snapshot");
   snapshot.Params.Input[0].RemoveAllSources();snapshot.Params.Input[1].RemoveAllSources();snapshot.ExpireSolution(false);doc.NewSolution(false);Check(snapshot.Params.Output[1].VolatileDataCount==1,"disconnected independent output");
   var saved=new GH_IO.Serialization.GH_LooseChunk("Snapshot");snapshot.Write(saved);var recovered=new PvLayoutSnapshotComponent();Check(recovered.Read(saved),"snapshot deserialize");doc.AddObject(recovered,false);doc.NewSolution(false);Check(recovered.Params.Output[1].VolatileDataCount==1,"held True does not recapture on reopen");
   CaptureValue(snapshot,false);doc.NewSolution(false);CaptureValue(snapshot,true);doc.NewSolution(false);Check(snapshot.Params.Output[1].VolatileDataCount==1&&snapshot.RuntimeMessages(GH_RuntimeMessageLevel.Warning).Any(),"failed recapture preserves snapshot and warns");

  }
  var old=new GH_Component[]{new LegacyButtonSnapshotComponent(),new LegacyMappedElectricalConfigComponent(),new LegacyCompactAcCalculatorComponent(),new LegacyEnergyCalculatorComponent()};Check(old.All(c=>c.Exposure==GH_Exposure.hidden),"compatibility classes hidden");Check(old[0].Params.Input.Count==2&&old[1].Params.Output.Count==5&&old[2].Params.Output.Count==6&&old[3].Params.Output.Count==7,"old port counts preserved");
  Check(new PvElectricalConfigComponent().Params.Output.Count==4,"compact config count");Check(new PvEnergyCalculatorComponent().Params.Output[7].Name=="Chart Data","DC chart output");Check(new PvAcCalculatorComponent().Params.Output[6].Name=="Chart Data","AC chart output");
  return count+" generation/snapshot checks passed";
 }
}
