using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Eto.Forms;
using Eto.Drawing;

namespace PlugInSolar {
public sealed class ResStockChooser:Dialog<bool> {
    readonly ResStockCatalog catalog;
    readonly Dictionary<string,DropDown> controls=new Dictionary<string,DropDown>();
    readonly GridView grid=new GridView{AllowMultipleSelection=true,Height=300};
    readonly Label count=new Label();
    readonly DropDown units=new DropDown();
    readonly DropDown mode=new DropDown();
    bool updating;
    public Dictionary<string,string> Filters {get;}
    public List<int> SelectedIds {get;private set;}=new List<int>();
    public bool Metric {get;private set;}
    public ResStockChooser(ResStockCatalog data,IDictionary<string,string> filters,IEnumerable<int> selected,bool metric) {
        catalog=data;Filters=new Dictionary<string,string>(filters);Metric=metric;
        Title="Pika · Choose ResStock household";ClientSize=new Size(1120,780);Resizable=true;Padding=12;
        var layout=new DynamicLayout{Spacing=new Size(8,6)};
        layout.AddRow(FormLayout.Row(new Label{Text="Georgia · "+ResStockRelease.Label}));
        layout.AddRow(FormLayout.Row(new Label{Text="Representative simulated dwellings; existing PV, batteries and failed simulations excluded."}));
        units.Items.Add("m²");units.Items.Add("ft²");units.SelectedIndex=metric?0:1;
        mode.Items.Add("Multiple households");mode.Items.Add("Single household");mode.SelectedIndex=0;
        layout.AddRow(FormLayout.Row(new Label{Text="Filter households — choose conditions to narrow the table. Any means no restriction."}));
        layout.AddRow(FormLayout.Row(new Label{Text="100% AMI = the area median income reference level. These filters select models; they do not change their simulated demand."}));
        layout.AddRow(FormLayout.Row("Area units",units,"Selection",mode));
        for(int i=0;i<ResStockCatalog.FilterKeys.Length;i++) {
            string key=ResStockCatalog.FilterKeys[i];var drop=new DropDown{Width=600};controls[key]=drop;
            drop.SelectedIndexChanged+=(s,e)=>{if(updating)return;Filters[key]=drop.SelectedKey??"";RefreshChoices();};
            layout.AddRow(FormLayout.Row(ResStockCatalog.FilterLabels[i],drop));
        }
        units.SelectedIndexChanged+=(s,e)=>{Metric=units.SelectedIndex==0;RefreshChoices();};
        mode.SelectedIndexChanged+=(s,e)=>grid.AllowMultipleSelection=mode.SelectedIndex==0;
        AddColumn("Model ID",m=>m.Id.ToString(),80);AddColumn("County",m=>m.County,140);AddColumn("Dwelling",m=>m.Dwelling,220);
        AddColumn("Area",m=>AreaLabel(m.Area),130);AddColumn("Income (% of AMI)",m=>m.Get("in.area_median_income"),150);AddColumn("Heating",m=>m.Heating,220);AddColumn("Annual kWh",m=>m.AnnualKwh?.ToString("N0")??"Unknown",100);
        layout.AddRow(FormLayout.Row(count));layout.Add(grid,true,true);
        var cancel=new Button{Text="Cancel"};cancel.Click+=(s,e)=>Close(false);
        var apply=new Button{Text="Use selected households"};apply.Click+=(s,e)=>{SelectedIds=grid.SelectedItems.Cast<ResStockModel>().Select(m=>m.Id).OrderBy(x=>x).ToList();if(SelectedIds.Count==0){count.Text="Select at least one row.";return;}Close(true);};
        var reset=new Button{Text="Reset filters"};reset.Click+=(s,e)=>{Filters.Clear();RefreshChoices();};
        layout.AddRow(FormLayout.Row(reset,null,cancel,apply));DefaultButton=apply;AbortButton=cancel;Content=layout;
        RefreshChoices();var wanted=new HashSet<int>(selected);var rows=catalog.Filter(Filters).OrderBy(m=>m.Id).ToList();grid.SelectedRows=rows.Select((m,i)=>(m,i)).Where(x=>wanted.Contains(x.m.Id)).Select(x=>x.i).ToArray();
    }
    void AddColumn(string title,Func<ResStockModel,string> value,int width){grid.Columns.Add(new GridColumn{HeaderText=title,Width=width,DataCell=new TextBoxCell{Binding=Binding.Delegate<ResStockModel,string>(value)}});}
    string AreaLabel(string value) {
        if(!Metric)return value+" ft²";
        var numbers=value.TrimEnd('+').Split('-');
        if(numbers.All(x=>double.TryParse(x,NumberStyles.Float,CultureInfo.InvariantCulture,out _)))return string.Join("–",numbers.Select(x=>(double.Parse(x,CultureInfo.InvariantCulture)*0.09290304).ToString("0.0",CultureInfo.InvariantCulture)))+(value.EndsWith("+")?"+":"")+" m²";
        return value;
    }
    public static double RangeOrder(string key,string value){
        if(key!="in.geometry_floor_area"&&key!="in.area_median_income")return 0;
        if(value.TrimStart().StartsWith("<"))return -1;
        var match=System.Text.RegularExpressions.Regex.Match(value.Replace(",",""),@"\d+(?:\.\d+)?");
        return match.Success?double.Parse(match.Value,CultureInfo.InvariantCulture):double.MaxValue;
    }
    void RefreshChoices() {
        if(updating)return;updating=true;
        try {
            foreach(var pair in controls) {
                string key=pair.Key;var d=pair.Value;string current=Filters.TryGetValue(key,out var v)?v:"";
                d.Items.Clear();d.Items.Add(new ListItem{Key="",Text="Any"});
                foreach(var group in catalog.Filter(Filters,key).GroupBy(m=>m.Get(key)).Where(g=>g.Key.Length>0).OrderBy(g=>RangeOrder(key,g.Key)).ThenBy(g=>g.Key,StringComparer.Ordinal)) {
                    string option=group.Key;int n=group.Count();
                    d.Items.Add(new ListItem{Key=option,Text=(key=="in.geometry_floor_area"?AreaLabel(option):option)+" ("+n+")"});
                }
                // Preserve incompatible choices explicitly instead of silently substituting a household.
                if(current!=""&&!d.Items.Any(x=>x.Key==current))d.Items.Add(new ListItem{Key=current,Text=current+" (0 matches — change this filter)"});
                d.SelectedKey=current;
            }
            var rows=catalog.Filter(Filters).OrderBy(m=>m.Id).ToList();grid.DataStore=rows;count.Text=rows.Count+" matching households. Select rows; Ctrl/Cmd-click for multiple. "+catalog.Excluded+" excluded records.";
        }finally{updating=false;}
    }
}
}
