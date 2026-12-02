using System;
using System.Drawing;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
namespace PlugInSolar {

public sealed class PvInverterSpec {
 public string ProductId {get;set;} = "Custom";
 public string Manufacturer {get;set;} = "User defined";
 public string Type {get;set;} = "Microinverter";
 public string Region {get;set;} = "Unspecified";
 public string Source {get;set;}
 public string ModelNote {get;set;}
 public int MpptCount {get;set;} = 1;
 public double? MaximumShortCircuitCurrent {get;set;}
 public double? MaximumModuleIsc {get;set;}
 public bool PartialInputVerified {get;set;} = false;
 public double? ChannelPowerLimitW {get;set;}
 public double AcVoltage {get;set;}
 public double FrequencyHz {get;set;}
 public double AcPowerW {get;set;}
 public double EfficiencyPct {get;set;}
 public double MaximumVoltage {get;set;}
 public double MpptMinimum {get;set;}
 public double MpptMaximum {get;set;}
 public double MaximumCurrent {get;set;}
 public void Validate(){
  if(Type!="Microinverter"&&Type!="String inverter")throw new ArgumentException("Inverter Type must be Microinverter or String inverter.");
  if(MpptCount<1||MpptCount>32)throw new ArgumentException("MPPT Count must be 1–32.");
  if(MaximumShortCircuitCurrent.HasValue)PvSeries.Check(MaximumShortCircuitCurrent.Value,"Short-circuit limit",double.Epsilon);
  if(MaximumModuleIsc.HasValue)PvSeries.Check(MaximumModuleIsc.Value,"Module Isc limit",double.Epsilon);
  PvSeries.Check(AcVoltage,"AC voltage",0);PvSeries.Check(FrequencyHz,"AC frequency",0);
  if(ChannelPowerLimitW.HasValue)PvSeries.Check(ChannelPowerLimitW.Value,"Channel power limit",double.Epsilon,AcPowerW);
  PvSeries.Check(AcPowerW,"AC rated power",double.Epsilon);
  PvSeries.Check(EfficiencyPct,"Efficiency",double.Epsilon,100);
  PvSeries.Check(MaximumVoltage,"Maximum DC voltage",double.Epsilon);
  PvSeries.Check(MpptMinimum,"MPPT minimum",double.Epsilon);
  PvSeries.Check(MpptMaximum,"MPPT maximum",MpptMinimum,MaximumVoltage);
  PvSeries.Check(MaximumCurrent,"Maximum operating current",double.Epsilon);
 }
}
public sealed class PvLossSettings {
 public double SoilingPct {get;set;}
 public double DcWiringPct {get;set;}
 public double AcWiringPct {get;set;}
 public void Validate(){
  PvSeries.Check(SoilingPct,"Soiling",0,100);
  PvSeries.Check(DcWiringPct,"DC wiring",0,100);
  PvSeries.Check(AcWiringPct,"AC wiring",0,100);
 }
}
public sealed class PvConnection {
 public string InverterId {get;set;}
 public int Mppt {get;set;}
 public string StringId {get;set;}
 public string[] PanelIds {get;set;}
}
public sealed class PvElectricalSettings {
 public PvInverterSpec Inverter {get;set;}
 public int PanelsPerInverter {get;set;} = 1;
 public PvConnection[] Connections {get;set;}
 public PvModuleSpecs Module {get;set;}
 public string ValidationNote {get;set;}
 public void Validate(){
  if(Inverter==null)throw new ArgumentException("Missing inverter.");Inverter.Validate();
  if(Inverter.Type!="Microinverter")throw new ArgumentException("String inverter simulation is not supported in this release.");
  if(Connections==null){if(PanelsPerInverter!=1||Inverter.MpptCount!=1)throw new ArgumentException("Multi-input inverters require explicit channel assignments.");return;}
  if(Connections.Length==0)throw new ArgumentException("No panel assignments.");
  var panels=new System.Collections.Generic.HashSet<string>();var channels=new System.Collections.Generic.HashSet<string>();
  foreach(var c in Connections){
   if(string.IsNullOrWhiteSpace(c.InverterId)||c.Mppt<1||c.Mppt>Inverter.MpptCount||c.PanelIds==null||c.PanelIds.Length!=1)throw new ArgumentException("Supported simulation requires exactly one panel per independent MPPT and a valid inverter ID/channel.");
   if(!channels.Add(c.InverterId+"|"+c.Mppt)||string.IsNullOrWhiteSpace(c.PanelIds[0])||!panels.Add(c.PanelIds[0]))throw new ArgumentException("Duplicate channel or panel assignment.");
  }
 }
}
public sealed class PvInverterData:PvJsonData<PvInverterSpec> {
 public PvInverterData(){} public PvInverterData(PvInverterSpec value):base(value){}
 protected override void Validate(PvInverterSpec value)=>value.Validate();
 public override string TypeName=>"Inverter specifications";
 public override string TypeDescription=>"Inverter specifications";
 public override IGH_Goo Duplicate()=>IsValid?new PvInverterData(Data):new PvInverterData();
 public override string ToString()=>IsValid?$"{Data.ProductId}: {Data.AcPowerW} W AC, {Data.MpptCount} MPPT, {Data.MpptMinimum}–{Data.MpptMaximum} V, {Data.MaximumCurrent} A/MPPT":"Invalid Inverter specifications";
}
public sealed class PvLossData:PvJsonData<PvLossSettings> {
 public PvLossData(){} public PvLossData(PvLossSettings value):base(value){}
 protected override void Validate(PvLossSettings value)=>value.Validate();
 public override string TypeName=>"Staged loss assumptions";
 public override string TypeDescription=>"Staged loss assumptions";
 public override IGH_Goo Duplicate()=>IsValid?new PvLossData(Data):new PvLossData();
 public override string ToString()=>IsValid?Value:"Invalid Staged loss assumptions";
}
public sealed class PvElectricalData:PvJsonData<PvElectricalSettings> {
 public PvElectricalData(){} public PvElectricalData(PvElectricalSettings value):base(value){}
 protected override void Validate(PvElectricalSettings value)=>value.Validate();
 public override string TypeName=>"PV inverter and MPPT channel configuration";
 public override string TypeDescription=>"PV inverter and MPPT channel configuration";
 public override IGH_Goo Duplicate()=>IsValid?new PvElectricalData(Data):new PvElectricalData();
 public override string ToString()=>IsValid?Value:"Invalid PV inverter and MPPT channel configuration";
}
}