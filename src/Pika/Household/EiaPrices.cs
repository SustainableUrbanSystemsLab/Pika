using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
namespace PlugInSolar {
public sealed class EiaPrice {
 public string State {get;set;} public string StateName {get;set;} public string Period {get;set;} public decimal UsdPerKwh {get;set;}
}
public sealed class EiaSnapshot {
 public string RetrievedUtc {get;set;} public string Source {get;set;} public List<EiaPrice> Prices {get;set;}
 public void Validate(){
  if(Prices==null||Prices.Count!=52||Prices.Select(p=>p.State).Distinct().Count()!=52||Prices.Any(p=>!EiaPrices.States.Contains(p.State)||p.UsdPerKwh<=0||!DateTime.TryParseExact(p.Period,"yyyy-MM",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))||Prices.Select(p=>p.Period).Distinct().Count()!=1)throw new ArgumentException("EIA snapshot must contain one complete monthly residential price for all 50 states, DC and US.");
  if(!DateTimeOffset.TryParse(RetrievedUtc,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out _))throw new ArgumentException("Missing EIA retrieval date.");
 }
}
public static class EiaPrices {
 public static readonly string[] States="AL AK AZ AR CA CO CT DE DC FL GA HI ID IL IN IA KS KY LA ME MD MA MI MN MS MO MT NE NV NH NJ NM NY NC ND OH OK OR PA RI SC SD TN TX UT VT VA WA WV WI WY US".Split(' ');
 static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(45)};
 public static string CachePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pika","Prices","eia-residential-v1.json");
 public static EiaSnapshot Bundled(){using var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("PlugInSolar.Assets.eia-residential.json")??throw new IOException("Bundled EIA prices are missing.");var result=JsonSerializer.Deserialize<EiaSnapshot>(s);result.Validate();return result;}
 public static EiaSnapshot Available(out string note){
  var bundled=Bundled();note="Bundled release snapshot";
  if(File.Exists(CachePath))try{var cached=JsonSerializer.Deserialize<EiaSnapshot>(File.ReadAllText(CachePath));cached.Validate();if(string.CompareOrdinal(cached.Prices[0].Period,bundled.Prices[0].Period)>=0){note="Downloaded local snapshot";return cached;}}
  catch{note="Saved price cache is invalid; using bundled release snapshot. Existing cache preserved.";}
  return bundled;
 }
 public static EiaSnapshot Parse(string json,string retrievedUtc){
  using var document=JsonDocument.Parse(json);var root=document.RootElement;
  if(!root.TryGetProperty("response",out var response)||!response.TryGetProperty("data",out var data))throw new ArgumentException("EIA returned no price data. Check the API key and try again.");
  string Text(JsonElement e,string key)=>e.TryGetProperty(key,out var v)?v.ToString():"";
  var rows=data.EnumerateArray().Where(x=>Text(x,"sectorid")=="RES"&&States.Contains(Text(x,"stateid"))).ToArray();
  if(rows.Length==0)throw new ArgumentException("EIA returned no residential state prices.");
  var period=rows.Max(x=>Text(x,"period"));var prices=new List<EiaPrice>();
  foreach(var row in rows.Where(x=>Text(x,"period")==period)){
   if(Text(row,"price-units")!="cents per kilowatt-hour"&&Text(row,"price-units")!="cents per kilowatthour")throw new ArgumentException("Unexpected EIA price units.");
   if(!decimal.TryParse(Text(row,"price"),NumberStyles.Float,CultureInfo.InvariantCulture,out var value)||value<=0)throw new ArgumentException("Missing or invalid EIA price; previous data retained.");
   prices.Add(new EiaPrice{State=Text(row,"stateid"),StateName=Text(row,"stateDescription"),Period=period,UsdPerKwh=value/100m});
  }
  var result=new EiaSnapshot{RetrievedUtc=retrievedUtc,Source="https://api.eia.gov/v2/electricity/retail-sales/",Prices=prices.OrderBy(x=>x.State).ToList()};result.Validate();return result;
 }
 public static async Task<EiaSnapshot> UpdateAsync(string key,CancellationToken token){
  if(string.IsNullOrWhiteSpace(key))throw new ArgumentException("Enter an EIA API key to update. Bundled prices work without a key.");
  // The credential is never persisted in a document, response snapshot, error or log.
  var url="https://api.eia.gov/v2/electricity/retail-sales/data/?api_key="+Uri.EscapeDataString(key.Trim())+"&frequency=monthly&data[0]=price&facets[sectorid][]=RES&sort[0][column]=period&sort[0][direction]=desc&length=500";
  string json;
  try{using var r=await http.GetAsync(url,token).ConfigureAwait(false);if(!r.IsSuccessStatusCode)throw new InvalidOperationException("EIA update failed (HTTP "+(int)r.StatusCode+"). Existing prices retained.");json=await r.Content.ReadAsStringAsync(token).ConfigureAwait(false);}
  catch(OperationCanceledException){throw new InvalidOperationException("EIA request cancelled or timed out. Existing prices retained.");}
  catch(HttpRequestException){throw new InvalidOperationException("Cannot reach EIA. Existing prices retained.");}
  var snapshot=Parse(json,DateTime.UtcNow.ToString("O"));token.ThrowIfCancellationRequested();
  var prior=Available(out _);if(string.CompareOrdinal(snapshot.Prices[0].Period,prior.Prices[0].Period)<0)throw new ArgumentException("EIA returned older prices; existing prices retained.");
  Directory.CreateDirectory(Path.GetDirectoryName(CachePath));var temp=CachePath+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllText(temp,JsonSerializer.Serialize(snapshot));token.ThrowIfCancellationRequested();File.Move(temp,CachePath,true);}finally{if(File.Exists(temp))File.Delete(temp);}return snapshot;
 }
 public static void Apply(HouseholdPolicy p,EiaSnapshot snapshot){snapshot.Validate();var price=snapshot.Prices.SingleOrDefault(x=>x.State==p.State)??throw new ArgumentException("No EIA residential price for this state.");p.PriceMode="eia_average";p.ImportRate=(double)price.UsdPerKwh;p.FixedBefore=0;p.FixedAfter=0;p.PricePeriod=price.Period;p.PriceRetrievedUtc=snapshot.RetrievedUtc;p.PriceSource=snapshot.Source;p.Basis="state_average";}
}
}
