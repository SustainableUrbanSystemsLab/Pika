using System;
using System.Linq;
namespace PlugInSolar {
public static class PvInverterCatalog {
 public const string DefaultId="EZ1-LV";
 public static readonly string[] Ids={"EZ1-LV","IQ8M-72-M-US","IQ8A-72-M-US"};
 public static PvInverterSpec Get(string id){
  id=Ids.FirstOrDefault(x=>string.Equals(x,id?.Trim(),StringComparison.OrdinalIgnoreCase))??throw new ArgumentException("Unknown inverter Product ID. Available IDs: "+string.Join(", ",Ids));
  if(id=="EZ1-LV")return new PvInverterSpec{ProductId=id,Manufacturer="APsystems",Region="USA/Canada 120 V 60 Hz",AcVoltage=120,FrequencyHz=60,AcPowerW=900,EfficiencyPct=96,MaximumVoltage=60,MpptMinimum=27,MpptMaximum=45,MaximumCurrent=18,MaximumShortCircuitCurrent=25,MpptCount=2,Source="https://usa.apsystems.com/wp-content/uploads/2025/09/APsystems_brochure_EZ1_USA-3.pdf | EZ1-LV USA/Canada",ModelNote="Generic PVWatts curve scaled using published 96% PEAK efficiency as a proxy; not a measured product curve. 900 VA treated as 900 W at unity power factor. Only total AC clipping is modeled; per-channel power sharing is unverified, not assumed to be 450 W each. Partial-input operation requires manufacturer confirmation."};
  bool m=id=="IQ8M-72-M-US";
  return new PvInverterSpec{ProductId=id,Manufacturer="Enphase",Region="USA/Canada 240 V split-phase 60 Hz",AcVoltage=240,FrequencyHz=60,AcPowerW=m?325:349,EfficiencyPct=m?97.5:97,MaximumVoltage=60,MpptMinimum=m?30:32,MpptMaximum=45,MaximumCurrent=12,MaximumShortCircuitCurrent=25,MaximumModuleIsc=20,MpptCount=1,PartialInputVerified=true,Source="https://enphase.com/en-ca/download/iq8m-and-iq8a-microinverters-data-sheet | IQ8M/IQ8A integrated MC4",ModelNote="Generic PVWatts curve scaled with CEC weighted efficiency as a proxy, not a measured product curve. STC operating-current exceedance is conservatively excluded because dynamic current limiting is not modeled. 240 V split-phase; not a 120 V substitute."};
 }
 public static string Label(PvInverterSpec i)=>$"{i.Manufacturer} {i.ProductId} | {i.AcPowerW} W AC | {i.MpptCount} MPPT | DC {i.MpptMinimum}–{i.MpptMaximum} V (max {i.MaximumVoltage} V) | AC {i.AcVoltage} V";
 public static string Details(PvInverterSpec i)=>Label(i)+$" | {i.MaximumCurrent} A/MPPT | Isc limit {i.MaximumShortCircuitCurrent?.ToString()??"unknown"} A | model efficiency {i.EfficiencyPct}% | {i.Region}. "+i.ModelNote;
}
}
