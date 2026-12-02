using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Formats.Tar;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace PlugInSolar {
// Streaming RFC-4180 reader: quoted commas, escaped quotes and multiline cells.
public static class ResStockCsv {
    public static IEnumerable<string[]> Rows(TextReader reader,char delimiter) {
        var row=new List<string>();var cell=new StringBuilder();bool quoted=false,closed=false,any=false;
        int n;
        while((n=reader.Read())>=0) {
            char c=(char)n;any=true;
            if(quoted){if(c=='"'){if(reader.Peek()=='"'){reader.Read();cell.Append('"');}else{quoted=false;closed=true;}}else cell.Append(c);continue;}
            if(c=='"'&&cell.Length==0&&!closed){quoted=true;continue;}
            if(c==delimiter){row.Add(cell.ToString());cell.Clear();closed=false;continue;}
            if(c=='\r'||c=='\n'){if(c=='\r'&&reader.Peek()=='\n')reader.Read();row.Add(cell.ToString());yield return row.ToArray();row.Clear();cell.Clear();closed=false;any=false;continue;}
            if(closed)throw new InvalidDataException("Unexpected character after a quoted CSV field.");
            cell.Append(c);
        }
        if(quoted)throw new InvalidDataException("Unclosed quoted CSV field.");
        if(any||row.Count>0){row.Add(cell.ToString());yield return row.ToArray();}
    }
}
public sealed class ResStockCatalog {
    public List<ResStockModel> Models {get;}=new List<ResStockModel>();
    public int Excluded {get;private set;}
    public string Source {get;private set;}
    public static readonly string[] FilterKeys={"in.county_name","in.geometry_building_type_recs","in.geometry_floor_area","in.hvac_heating_type_and_fuel","in.vintage","in.hvac_cooling_type","in.water_heater_fuel","in.area_median_income"};
    public static readonly string[] FilterLabels={"County","Dwelling type","Floor area","Heating","Vintage","Cooling","Water heating fuel","Household income (% of AMI)"};
    public IEnumerable<ResStockModel> Filter(IDictionary<string,string> filters,string ignore=null)=>Models.Where(m=>filters.All(f=>f.Key==ignore||string.IsNullOrEmpty(f.Value)||m.Get(f.Key)==f.Value));
    public string[] Choices(IDictionary<string,string> filters,string key)=>Filter(filters,key).Select(m=>m.Get(key)).Where(s=>s.Length>0).Distinct().OrderBy(s=>s,StringComparer.Ordinal).ToArray();
    public static ResStockCatalog Read(string path,string source,CancellationToken token) {
        using var file=File.OpenRead(path);string hash=Convert.ToHexString(SHA256.HashData(file));file.Position=0;
        if(path.EndsWith(".gz",StringComparison.OrdinalIgnoreCase)) {
            using var zip=new GZipStream(file,CompressionMode.Decompress);
            // The official .csv.gz is a TAR archive. Detect it without trusting the extension.
            var prefix=new byte[512];int count=0,n;while(count<512&&(n=zip.Read(prefix,count,512-count))>0)count+=n;
            using var replay=new PrefixStream(prefix.Take(count).ToArray(),zip);
            bool tar=count==512&&prefix.Take(100).Contains((byte)0)&&prefix.Skip(100).Take(8).Any(b=>b>=(byte)'0'&&b<=(byte)'7');
            if(tar){using var archive=new TarReader(replay,leaveOpen:true);TarEntry e;while((e=archive.GetNextEntry())!=null){if(e.DataStream!=null&&e.Name.EndsWith(".csv",StringComparison.OrdinalIgnoreCase))return Parse(e.DataStream,',',source,hash,token);}throw new InvalidDataException("No CSV entry in archive.");}
            return Parse(replay,',',source,hash,token);
        }
        return Parse(file,path.EndsWith(".tsv",StringComparison.OrdinalIgnoreCase)?'\t':',',source,hash,token);
    }
    static ResStockCatalog Parse(Stream stream,char delimiter,string source,string hash,CancellationToken token) {
        using var text=new StreamReader(stream,Encoding.UTF8,true,65536,leaveOpen:true);
        using var rows=ResStockCsv.Rows(text,delimiter).GetEnumerator();if(!rows.MoveNext())throw new InvalidDataException("Empty metadata file.");
        var headers=rows.Current; if(headers.Distinct().Count()!=headers.Length)throw new InvalidDataException("Duplicate metadata headers.");
        var index=headers.Select((h,i)=>(h,i)).ToDictionary(x=>x.h,x=>x.i);
        foreach(var key in new[]{"bldg_id","upgrade","completed_status","in.state","in.has_pv","in.battery","in.simulation_control_run_period_calendar_year","in.sqft..ft2",ResStockRelease.Electricity}.Concat(FilterKeys.Where(k=>k!="in.area_median_income")))
            if(!index.ContainsKey(key))throw new InvalidDataException("Missing required 2025 baseline metadata column: "+key);
        var result=new ResStockCatalog{Source=source};var seen=new HashSet<int>();string stamp=DateTime.UtcNow.ToString("O");
        while(rows.MoveNext()) {
            token.ThrowIfCancellationRequested();var r=rows.Current;if(r.Length==1&&r[0]=="")continue;
            if(r.Length!=headers.Length)throw new InvalidDataException("Metadata row has a different number of cells than its header.");
            string Get(string k)=>r[index[k]];
            if(Get("in.state")!="GA")continue;
            if(Get("upgrade")!="0"||Get("in.simulation_control_run_period_calendar_year")!="2018")throw new InvalidDataException("Catalog must be Georgia AMY2018 baseline (upgrade 0).");
            // First release excludes pre-existing PV/storage to keep household demand interpretation explicit.
            if(Get("completed_status")!="Success"||Get("in.has_pv")!="No"||Get("in.battery")!="None"){result.Excluded++;continue;}
            if(!int.TryParse(Get("bldg_id"),out int id)||id<=0||!seen.Add(id))throw new InvalidDataException("Invalid or duplicate model ID.");
            var fields=headers.Select((h,i)=>(h,i)).Where(x=>x.h.StartsWith("in.",StringComparison.Ordinal)).ToDictionary(x=>x.h,x=>r[x.i]);
            double? annual=null;if(double.TryParse(Get(ResStockRelease.Electricity),NumberStyles.Float,CultureInfo.InvariantCulture,out double a)&&double.IsFinite(a)&&a>=0)annual=a;
            result.Models.Add(new ResStockModel{Id=id,Fields=fields,AnnualKwh=annual,CatalogSource=source,CatalogHash=hash,RetrievedUtc=stamp});
        }
        if(result.Models.Count==0)throw new InvalidDataException("No eligible Georgia baseline households. Initial support excludes existing PV, batteries and unsuccessful simulations.");
        return result;
    }
    sealed class PrefixStream:Stream {
        readonly byte[] prefix;readonly Stream tail;int position;
        public PrefixStream(byte[] p,Stream t){prefix=p;tail=t;}
        public override int Read(byte[] b,int o,int c){if(position<prefix.Length){int n=Math.Min(c,prefix.Length-position);Array.Copy(prefix,position,b,o,n);position+=n;return n;}return tail.Read(b,o,c);}
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override void Flush(){}public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
    }
}
}
