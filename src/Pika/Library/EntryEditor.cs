using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Eto.Forms;
using Eto.Drawing;
namespace PlugInSolar {
public sealed class EntryField {
 public string Key,Label; public bool Required; public string[] Choices;
 public EntryField(string key,string label,bool required=false,string[] choices=null){Key=key;Label=label;Required=required;Choices=choices;}
}
public sealed class EntryEditor {
 public DynamicLayout Layout {get;}=new DynamicLayout{Spacing=new Size(8,4)};
 readonly Dictionary<string,Control> controls=new Dictionary<string,Control>();
 readonly Dictionary<string,string> external;
 readonly Dictionary<string,Label> errors=new Dictionary<string,Label>();
 readonly Dictionary<string,Label> descriptions=new Dictionary<string,Label>();
 readonly EntryField[] fields;
 Dictionary<string,string> original=new Dictionary<string,string>();
 public EntryEditor(EntryField[] fields,Dictionary<string,string> external=null){
  this.fields=fields;this.external=external??new Dictionary<string,string>();
  Layout.AddRow(FormLayout.Row(new Label{Text="* Required fields. Blank optional values remain unknown."}));
  foreach(var f in fields){Control c;if(f.Choices!=null){var d=new DropDown();foreach(var v in f.Choices)d.Items.Add(v);c=d;}else c=new TextBox();
   controls[f.Key]=c;errors[f.Key]=new Label{TextColor=Colors.DarkRed,Visible=false};descriptions[f.Key]=new Label{TextColor=Colors.DimGray,Visible=false};
   Layout.AddRow(FormLayout.Row(new Label{Text=f.Label+(f.Required?" *":""),Width=265,TextAlignment=TextAlignment.Left,VerticalAlignment=VerticalAlignment.Center},c));Layout.AddRow(FormLayout.Row(descriptions[f.Key]));Layout.AddRow(FormLayout.Row(errors[f.Key]));
  }
 }
 public void Fill(Dictionary<string,string> values){original=new Dictionary<string,string>(values);foreach(var f in fields){string value=values.TryGetValue(f.Key,out var v)?v:"";var c=controls[f.Key];bool locked=external.TryGetValue(f.Key,out var supplied);Set(f.Key,locked?supplied:value);c.Enabled=!locked;errors[f.Key].Text="";errors[f.Key].Visible=false;descriptions[f.Key].Visible=locked;descriptions[f.Key].Text=locked?"External input in use; product value: "+value+". Disconnect the wire to edit here.":"";}}
 public void Set(string key,string value){var c=controls[key];if(c is TextBox t)t.Text=value??"";else if(c is DropDown d)d.SelectedIndex=Array.IndexOf(fields.Single(f=>f.Key==key).Choices,value);}
 public string Get(string key){var c=controls[key];return c is TextBox t?t.Text.Trim():c is DropDown d&&d.SelectedIndex>=0?d.Items[d.SelectedIndex].Text:"";}
 public void Enable(string key,bool enabled){controls[key].Enabled=enabled&&!external.ContainsKey(key);}
 public Dictionary<string,string> Read(){var result=new Dictionary<string,string>();bool invalid=false;foreach(var f in fields){string value=external.ContainsKey(f.Key)?(original.TryGetValue(f.Key,out var old)?old:""):Get(f.Key);result[f.Key]=value;errors[f.Key].Text=f.Required&&string.IsNullOrWhiteSpace(value)?"Required":"";errors[f.Key].Visible=errors[f.Key].Text!="";if(errors[f.Key].Text!="")invalid=true;}if(invalid)throw new ArgumentException("Fill the fields marked Required.");return result;}
 public static double Number(Dictionary<string,string> values,string key){if(!double.TryParse(values[key],NumberStyles.Float,CultureInfo.InvariantCulture,out var v)||!double.IsFinite(v))throw new ArgumentException(key+": enter a finite number using a decimal point.");return v;}
 public static double? Nullable(Dictionary<string,string> values,string key)=>string.IsNullOrWhiteSpace(values[key])?null:Number(values,key);
 public static string N(double? n)=>n?.ToString("0.########",CultureInfo.InvariantCulture)??"";
}
public sealed class ProductPicker:Dialog<bool> {
 readonly string kind;
 readonly Func<string,Dictionary<string,string>> unpack;
 readonly Func<Dictionary<string,string>,string> pack;
 readonly EntryField[] fields;
 readonly List<LibraryItem> records;
 readonly ListBox list=new ListBox{Width=280,Height=440};
 readonly TextBox search=new TextBox();readonly DropDown origin=new DropDown();
 readonly Label status=new Label{TextColor=Colors.DarkRed};readonly CheckBox save=new CheckBox{Text="Save to My Library on Confirm"};
 readonly EntryEditor editor;LibraryItem current;
 public LibraryItem Selection {get;private set;}
 public ProductPicker(string kind,List<LibraryItem> records,LibraryItem selected,EntryField[] fields,Func<string,Dictionary<string,string>> unpack,Func<Dictionary<string,string>,string> pack,Dictionary<string,string> external=null){
  this.kind=kind;this.records=records;this.fields=fields;this.unpack=unpack;this.pack=pack;
  Title="Pika · Pick "+kind;ClientSize=new Size(970,760);Resizable=true;Padding=12;
  editor=new EntryEditor(fields,external);origin.Items.Add("All products");origin.Items.Add("Built-in library");origin.Items.Add("My Library");origin.SelectedIndex=0;
  search.TextChanged+=(s,e)=>Filter();origin.SelectedIndexChanged+=(s,e)=>Filter();list.SelectedIndexChanged+=(s,e)=>{if(list.SelectedValue is LibraryItem item)Fill(item);};
  var add=new Button{Text="Add custom model…"};add.Click+=(s,e)=>AddCustom();
  var confirm=new Button{Text="Confirm"};confirm.Click+=(s,e)=>Confirm();var cancel=new Button{Text="Cancel"};cancel.Click+=(s,e)=>Close(false);
  var left=new DynamicLayout{Spacing=new Size(6,6)};left.AddRow(FormLayout.Row("Search",search));left.AddRow(FormLayout.Row(origin));left.Add(list,true,true);left.AddRow(FormLayout.Row(add));
  var body=new TableLayout{Spacing=new Size(12,6),Rows={new TableRow(new TableCell(left,false),new TableCell(new Scrollable{Content=editor.Layout},true)){ScaleHeight=true}}};
  var layout=new DynamicLayout{Spacing=new Size(8,8)};layout.Add(body,true,true);layout.AddRow(FormLayout.Row(save));layout.AddRow(FormLayout.Row(status));layout.AddRow(FormLayout.Row(null,cancel,confirm));Content=layout;DefaultButton=confirm;AbortButton=cancel;
  Filter();if(selected!=null)Fill(selected);else if(records.Count>0)Fill(records[0]);
 }
 void Filter(){list.ItemTextBinding=Binding.Property<LibraryItem,string>(x=>x.Name);list.DataStore=records.Where(x=>(origin.SelectedIndex!=1||x.BuiltIn)&&(origin.SelectedIndex!=2||!x.BuiltIn)&&x.Name.IndexOf(search.Text??"",StringComparison.OrdinalIgnoreCase)>=0).ToList();}
 void Fill(LibraryItem item){current=HouseholdChecks.Copy(item);editor.Fill(unpack(item.Payload));save.Checked=false;status.Text=item.BuiltIn?"Built-in record. Edits apply to this component unless saved to My Library.":"My Library or saved document snapshot. Edits do not change other documents.";}
 void AddCustom(){using var dialog=new Dialog<bool>{Title="Add custom "+kind,ClientSize=new Size(620,720),Padding=12,Resizable=true};var form=new EntryEditor(fields);form.Fill(fields.ToDictionary(x=>x.Key,x=>""));var error=new Label{TextColor=Colors.DarkRed};var apply=new Button{Text="Use draft"};var cancel=new Button{Text="Cancel"};string payload=null;apply.Click+=(s,e)=>{try{payload=pack(form.Read());dialog.Close(true);}catch(Exception ex){error.Text=ex.Message;}};cancel.Click+=(s,e)=>dialog.Close(false);var layout=new DynamicLayout();layout.Add(new Scrollable{Content=form.Layout},true,true);layout.AddRow(FormLayout.Row(error));layout.AddRow(FormLayout.Row(null,cancel,apply));dialog.Content=layout;if(dialog.ShowModal(this)){var values=unpack(payload);Fill(new LibraryItem{Kind=kind,Name=values["Model"],Payload=payload});save.Checked=true;}}
 void Confirm(){try{if(current==null)throw new ArgumentException("Select a product.");var values=editor.Read();var payload=pack(values);var result=HouseholdChecks.Copy(current);result.Name=values["Model"];result.Payload=payload;result.UserEdited=current.UserEdited||payload!=pack(unpack(current.Payload));
  if(save.Checked==true)result=new UserLibrary().Save(result);Selection=result;Close(true);
 }catch(Exception ex){status.Text=ex.Message;}}
}
}
