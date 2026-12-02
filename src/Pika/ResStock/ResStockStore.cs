using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Parquet;
using Parquet.Schema;

namespace PlugInSolar {
public sealed class ResStockStore {
    static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromMinutes(10)};
    static readonly ConcurrentDictionary<string,SemaphoreSlim> gates=new ConcurrentDictionary<string,SemaphoreSlim>();
    public string CacheRoot {get;}
    public ResStockStore(string root=null){CacheRoot=root??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pika","ResStock", "2025-amy2018-r1");}
    public async Task<string> FetchAsync(string url,string relative,bool offline,bool refresh,CancellationToken token) {
        string path=Path.Combine(CacheRoot,relative);var gate=gates.GetOrAdd(path,_=>new SemaphoreSlim(1,1));await gate.WaitAsync(token).ConfigureAwait(false);
        try {
            if(File.Exists(path)&&new FileInfo(path).Length>0&&(!refresh||offline))return path;
            if(offline)throw new IOException("Not cached for offline use: "+relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+"."+Guid.NewGuid().ToString("N")+".part";
            try {
                using var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);response.EnsureSuccessStatusCode();
                using(var source=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false))
                using(var target=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))await source.CopyToAsync(target,token).ConfigureAwait(false);
                long bytes=new FileInfo(temp).Length;if(bytes==0||(response.Content.Headers.ContentLength.HasValue&&bytes!=response.Content.Headers.ContentLength.Value))throw new IOException("Incomplete download.");
                token.ThrowIfCancellationRequested();File.Move(temp,path,true);return path;
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }finally{gate.Release();}
    }
    public async Task<ResStockCatalog> CatalogAsync(string local,bool refresh,CancellationToken token) {
        string path=string.IsNullOrWhiteSpace(local)?await FetchAsync(ResStockRelease.CatalogUrl,"GA_upgrade0.csv.gz",false,refresh,token).ConfigureAwait(false):Path.GetFullPath(local);
        return ResStockCatalog.Read(path,string.IsNullOrWhiteSpace(local)?ResStockRelease.CatalogUrl:path,token);
    }
    public async Task<ResStockProfile> LoadAsync(ResStockModel model,bool hourly,bool offline,CancellationToken token) {
        model.Validate();string url=ResStockRelease.ProfileUrl(model.Id);
        string path=await FetchAsync(url,Path.Combine("profiles",model.Id+"-0.parquet"),offline,false,token).ConfigureAwait(false);
        return await ReadProfileAsync(path,model,hourly,token).ConfigureAwait(false);
    }
    public static async Task<ResStockProfile> ReadProfileAsync(string path,ResStockModel model,bool hourly,CancellationToken token) {
        model.Validate();using var reader=await ParquetReader.CreateAsync(path,cancellationToken:token).ConfigureAwait(false);
        var fields=reader.Schema.GetDataFields();
        var time=fields.SingleOrDefault(f=>f.Name=="timestamp")??throw new InvalidDataException("Missing timestamp in ResStock profile.");
        var energy=fields.SingleOrDefault(f=>f.Name==ResStockRelease.Electricity)??throw new InvalidDataException("Missing verified gross electricity column: "+ResStockRelease.Electricity);
        // Parquet.Net 5.2 cannot delta-decode into DateTime. Read the physical INT64
        // column and convert using its declared logical timestamp unit, without changing the file.
        var dateField=time as DateTimeDataField ?? throw new InvalidDataException("Timestamp is not a Parquet date/time field.");
        DataField readTime=time;
        bool rawTime=dateField.DateTimeFormat!=DateTimeFormat.Impala;
        if(rawTime){readTime=new DataField<long>("timestamp",time.IsNullable);_ = new ParquetSchema(readTime);}
        var identity=fields.SingleOrDefault(f=>f.Name=="bldg_id")??throw new InvalidDataException("Missing model identity column.");
        var times=new List<DateTime>();var values=new List<double>();
        for(int g=0;g<reader.RowGroupCount;g++) {
            token.ThrowIfCancellationRequested();using var group=reader.OpenRowGroupReader(g);
            var t=(await group.ReadColumnAsync(readTime,token).ConfigureAwait(false)).Data;
            var e=(await group.ReadColumnAsync(energy,token).ConfigureAwait(false)).Data;
            var ids=(await group.ReadColumnAsync(identity,token).ConfigureAwait(false)).Data;
            if(ids.Length!=t.Length)throw new InvalidDataException("Unequal model identity and timestamp lengths.");
            if(t.Length!=e.Length)throw new InvalidDataException("Unequal timestamp and demand lengths.");
            for(int i=0;i<t.Length;i++) {
                if(ids.GetValue(i)==null||Convert.ToInt32(ids.GetValue(i),CultureInfo.InvariantCulture)!=model.Id)throw new InvalidDataException("Profile model ID does not match selected metadata.");
                object tv=t.GetValue(i),ev=e.GetValue(i);if(tv==null||ev==null)throw new InvalidDataException("Missing timestamp or demand value.");
                DateTime dt;
                if(rawTime){long raw=Convert.ToInt64(tv,CultureInfo.InvariantCulture);long ticks;
                    if(dateField.DateTimeFormat==DateTimeFormat.DateAndTimeMicros)ticks=checked(raw*10);
                    else if(dateField.DateTimeFormat==DateTimeFormat.DateAndTime)ticks=checked(raw*10000);
                    else if(dateField.DateTimeFormat==DateTimeFormat.Timestamp)ticks=dateField.Unit==DateTimeTimeUnit.Micros?checked(raw*10):dateField.Unit==DateTimeTimeUnit.Nanos?raw/100:dateField.Unit==DateTimeTimeUnit.Millis?checked(raw*10000):throw new InvalidDataException("Unknown timestamp unit.");
                    else throw new InvalidDataException("Unsupported timestamp representation.");
                    dt=new DateTime(1970,1,1).AddTicks(ticks);
                }else dt=(DateTime)tv;
                times.Add(DateTime.SpecifyKind(dt,DateTimeKind.Unspecified));
                double v=Convert.ToDouble(ev,CultureInfo.InvariantCulture);if(!double.IsFinite(v)||v<0)throw new InvalidDataException("Invalid/negative household electricity consumption.");values.Add(v);
            }
        }
        var profile=Normalize(model,times.ToArray(),values.ToArray(),hourly);
        using var file=File.OpenRead(path);profile.SourceHash=Convert.ToHexString(SHA256.HashData(file));
        profile.Source=ResStockRelease.ProfileUrl(model.Id);profile.RetrievedUtc=DateTime.UtcNow.ToString("O");return profile;
    }
    public static ResStockProfile Normalize(ResStockModel model,DateTime[] times,double[] values,bool hourly) {
        if(times.Length!=values.Length||times.Length!=35040)throw new InvalidDataException("AMY2018 baseline requires 35,040 complete 15-minute intervals.");
        var expected=new DateTime(2018,1,1,0,15,0);
        for(int i=0;i<times.Length;i++) {
            if(times[i]!=expected.AddMinutes(15*i))throw new InvalidDataException("Missing, duplicate, unordered or unexpected interval at index "+i+". Expected fixed EST interval ends in 2018.");
            if(!double.IsFinite(values[i])||values[i]<0)throw new InvalidDataException("Invalid demand at index "+i);
        }
        var notes=new List<string>{"Reference demand simulated with AMY2018; selecting a different EPW does not resimulate demand.","Existing PV and batteries are excluded by the initial selector. No stock weights applied."};
        double total=values.Sum();if(model.AnnualKwh.HasValue&&Math.Abs(total-model.AnnualKwh.Value)>Math.Max(1.0,model.AnnualKwh.Value*0.005))notes.Add("Time-series total differs from metadata annual electricity by more than 0.5% or 1 kWh; review before analysis.");
        if(hourly){var t=new DateTime[8760];var v=new double[8760];for(int i=0;i<8760;i++){t[i]=times[i*4+3];for(int j=0;j<4;j++)v[i]+=values[i*4+j];}times=t;values=v;}
        return new ResStockProfile{Model=model,IntervalEnds=times,DemandKwh=values,IntervalMinutes=hourly?60:15,Notes=notes.ToArray()};
    }
}
}
