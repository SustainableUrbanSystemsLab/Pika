using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
namespace PlugInSolar {
public static class PvInverterValidation {
 public const string Scope="STC screening only. Cold Voc, hot Vmp, startup, hourly current limiting, AC branch wiring, grid approval and installation suitability are not verified. Series/parallel mismatch and battery systems are not modeled.";
 public static void Check(PvModuleSpecs module,PvInverterSpec inverter){
  module.Validate();inverter.Validate();
  if(module.Voc>inverter.MaximumVoltage)throw new ArgumentException($"Module Voc {module.Voc} V exceeds maximum DC voltage {inverter.MaximumVoltage} V.");
  if(module.Vmp<inverter.MpptMinimum||module.Vmp>inverter.MpptMaximum)throw new ArgumentException($"Module Vmp {module.Vmp} V is outside MPPT {inverter.MpptMinimum}–{inverter.MpptMaximum} V.");
  if(module.Imp>inverter.MaximumCurrent)throw new ArgumentException($"Module Imp {module.Imp} A exceeds modeled operating limit {inverter.MaximumCurrent} A/MPPT. Excluded from this model; current-limiting behavior is not simulated.");
  if(inverter.MaximumShortCircuitCurrent.HasValue&&module.Isc>inverter.MaximumShortCircuitCurrent.Value)throw new ArgumentException($"Module Isc {module.Isc} A exceeds input short-circuit limit {inverter.MaximumShortCircuitCurrent} A.");
  if(inverter.MaximumModuleIsc.HasValue&&module.Isc>inverter.MaximumModuleIsc.Value)throw new ArgumentException($"Module Isc {module.Isc} A exceeds manufacturer module Isc limit {inverter.MaximumModuleIsc} A.");
 }
 public static string Notes(PvInverterSpec i)=>Scope+(!i.MaximumShortCircuitCurrent.HasValue?" Short-circuit rating is missing; check incomplete.":"")+" "+i.ModelNote;
 public static bool SameModule(PvModuleSpecs a,PvModuleSpecs b)=>new[]{a.RemainingCapacityPct-b.RemainingCapacityPct,a.PowerW-b.PowerW,a.Vmp-b.Vmp,a.Voc-b.Voc,a.Imp-b.Imp,a.Isc-b.Isc,a.EfficiencyPct-b.EfficiencyPct,a.GammaPmaxPctPerC-b.GammaPmaxPctPerC}.All(x=>Math.Abs(x)<1e-8);
 public static PvElectricalSettings Configure(string[] panelIds,PvModuleSpecs module,PvInverterSpec inv,IEnumerable<string> rows=null){
  module.Validate();inv.Validate();
  if(panelIds==null||panelIds.Length==0||panelIds.Any(string.IsNullOrWhiteSpace)||panelIds.Distinct().Count()!=panelIds.Length)throw new ArgumentException("Configuration requires nonempty unique panel IDs.");
  var lines=(rows??Array.Empty<string>()).Where(x=>!string.IsNullOrWhiteSpace(x)).ToArray();var map=new List<PvConnection>();
  if(lines.Length==0){for(int i=0;i<panelIds.Length;i++)map.Add(new PvConnection{InverterId="INV"+(i/inv.MpptCount+1).ToString("00"),Mppt=i%inv.MpptCount+1,StringId="S1",PanelIds=new[]{panelIds[i]}});}
  else foreach(string line in lines){var fields=line.Split('|').Select(x=>x.Trim()).ToArray();int channel;
   if(fields.Length!=4||!int.TryParse(fields[1],out channel)||string.IsNullOrWhiteSpace(fields[0])||string.IsNullOrWhiteSpace(fields[2]))throw new ArgumentException("Connection Map format: INV01 | 1 | S1 | PanelID. Separate series panel IDs with commas; repeated MPPT rows represent parallel strings (validation only; multi-panel channels are not simulated).");
   map.Add(new PvConnection{InverterId=fields[0],Mppt=channel,StringId=fields[2],PanelIds=fields[3].Split(',').Select(x=>x.Trim()).ToArray()});
  }
  var assigned=map.SelectMany(x=>x.PanelIds).ToArray();if(assigned.Length!=panelIds.Length||assigned.Distinct().Count()!=assigned.Length||!new HashSet<string>(assigned).SetEquals(panelIds))throw new ArgumentException("Every layout panel must be assigned exactly once. Unknown, missing or duplicate panel IDs detected.");
  var issues=new List<string>();
  foreach(var group in map.GroupBy(x=>x.InverterId+"|"+x.Mppt)){
   if(group.First().Mppt<1||group.First().Mppt>inv.MpptCount)issues.Add(group.Key+": MPPT channel outside available range.");
   foreach(var row in group){if(row.PanelIds.Length*module.Voc>inv.MaximumVoltage)issues.Add($"{group.Key}: series Voc {row.PanelIds.Length*module.Voc:0.##} V exceeds {inv.MaximumVoltage} V.");double vmp=row.PanelIds.Length*module.Vmp;if(vmp<inv.MpptMinimum||vmp>inv.MpptMaximum)issues.Add($"{group.Key}: Vmp {vmp:0.##} V outside MPPT range.");}
   double imp=group.Count()*module.Imp,isc=group.Count()*module.Isc;
   if(imp>inv.MaximumCurrent)issues.Add($"{group.Key}: parallel Imp {imp:0.##} A exceeds {inv.MaximumCurrent} A.");
   if(inv.MaximumShortCircuitCurrent.HasValue&&isc>inv.MaximumShortCircuitCurrent.Value)issues.Add($"{group.Key}: parallel Isc {isc:0.##} A exceeds {inv.MaximumShortCircuitCurrent} A.");
   if(group.Count()!=1||group.First().PanelIds.Length!=1)issues.Add(group.Key+": multiple panels on one MPPT are not supported for simulation.");
  }
  if(issues.Count>0)throw new ArgumentException(string.Join("\n",issues));
  Check(module,inv);
  bool partial=map.GroupBy(x=>x.InverterId).Any(g=>g.Count()<inv.MpptCount);
  var config=new PvElectricalSettings{Inverter=inv,Module=module,Connections=map.ToArray(),PanelsPerInverter=1,ValidationNote=FormattableString.Invariant($"Remaining capacity {module.RemainingCapacityPct}%; voltage/current checks use original ratings, not measured reused-panel characteristics. ")+Notes(inv)+(partial&&!inv.PartialInputVerified?" Partial-input occupancy: simulation assumption only; manufacturer operation is NOT verified.":"")};config.Validate();return config;
 }
 public static PvConnection[] Resolve(PvElectricalSettings config,PvDcResult dc){
  config.Validate();Check(dc.Module,config.Inverter);
  if(config.Module!=null&&!SameModule(config.Module,dc.Module))throw new ArgumentException("Electrical Config module specifications differ from DC Results. Reconfigure with the simulated module.");
  if(config.Connections==null)return Configure(dc.PanelIds,dc.Module,config.Inverter).Connections;
  var ids=config.Connections.SelectMany(c=>c.PanelIds).ToArray();if(ids.Length!=dc.PanelIds.Length||!new HashSet<string>(ids).SetEquals(dc.PanelIds))throw new ArgumentException("Electrical Config panel assignments do not match DC Results. Reconfigure after selecting panels.");return config.Connections;
 }
}
}
