using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace PlugInSolar {
public static class ResStockRelease {
    public const string Id = "2025/resstock_amy2018_release_1";
    public const string Label = "2025 Release 1 · AMY2018 · Baseline";
    public const string Root = "https://oedi-data-lake.s3.amazonaws.com/nrel-pds-building-stock/end-use-load-profiles-for-us-building-stock/" + Id + "/";
    public const string Electricity = "out.electricity.total.energy_consumption..kwh";
    public static string CatalogUrl => Root + "metadata_and_annual_results/by_state/full/csv/state=GA/GA_upgrade0.csv.gz";
    public static string ProfileUrl(int id) { if(id<=0)throw new ArgumentException("Invalid model ID.");return Root+"timeseries_individual_buildings/by_state/upgrade=0/state=GA/"+id+"-0.parquet"; }
}
public sealed class ResStockModel {
    public string Release {get;set;} = ResStockRelease.Id;
    public int Id {get;set;}
    public string State {get;set;} = "GA";
    public int Upgrade {get;set;}
    public Dictionary<string,string> Fields {get;set;} = new Dictionary<string,string>();
    public string CatalogSource {get;set;}
    public string CatalogHash {get;set;}
    public string RetrievedUtc {get;set;}
    public double? AnnualKwh {get;set;}
    public string Get(string key) => Fields.TryGetValue(key,out var v)?v:"";
    public string County => Get("in.county_name");
    public string Dwelling => Get("in.geometry_building_type_recs");
    public string Area => Get("in.geometry_floor_area");
    public string Heating => Get("in.hvac_heating_type_and_fuel");
    public string Key => Release+"/"+State+"/"+Upgrade+"/"+Id;
    public void Validate() { if(Release!=ResStockRelease.Id||State!="GA"||Upgrade!=0||Id<=0)throw new ArgumentException("Only Georgia 2025 Release 1 AMY2018 baseline models are supported."); }
    public override string ToString()=>Id+" · "+County+" · "+Dwelling+" · "+Area+" ft² · "+Heating;
}
public sealed class ResStockProfile {
    public ResStockModel Model {get;set;}
    public DateTime[] IntervalEnds {get;set;} = Array.Empty<DateTime>();
    public double[] DemandKwh {get;set;} = Array.Empty<double>();
    public int IntervalMinutes {get;set;}
    public string TimeConvention {get;set;} = "Fixed EST (UTC-05:00), interval end; no DST conversion";
    public string Weather {get;set;} = "AMY2018";
    public string Source {get;set;}
    public string SourceHash {get;set;}
    public string RetrievedUtc {get;set;}
    public string[] Notes {get;set;} = Array.Empty<string>();
    public double TotalKwh => DemandKwh.Sum();
    public bool IsFullYear => IntervalEnds.Length*IntervalMinutes==365*24*60 && IntervalEnds.Length>0 && IntervalEnds[0].AddMinutes(-IntervalMinutes)==new DateTime(2018,1,1) && IntervalEnds.Last()==new DateTime(2019,1,1);
    public override string ToString()=>"ResStock "+Model?.Id+": "+DemandKwh.Length+" × "+IntervalMinutes+" min; "+TotalKwh.ToString("N1")+" kWh; "+TimeConvention;
}
}
