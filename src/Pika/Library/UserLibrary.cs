using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
namespace PlugInSolar {
public sealed class LibraryItem {
 public string Id {get;set;} public string Kind {get;set;} public string Name {get;set;}
 public string Payload {get;set;} public string UpdatedUtc {get;set;}
 public bool BuiltIn {get;set;} public bool UserEdited {get;set;}
}
public sealed class PanelProduct {
 public PvModuleSpecs Specs {get;set;} public PvPanelDimensions Dimensions {get;set;}
 public void Validate(){if(Specs==null||Dimensions==null||string.IsNullOrWhiteSpace(Specs.Model))throw new ArgumentException("Model name is required.");Specs.Validate();Dimensions.Validate();}
}
public sealed class UserLibrary {
 public string Root {get;}
 public UserLibrary(string root=null){Root=root??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pika","MyLibrary");}
 string PathName=>Path.Combine(Root,"library-v1.json");
 public List<LibraryItem> Read(string kind=null){
  if(!File.Exists(PathName))return new List<LibraryItem>();
  try{var rows=JsonSerializer.Deserialize<List<LibraryItem>>(File.ReadAllText(PathName))??throw new Exception("Empty JSON");
   if(rows.Any(x=>x==null||string.IsNullOrEmpty(x.Id)||string.IsNullOrEmpty(x.Kind)||x.Payload==null)||rows.Select(x=>x.Id).Distinct().Count()!=rows.Count)throw new Exception("Invalid records");
   return rows.Where(x=>kind==null||x.Kind==kind).ToList();
  }catch(Exception e){throw new IOException("My Library could not be read. Your file has been preserved: "+PathName,e);}
 }
 public LibraryItem Save(LibraryItem item){
  if(item==null||string.IsNullOrWhiteSpace(item.Name)||string.IsNullOrWhiteSpace(item.Kind)||string.IsNullOrWhiteSpace(item.Payload))throw new ArgumentException("Library name, kind and data are required.");
  Directory.CreateDirectory(Root);
  using var gate=new FileStream(Path.Combine(Root,"library.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
  var rows=Read();var copy=HouseholdChecks.Copy(item);copy.Id=item.BuiltIn||string.IsNullOrWhiteSpace(item.Id)?Guid.NewGuid().ToString("N"):item.Id;copy.BuiltIn=false;copy.UpdatedUtc=DateTime.UtcNow.ToString("O");
  rows.RemoveAll(x=>x.Id==copy.Id);rows.Add(copy);
  var temp=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.WriteAllText(temp,JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));File.Move(temp,PathName,true);}finally{if(File.Exists(temp))File.Delete(temp);}return copy;
 }
 public static List<LibraryItem> Panels(){var rows=PvPanelCatalog.ModelIds.Select(id=>new LibraryItem{Id=id,Name=id,Kind="panel",BuiltIn=true,Payload=JsonSerializer.Serialize(new PanelProduct{Specs=PvPanelCatalog.Specifications(id),Dimensions=PvPanelCatalog.Dimensions(id)})}).ToList();rows.AddRange(new UserLibrary().Read("panel"));return rows;}
 public static List<LibraryItem> Inverters(){var rows=PvInverterCatalog.Ids.Select(id=>new LibraryItem{Id=id,Name=id,Kind="inverter",BuiltIn=true,Payload=JsonSerializer.Serialize(PvInverterCatalog.Get(id))}).ToList();rows.AddRange(new UserLibrary().Read("inverter"));return rows;}
}
}
