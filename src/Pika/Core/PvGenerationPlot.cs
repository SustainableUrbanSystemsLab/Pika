using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
namespace PlugInSolar {
public sealed class PvPlotLine {
 public string PanelId,Label; public double[] X,Y; public string[] Times;
}
public sealed class PvPlotResult {
 public List<PvPlotLine> Lines=new List<PvPlotLine>();
 public string Title,XLabel,YLabel,Report; public double XMin,XMax,YMax;
 public DateTimeOffset Origin; public string View;
 public string Tick(double x){
  if(View=="Daily"){int minutes=(int)Math.Round(x*60);return (minutes/60).ToString("00",CultureInfo.InvariantCulture)+":"+(minutes%60).ToString("00",CultureInfo.InvariantCulture);}
  if(View=="Monthly")return Origin.AddMonths((int)Math.Round(x)).ToString("yyyy-MM",CultureInfo.InvariantCulture);
  return Origin.AddHours(x).ToString("MM/dd HH:mm",CultureInfo.InvariantCulture);
 }
}
public static class PvGenerationPlot {
 static readonly CultureInfo C=CultureInfo.InvariantCulture;
 static DateTimeOffset Date(string text,DateTimeOffset reference){
  string[] formats={"yyyy-MM-dd","MM/dd","MM-dd"};DateTime parsed;
  if(!DateTime.TryParseExact(text.Trim(),formats,C,DateTimeStyles.None,out parsed))throw new ArgumentException("Date must be MM/dd or yyyy-MM-dd; use start..end for an inclusive range.");
  int year=text.Trim().Length==10?parsed.Year:reference.Year;
  return new DateTimeOffset(year,parsed.Month,parsed.Day,0,0,0,reference.Offset);
 }
 public static PvPlotResult Build(PvGenerationSeries s,string date,string view,IEnumerable<string> panelIds,bool daylight,string title){
  s.Validate();view=(view??"Daily").Trim();
  if(view.Equals("daily",StringComparison.OrdinalIgnoreCase))view="Daily";else if(view.Equals("period",StringComparison.OrdinalIgnoreCase))view="Period";else if(view.Equals("monthly",StringComparison.OrdinalIgnoreCase))view="Monthly";else throw new ArgumentException("View must be Daily, Period or Monthly.");
  var times=PvSeries.ValidateTime(s.IntervalStarts,s.StepHours);
  if(times.Any(t=>t.Offset!=times[0].Offset))throw new ArgumentException("Chart timestamps must use one local standard UTC offset.");
  var panels=(panelIds??Array.Empty<string>()).Select(x=>x.Trim()).Where(x=>x.Length>0).Distinct().ToArray();
  if(panels.Length==0)panels=s.PanelIds;
  var unknown=panels.Except(s.PanelIds).ToArray();if(unknown.Length>0)throw new ArgumentException("Unknown Panel IDs: "+string.Join(", ",unknown));
  DateTimeOffset begin=times[0],end=times.Last().AddHours(s.StepHours);
  if(!string.IsNullOrWhiteSpace(date)){
   var parts=date.Split(new[]{".."},StringSplitOptions.None);if(parts.Length>2)throw new ArgumentException("Use a date or start..end range.");
   begin=Date(parts[0],times[0]);end=Date(parts.Length==2?parts[1]:parts[0],times[0]).AddDays(1);
   if(end<=begin)throw new ArgumentException("Date range end must not precede start.");
  }else if(view=="Daily"){begin=new DateTimeOffset(times[0].Year,times[0].Month,times[0].Day,0,0,0,times[0].Offset);end=begin.AddDays(1);}
  var indices=Enumerable.Range(0,times.Length).Where(i=>times[i]<end&&times[i].AddHours(s.StepHours)>begin).ToArray();
  if(indices.Length==0)throw new ArgumentException("No data in the selected date range. EPW data uses year 2001; MM/dd ignores the year.");
  bool filter=daylight&&view!="Monthly";
  if(filter&&s.SolarElevation==null)throw new ArgumentException("Daylight Only requires solar elevation metadata. Recalculate DC with the new PV Energy Calculator, or set Daylight Only=False for older data. Zero generation is not a daylight test.");
  var r=new PvPlotResult{View=view,Origin=begin};
  string report="Local standard time, UTC"+times[0].ToString("zzz",C)+". Hourly samples are interval-average power plotted at interval midpoints. "+s.Attribution;
  foreach(var panel in panels){
   int p=Array.IndexOf(s.PanelIds,panel);
   if(view=="Monthly"){
    var months=new SortedDictionary<string,double>();
    foreach(int i in indices){
     var start=times[i]>begin?times[i]:begin;var stop=times[i].AddHours(s.StepHours)<end?times[i].AddHours(s.StepHours):end;
     while(start<stop){var boundary=new DateTimeOffset(start.Year,start.Month,1,0,0,0,start.Offset).AddMonths(1);var finish=boundary<stop?boundary:stop;string key=start.ToString("yyyy-MM",C);if(!months.ContainsKey(key))months[key]=0;months[key]+=s.PanelPowerW[p][i]*(finish-start).TotalHours/1000;start=finish;}
    }
    var first=DateTime.ParseExact(months.Keys.First()+"-01","yyyy-MM-dd",C);r.Origin=new DateTimeOffset(first,times[0].Offset);
    r.Lines.Add(new PvPlotLine{PanelId=panel,Label=panel,Times=months.Keys.ToArray(),X=months.Keys.Select(k=>{var d=DateTime.ParseExact(k+"-01","yyyy-MM-dd",C);return (double)((d.Year-first.Year)*12+d.Month-first.Month);}).ToArray(),Y=months.Values.ToArray()});
   }else{
    var kept=indices.Where(i=>!filter||s.SolarElevation[i]>0).ToArray();
    // Split by day in Daily mode, and also at omitted night intervals. Never bridge missing night samples.
    var segments=new List<List<int>>();
    foreach(int i in kept){bool split=segments.Count==0||i!=segments.Last().Last()+1||(view=="Daily"&&times[i].Date!=times[segments.Last().Last()].Date);if(split)segments.Add(new List<int>());segments.Last().Add(i);}
    foreach(var seg in segments)r.Lines.Add(new PvPlotLine{PanelId=panel,Label=panel+(view=="Daily"?" · "+times[seg[0]].ToString("MM/dd",C):""),Times=seg.Select(i=>times[i].ToString("o",C)).ToArray(),X=seg.Select(i=>{var mid=times[i].AddHours(s.StepHours/2);return view=="Daily"?mid.TimeOfDay.TotalHours:(mid-begin).TotalHours;}).ToArray(),Y=seg.Select(i=>s.PanelPowerW[p][i]).ToArray()});
   }
  }
  if(r.Lines.Count==0)throw new ArgumentException("No daylight samples in this range. Choose another date or set Daylight Only=False.");
  if(view=="Daily"&&r.Lines.Any(l=>l.X.Zip(l.X.Skip(1),(a,b)=>b<a).Any(x=>x)))throw new ArgumentException("Daily view does not support intervals spanning midnight. Use Period or Monthly view.");
  r.XMin=view=="Daily"&&!filter?0:r.Lines.Min(l=>l.X.Min());r.XMax=view=="Daily"&&!filter?24:r.Lines.Max(l=>l.X.Max());
  if(r.XMax==r.XMin){r.XMin-=view=="Monthly"?.5:s.StepHours/2;r.XMax+=view=="Monthly"?.5:s.StepHours/2;}
  r.YMax=r.Lines.Max(l=>l.Y.Max());if(r.YMax==0)r.YMax=1;else r.YMax*=1.08;
  r.XLabel=view=="Monthly"?"Month":view=="Daily"?"Local standard time":"Local standard date / time";
  r.YLabel=s.Kind+(view=="Monthly"?" energy [kWh]":" power [W]");
  string period=begin.ToString("yyyy-MM-dd",C)+" to "+end.AddTicks(-1).ToString("yyyy-MM-dd",C);
  r.Title=string.IsNullOrWhiteSpace(title)?s.Kind+(view=="Monthly"?" Monthly Energy":" Power")+" · "+period:title.Trim();
  r.Report=report+(view=="Monthly"?" Monthly energy integrates W × elapsed hours / 1000, splitting month boundaries. Partial dates/months contain only supplied intervals. Daylight Only is ignored to preserve energy totals.":filter?" Daylight filter uses midpoint solar elevation > 0°, retaining shaded zero-output samples.":" All supplied hours included.")+(view=="Daily"?" Daily ranges overlay separate dated curves; no averaging.":"");
  return r;
 }
}
}
