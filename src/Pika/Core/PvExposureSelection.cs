using System;using System.Linq;using System.Text.Json;using System.Globalization;
namespace PlugInSolar {
public static class PvExposureSelection {
 public static PvExposureResult Filter(PvExposureResult exposure,PvCandidateLayoutData original,PvDcResult dc,string[] selected){
  exposure.Validate();dc.Validate();
  if(string.IsNullOrEmpty(exposure.LayoutSignature)||exposure.LayoutSignature!=PvLayoutSelection.Signature(original.Value))throw new ArgumentException("Exposure geometry identity is missing or different. Recalculate with the updated PV Energy Calculator for this original layout.");
  if(exposure.Ids.Length!=dc.PanelIds.Length||!exposure.Ids.OrderBy(x=>x).SequenceEqual(dc.PanelIds.OrderBy(x=>x)))throw new ArgumentException("Exposure panel IDs do not match DC Results.");
  if(exposure.Timestamps.Length!=dc.IntervalStarts.Length||Math.Abs(exposure.StepHours-dc.StepHours)>1e-9||exposure.Timestamps.Where((t,i)=>DateTimeOffset.Parse(t,CultureInfo.InvariantCulture)!=DateTimeOffset.Parse(dc.IntervalStarts[i],CultureInfo.InvariantCulture).AddHours(dc.StepHours/2)).Any())throw new ArgumentException("Exposure period does not match DC Results.");
  if(selected==null||selected.Length==0||selected.Distinct().Count()!=selected.Length||selected.Except(exposure.Ids).Any())throw new ArgumentException("Invalid selected panel IDs.");
  var result=JsonSerializer.Deserialize<PvExposureResult>(JsonSerializer.Serialize(exposure));var indices=selected.Select(id=>Array.IndexOf(exposure.Ids,id)).ToArray();
  // Every property below is panel-indexed; weather/timestamps remain time-indexed.
  foreach(string name in new[]{"Ids","AreaM2","TiltDeg","AzimuthDeg","Poa","ReferencePoa","BeamVisibility","SkyVisibility","GroundVisibility","Irradiation","ShadingReductionPct","CellIrradiation","CellVertices","CellAreas"}){
   var property=typeof(PvExposureResult).GetProperty(name);var array=property.GetValue(result) as Array;if(array==null)continue;
   var filtered=Array.CreateInstance(array.GetType().GetElementType(),indices.Length);for(int i=0;i<indices.Length;i++)filtered.SetValue(array.GetValue(indices[i]),i);property.SetValue(result,filtered);
  }
  result.LayoutSignature=null;result.Report=(result.Report??"")+" Selected original simulation cells; shading after panel removal has NOT been recalculated.";result.Validate();return result;
 }
}
}
