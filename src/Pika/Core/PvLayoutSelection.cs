using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Rhino;
using Rhino.Geometry;
namespace PlugInSolar {
public static class PvLayoutSelection {
 public static string Signature(PvLayoutBundle b) {
  var text=new StringBuilder(((int)b.Units).ToString());
  for(int i=0;i<b.Layout.Ids.Count;i++)text.Append('|').Append(b.Layout.Ids[i]).Append(':').Append(b.Layout.Panels[i].DataCRC(0)).Append(':').Append(b.Layout.Faces[i].DataCRC(0));
  return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
 }
 public static PvCandidateLayoutData Select(PvCandidateLayoutData source,PvDcResult dc,double? minimum,IEnumerable<string> exclusions,out PvDcResult selected,out string report) {
  if(source==null||!source.IsValid)throw new ArgumentException("Connect valid Candidate Layout data.");
  dc.Validate();var s=source.Value;var ids=s.Layout.Ids;
  if(ids.Count!=dc.PanelIds.Length||!new HashSet<string>(ids).SetEquals(dc.PanelIds))throw new ArgumentException("Candidate Layout and DC Results must contain exactly the same unique panel IDs.");
  if(!string.IsNullOrEmpty(dc.LayoutSignature)&&Signature(s)!=dc.LayoutSignature)throw new ArgumentException("DC Results belongs to different or moved geometry. Recalculate this layout first.");
  if(minimum.HasValue)PvSeries.Check(minimum.Value,"Minimum Panel Energy (kWh/panel)",0);
  var excluded=new HashSet<string>((exclusions??Array.Empty<string>()).Select(x=>x.Trim()).Where(x=>x.Length>0));
  var unknown=excluded.Except(ids).ToArray();if(unknown.Length>0)throw new ArgumentException("Unknown Exclude Panel IDs: "+string.Join(", ",unknown));
  var index=dc.PanelIds.Select((id,i)=>new{id,i}).ToDictionary(x=>x.id,x=>x.i);
  var keep=new List<int>();var reasons=new List<string>();
  for(int i=0;i<ids.Count;i++) {
   double kwh=dc.PanelPowerW[index[ids[i]]].Sum()*dc.StepHours/1000;
   bool low=minimum.HasValue&&kwh<minimum.Value,manual=excluded.Contains(ids[i]);
   if(low||manual)reasons.Add(ids[i]+": "+(low?"below energy threshold":"")+(low&&manual?"; ":"")+(manual?"excluded by ID":""));else keep.Add(i);
  }
  if(keep.Count==0)throw new ArgumentException("All panels were excluded. Lower the threshold or change Exclude Panel IDs; no usable DC Results can be produced.");
  var copy=(PvCandidateLayoutData)source.Duplicate();var l=copy.Value.Layout;
  var remove=Enumerable.Range(0,ids.Count).Except(keep).OrderByDescending(x=>x);
  foreach(int i in remove){l.Panels.RemoveAt(i);l.Faces.RemoveAt(i);l.Frames.RemoveAt(i);l.Normals.RemoveAt(i);l.Positions.RemoveAt(i);l.Ids.RemoveAt(i);}
  double scale=RhinoMath.UnitScale(s.Units,UnitSystem.Meters);
  l.AreaM2=l.Faces.Sum(f=>{using(var a=AreaMassProperties.Compute(f))return a.Area*scale*scale;});
  selected=new PvDcResult{WeatherSource=dc.WeatherSource,SolarElevation=dc.SolarElevation?.ToArray(),Latitude=dc.Latitude,Longitude=dc.Longitude,PanelIds=l.Ids.ToArray(),IntervalStarts=dc.IntervalStarts.ToArray(),StepHours=dc.StepHours,PanelPowerW=l.Ids.Select(id=>dc.PanelPowerW[index[id]].ToArray()).ToArray(),Module=dc.Module,SoilingPct=dc.SoilingPct,LayoutSignature=Signature(copy.Value),SelectionNote="Filtered original simulation; shading after panel removal has NOT been recalculated. Capture the layout and rerun PV Energy Calculator for final results."};
  selected.Validate();report=$"Selected {keep.Count}/{ids.Count} panels. Original panel IDs are retained. Threshold excludes strictly less than the supplied kWh/panel; equality is retained. Period: {dc.IntervalStarts.First()} to {dc.IntervalStarts.Last()} (interval starts), step {dc.StepHours} h. "+selected.SelectionNote+(string.IsNullOrEmpty(dc.LayoutSignature)?" Legacy results: geometry identity cannot be verified; only IDs were checked.":"")+"\n"+string.Join("\n",reasons);
  return copy;
 }
}
}
