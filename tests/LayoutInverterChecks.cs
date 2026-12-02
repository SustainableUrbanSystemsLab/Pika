using System;
using System.Linq;
using System.Collections.Generic;
using Rhino;
using Rhino.Geometry;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Grasshopper.Kernel.Parameters;
using PlugInSolar;
public static class LayoutInverterChecks {
 static int count;
 static void Check(bool x,string label){if(!x)throw new Exception("FAILED: "+label);count++;}
 static void Near(double x,double y,string label){Check(Math.Abs(x-y)<1e-7*Math.Max(1,Math.Abs(y)),label);}
 static void Throws(Action action,string contains){try{action();}catch(Exception e){Check(e.Message.Contains(contains),"rejection: "+contains+"; actual: "+e.Message);return;}throw new Exception("Expected rejection: "+contains);}
 static PvModuleSpecs Module()=>new PvModuleSpecs{Model="Test 410 W",Manufacturer="Fixture",PowerW=410,EfficiencyPct=21,GammaPmaxPctPerC=-.36,Vmp=31.38,Voc=37.41,Imp=13.07,Isc=13.9};
 static PvCandidateLayoutData Layout(int n=3){var l=new PvLayoutResult();for(int i=0;i<n;i++){var plane=new Plane(new Point3d(i*3,0,0),Vector3d.ZAxis);var panel=new Box(plane,new Interval(0,1),new Interval(0,2),new Interval(-.04,0)).ToBrep();var face=new PlaneSurface(plane,new Interval(0,1),new Interval(0,2)).ToBrep();l.Panels.Add(panel);l.Faces.Add(face);l.Frames.Add(plane);l.Normals.Add(plane.ZAxis);l.Positions.Add(plane.Origin);l.Ids.Add("P"+(i+1).ToString("00"));}l.AreaM2=n*2;var b=new PvLayoutBundle{Layout=l,Units=UnitSystem.Meters,Tolerance=1e-6};b.Context.Add(new Box(Plane.WorldXY,new Interval(-10,-9),new Interval(-10,-9),new Interval(0,1)).ToBrep());return new PvCandidateLayoutData(b);}
 static PvDcResult Dc(PvCandidateLayoutData l)=>new PvDcResult{PanelIds=l.Value.Layout.Ids.ToArray(),Module=Module(),SoilingPct=0,IntervalStarts=new[]{"2026-01-31T23:00:00-05:00","2026-02-01T00:00:00-05:00"},StepHours=1,PanelPowerW=l.Value.Layout.Ids.Select((id,i)=>new[]{(i+1)*100d,0d}).ToArray(),LayoutSignature=PvLayoutSelection.Signature(l.Value)};
 static Param_GenericObject Generic(GH_Document doc,IGH_Goo value){var p=new Param_GenericObject();p.PersistentData.Append(value);doc.AddObject(p,false);return p;}
 static void Good(GH_Component c){Check(!c.RuntimeMessages(GH_RuntimeMessageLevel.Error).Any(),c.Name+" solves: "+string.Join(";",c.RuntimeMessages(GH_RuntimeMessageLevel.Error)));}
 public static string CreateExample(string folder){
  System.IO.Directory.CreateDirectory(folder);
  using(var doc=new GH_Document()){
   var layout=Layout();var dc=Dc(layout);
   var lp=Generic(doc,layout);lp.NickName="Demo layout: 3 panels";lp.Attributes.Pivot=new System.Drawing.PointF(60,100);
   var dp=Generic(doc,new PvDcData(dc));dp.NickName="Demo DC: 2 hours only";dp.Attributes.Pivot=new System.Drawing.PointF(60,170);
   var mp=Generic(doc,new PvModuleSpecsData(Module()));mp.NickName="410 W reference specs";mp.Attributes.Pivot=new System.Drawing.PointF(60,240);
   var select=new SelectPvLayoutComponent();var snapshot=new PvLayoutSnapshotComponent();var inverter=new SelectInverterComponent();var config=new PvElectricalConfigComponent();var ac=new PvAcCalculatorComponent();var compare=new CompareInverterOptionsComponent();
   var components=new GH_Component[]{select,snapshot,inverter,config,ac,compare};var positions=new[]{new System.Drawing.PointF(410,160),new System.Drawing.PointF(800,150),new System.Drawing.PointF(410,540),new System.Drawing.PointF(800,540),new System.Drawing.PointF(1220,450),new System.Drawing.PointF(800,850)};
   for(int i=0;i<components.Length;i++){doc.AddObject(components[i],false);components[i].Attributes.Pivot=positions[i];foreach(var p in components[i].Params.Input.Concat(components[i].Params.Output))p.NickName=p.Name;}
   select.Params.Input[0].AddSource(lp);select.Params.Input[1].AddSource(dp);((Param_Number)select.Params.Input[2]).PersistentData.Append(new GH_Number(.2));snapshot.Params.Input[0].AddSource(select.Params.Output[0]);snapshot.Params.Input[1].AddSource(mp);inverter.Params.Input[9].AddSource(mp);config.Params.Input[0].AddSource(select.Params.Output[0]);config.Params.Input[1].AddSource(mp);config.Params.Input[2].AddSource(inverter.Params.Output[0]);ac.Params.Input[0].AddSource(select.Params.Output[7]);ac.Params.Input[1].AddSource(config.Params.Output[0]);compare.Params.Input[0].AddSource(select.Params.Output[7]);
   doc.Enabled=true;GH_Document.EnableSolutions=true;doc.NewSolution(true);snapshot.Capture();doc.NewSolution(true);snapshot.Params.Input[0].RemoveAllSources();snapshot.Params.Input[1].RemoveAllSources();snapshot.ExpireSolution(false);compare.CompareNow();doc.NewSolution(true);compare.SelectOption("EZ1-LV");doc.NewSolution(true);
   var note=new Grasshopper.Kernel.Special.GH_Panel();note.NickName="READ ME";note.UserText="DEMONSTRATION ONLY: synthetic 2-hour DC data, not annual yield. Threshold 0.2 kWh keeps equality and original P02/P03 IDs. Snapshot is captured and disconnected. AC report flags filtered shading. Replace fixtures with your real layout/DC results. Compare results must be rerun after reopening. Right-click Select Inverter for advanced custom inputs.";doc.AddObject(note,false);note.Attributes.Pivot=new System.Drawing.PointF(50,730);note.Attributes.Bounds=new System.Drawing.RectangleF(50,730,330,230);
   var archive=new GH_IO.Serialization.GH_Archive();if(!archive.AppendObject(doc,"Definition")||!archive.WriteToFile(System.IO.Path.Combine(folder,"Pika_Layout_Inverter_Demo.gh"),true,false))throw new Exception("Example GH save failed.");
  }
  return "Example GH saved.";
 }
 public static string Run(){count=0;
  var l=Layout();var dc=Dc(l);var chosen=PvLayoutSelection.Select(l,dc,.2,new string[0],out var filtered,out var report);
  Check(chosen.Value.Layout.Ids.SequenceEqual(new[]{"P02","P03"}),"strict threshold equality retained and original IDs unchanged");Near(chosen.Value.Layout.AreaM2,4,"selected front area");Check(filtered.PanelIds.SequenceEqual(new[]{"P02","P03"}),"structured filtered IDs");Near(filtered.PanelPowerW[0][0],200,"filtered hourly alignment");Check(!string.IsNullOrEmpty(filtered.SelectionNote),"selection provenance");Check(chosen.Value.Context.Count==1,"inherited context retained");
  var reversed=Dc(l);reversed.PanelIds=reversed.PanelIds.Reverse().ToArray();reversed.PanelPowerW=reversed.PanelPowerW.Reverse().ToArray();var ordered=PvLayoutSelection.Select(l,reversed,.2,new string[0],out var remapped,out var ignored);Near(remapped.PanelPowerW[0][0],200,"ID mapping not row-position matching");
  var manual=PvLayoutSelection.Select(l,dc,null,new[]{"P02"},out var md,out ignored);Check(md.PanelIds.SequenceEqual(new[]{"P01","P03"}),"manual exclusion");
  Throws(()=>PvLayoutSelection.Select(l,dc,1,new string[0],out var x,out var y),"All panels");Throws(()=>PvLayoutSelection.Select(l,dc,null,new[]{"BAD"},out var x,out var y),"Unknown");
  var moved=(PvCandidateLayoutData)l.Duplicate();moved.Value.Layout.Panels[0].Transform(Transform.Translation(1,0,0));Throws(()=>PvLayoutSelection.Select(moved,dc,null,null,out var x,out var y),"moved geometry");
  var inv=PvInverterCatalog.Get("EZ1-LV");PvInverterValidation.Check(Module(),inv);count++;
  Throws(()=>PvInverterValidation.Configure(dc.PanelIds,Module(),inv,new[]{"INV01 | 1 | S1 | P01,P02","INV01 | 2 | S1 | P03"}),"74.82 V");
  Throws(()=>PvInverterValidation.Configure(dc.PanelIds,Module(),inv,new[]{"INV01 | 1 | S1 | P01","INV01 | 1 | S2 | P02","INV01 | 2 | S1 | P03"}),"27.8 A");
  var config=PvInverterValidation.Configure(dc.PanelIds,Module(),inv);Check(config.Connections.Select(x=>x.InverterId).Distinct().Count()==2,"three panels require two dual-input units");Check(config.ValidationNote.Contains("Partial-input"),"partial operation caveat");
  Throws(()=>PvInverterValidation.Configure(dc.PanelIds,Module(),inv,new[]{"INV01 | 1 | S1 | P01","INV01 | 2 | S1 | P01","INV02 | 1 | S1 | P03"}),"exactly once");
  var ac=PvAcEngine.Calculate(dc,config,new PvLossSettings{DcWiringPct=2,AcWiringPct=3});ac.Validate();Check(ac.Months.SequenceEqual(new[]{"2026-01","2026-02"}),"month crossing");Near(ac.PanelPowerW.Sum(x=>x.Sum())/1000,ac.TotalAcKwh,"panel allocations conserve total");
  Throws(()=>PvAcEngine.Calculate(filtered,config,new PvLossSettings()),"assignments do not match");
  var incompatible=PvInverterValidation.Configure(dc.PanelIds,Module(),inv);incompatible.Module=Module();incompatible.Module.GammaPmaxPctPerC=-.3;Throws(()=>PvAcEngine.Calculate(dc,incompatible,new PvLossSettings()),"specifications differ");
  var two=Layout(2);var high=Dc(two);high.PanelPowerW=new[]{new[]{1000d,0d},new[]{1000d,0d}};var paired=PvInverterValidation.Configure(high.PanelIds,Module(),inv);var clipped=PvAcEngine.Calculate(high,paired,new PvLossSettings());Near(clipped.ArrayPowerW[0],900,"900 W is total inverter cap, not per panel");Check(clipped.ClippingLossKwh>0,"clipping measured");
  var separate=PvInverterValidation.Configure(high.PanelIds,Module(),inv,new[]{"INV01 | 1 | S1 | P01","INV02 | 1 | S1 | P02"});var independent=PvAcEngine.Calculate(high,separate,new PvLossSettings());Near(independent.ArrayPowerW[0],1800,"two physical inverters have two caps");
  var uneven=Dc(two);uneven.PanelPowerW=new[]{new[]{600d,0d},new[]{0d,0d}};var shared=PvAcEngine.Calculate(uneven,paired,new PvLossSettings());Check(shared.ArrayPowerW[0]>450,"no invented 450 W channel limit");
  var originalSignature=PvLayoutSelection.Signature(l.Value);var clone=(PvCandidateLayoutData)l.Duplicate();clone.Value.Layout.Panels[0].Transform(Transform.Translation(9,0,0));Check(originalSignature==PvLayoutSelection.Signature(l.Value),"layout deep copy");
  foreach(var id in PvInverterCatalog.Ids){var spec=PvInverterCatalog.Get(id);spec.Validate();Check(!string.IsNullOrWhiteSpace(spec.Source)&&!string.IsNullOrWhiteSpace(spec.ModelNote),"catalog provenance "+id);}
  using(var doc=new GH_Document()){
   var select=new SelectPvLayoutComponent();var snapshot=new PvLayoutSnapshotComponent();var configComponent=new PvElectricalConfigComponent();var acComponent=new PvAcCalculatorComponent();var compare=new CompareInverterOptionsComponent();var selector=new SelectInverterComponent();
   foreach(var c in new GH_Component[]{select,snapshot,configComponent,acComponent,compare,selector})doc.AddObject(c,false);
   var lp=Generic(doc,l);var dp=Generic(doc,new PvDcData(dc));var mp=Generic(doc,new PvModuleSpecsData(Module()));
   select.Params.Input[0].AddSource(lp);select.Params.Input[1].AddSource(dp);((Param_Number)select.Params.Input[2]).PersistentData.Append(new GH_Number(.2));
   snapshot.Params.Input[0].AddSource(select.Params.Output[0]);snapshot.Params.Input[1].AddSource(mp);
   configComponent.Params.Input[0].AddSource(select.Params.Output[0]);configComponent.Params.Input[1].AddSource(mp);configComponent.Params.Input[2].AddSource(selector.Params.Output[0]);
   acComponent.Params.Input[0].AddSource(select.Params.Output[7]);acComponent.Params.Input[1].AddSource(configComponent.Params.Output[0]);compare.Params.Input[0].AddSource(select.Params.Output[7]);
   doc.Enabled=true;GH_Document.EnableSolutions=true;doc.NewSolution(true);
   foreach(var c in new GH_Component[]{select,configComponent,selector,acComponent,compare})Good(c);
   Check(select.Params.Output.All(p=>p.Name!="Panel IDs"),"no redundant Panel IDs output");Check(select.Params.Output.Count==10,"selection output contract");
   Check(acComponent.Params.Output[5].VolatileData.AllData(true).First().ToString().Contains("NOT been recalculated"),"selection status reaches AC report");
   Check(select.Params.Output[2].Name=="Analysis Faces" && select.Params.Output[2].VolatileDataCount==2,"selected faces at candidate-compatible index");
   Check(acComponent.Params.Output.Count==8,"AC outputs with panel power and common chart data");
   Check(acComponent.Params.Output[1].VolatileData.AllData(true).First().ToString().StartsWith("2026-01: ") && acComponent.Params.Output[1].VolatileData.AllData(true).First().ToString().EndsWith(" kWh"),"monthly label and energy together");
   snapshot.Capture();doc.NewSolution(true);Good(snapshot);Check(snapshot.Params.Output[0].VolatileDataCount==1,"snapshot capture output");
   var chunk=new GH_IO.Serialization.GH_LooseChunk("Snapshot");Check(snapshot.Write(chunk),"snapshot write");var restored=new PvLayoutSnapshotComponent();Check(restored.Read(chunk),"snapshot read");doc.AddObject(restored,false);restored.Params.Input[0].RemoveAllSources();restored.Params.Input[1].RemoveAllSources();restored.ExpireSolution(false);doc.NewSolution(true);Good(restored);Check(restored.Params.Output[1].VolatileDataCount==2,"snapshot persists without sources");
   compare.CompareNow();doc.NewSolution(true);Good(compare);Check(compare.Params.Output[2].VolatileDataCount==1,"120 V filter yields EZ1 candidate");Check(!compare.Params.Output[1].VolatileData.AllData(true).Any(x=>x is PvElectricalData || x is GH_ObjectWrapper w && w.Value is PvElectricalData),"user must select candidate");
   compare.SelectOption("EZ1-LV");doc.NewSolution(true);Check(compare.Params.Output[1].VolatileData.AllData(true).Any(x=>x is PvElectricalData),"selected option outputs configuration");
   ((Param_Number)select.Params.Input[2]).PersistentData.Clear();((Param_Number)select.Params.Input[2]).PersistentData.Append(new GH_Number(.3));select.ExpireSolution(false);doc.NewSolution(true);Check(!compare.Params.Output[1].VolatileData.AllData(true).Any(x=>x is PvElectricalData),"changed inputs invalidate comparison");
   selector.ShowAdvanced(true);doc.NewSolution(true);Check(selector.Params.Input.Count==13,"advanced inputs revealed");var cchunk=new GH_IO.Serialization.GH_LooseChunk("Selector");Check(selector.Write(cchunk),"advanced selector write");var restoredSelector=new SelectInverterComponent();Check(restoredSelector.Read(cchunk),"advanced selector read");Check(restoredSelector.Params.Input.Count==13,"advanced input persistence");
  }
  foreach(var c in new GH_Component[]{new SelectPvLayoutComponent(),new PvLayoutSnapshotComponent(),new SelectInverterComponent(),new PvElectricalConfigComponent(),new CompareInverterOptionsComponent(),new PvAcCalculatorComponent(),new PvEnergyCalculatorComponent()}){Check(!string.IsNullOrWhiteSpace(c.Description),"component description "+c.Name);foreach(var p in c.Params.Input.Concat(c.Params.Output))Check(!string.IsNullOrWhiteSpace(p.Description),"port description "+c.Name+"/"+p.Name);}
  return count+" layout/inverter checks passed";
 }
}
