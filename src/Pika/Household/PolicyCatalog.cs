using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace PlugInSolar {
public static class PolicyCatalog {
    public static List<HouseholdPolicy> Read(string path=null){
        using var stream=string.IsNullOrWhiteSpace(path)?Assembly.GetExecutingAssembly().GetManifestResourceStream("PlugInSolar.Assets.grid-rules.csv"):File.OpenRead(path);
        if(stream==null)throw new IOException("Bundled Grid Rules CSV was not found. Supply PolicyFile or rebuild with the resource.");
        using var reader=new StreamReader(stream);var records=Parse(reader);
        if(string.IsNullOrWhiteSpace(path)){var prices=EiaPrices.Bundled();foreach(var rate in prices.Prices){foreach(var mode in new[]{"zero_export","unrestricted"}){var id=rate.State.ToLowerInvariant()+"-research-"+(mode=="zero_export"?"zero":"export");var p=records.FirstOrDefault(x=>x.ConfigId==id);if(p==null){p=new HouseholdPolicy{ConfigId=id,Version="1",State=rate.State,Name=rate.StateName+" · "+(mode=="zero_export"?"zero export":"export scenario"),Scope="Residential research assumption; confirm utility and installation rules separately",ExportMode=mode,ControlBasis=mode=="zero_export"?"assumed":"unknown",Basis="state_average",RuleEvidence="user_assumption",UploadedDate=prices.RetrievedUtc.Substring(0,10),Source="Pika research scenario; not a statement of state law"};records.Add(p);}EiaPrices.Apply(p,prices);}}}
        foreach(var item in new UserLibrary().Read("rule")){var p=JsonSerializer.Deserialize<HouseholdPolicy>(item.Payload);p.ValidateRules();records.RemoveAll(x=>x.ConfigId==p.ConfigId);records.Add(p);}return records;
    }
    public static List<HouseholdPolicy> Parse(TextReader reader){
        using var rows=ResStockCsv.Rows(reader,',').GetEnumerator();if(!rows.MoveNext())throw new ArgumentException("Empty policy CSV.");
        var headers=rows.Current;if(headers.Distinct().Count()!=headers.Length)throw new ArgumentException("Duplicate policy CSV headers.");
        var index=headers.Select((h,i)=>(h,i)).ToDictionary(x=>x.h,x=>x.i);
        foreach(var name in new[]{"config_id","version","state","name","scope","export_mode","export_limit_kw","control_basis","billing_method","import_rate","export_rate","fixed_charge_before","fixed_charge_after","basis","effective_from","effective_to","source","reviewed_date","uploaded_date"})if(!index.ContainsKey(name))throw new ArgumentException("Missing policy column: "+name);
        var result=new List<HouseholdPolicy>();var ids=new HashSet<string>();int line=1;
        while(rows.MoveNext()){line++;var r=rows.Current;if(r.Length==1&&string.IsNullOrWhiteSpace(r[0]))continue;if(r.Length!=headers.Length)throw new ArgumentException("Wrong cell count in policy row "+line);
            string Get(string key)=>index.TryGetValue(key,out var i)?r[i].Trim():"";
            double? Num(string key){var v=Get(key);if(v=="")return null;if(!double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var x)||!double.IsFinite(x)||x<0)throw new ArgumentException("Invalid nonnegative number in "+key+", row "+line);return x;}
            var p=new HouseholdPolicy{ConfigId=Get("config_id"),Version=Get("version"),State=Get("state"),Name=Get("name"),Scope=Get("scope"),ExportMode=Get("export_mode"),ExportLimitKw=Num("export_limit_kw"),ControlBasis=Get("control_basis"),BillingMethod=Get("billing_method"),ImportRate=Num("import_rate"),ExportRate=Num("export_rate"),FixedBefore=Num("fixed_charge_before"),FixedAfter=Num("fixed_charge_after"),Basis=Get("basis"),EffectiveFrom=Get("effective_from"),EffectiveTo=Get("effective_to"),Source=Get("source"),ReviewedDate=Get("reviewed_date"),UploadedDate=Get("uploaded_date"),ScenarioDate=Get("scenario_date")};
            try{p.ValidateRules();}catch(Exception e){throw new ArgumentException("Policy row "+line+": "+e.Message);}
            if(!ids.Add(p.ConfigId))throw new ArgumentException("Duplicate config_id: "+p.ConfigId);result.Add(p);
        }
        if(result.Count==0)throw new ArgumentException("No policy configurations.");return result;
    }
}
}
