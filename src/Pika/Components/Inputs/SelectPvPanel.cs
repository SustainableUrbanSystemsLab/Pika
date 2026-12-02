using System;
using System.Drawing;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using Grasshopper.Kernel;

namespace PlugInSolar {
public class SelectPvPanelComponent : GH_Component {
    string selectedModel=PvPanelCatalog.DefaultModel;
 LibraryItem snapshot;ProductInputs presentation;
    public SelectPvPanelComponent():base("Pika Select PV Panel","Select PV","Select a catalog module or enter custom module specifications. Required inputs: none for the built-in catalog selection. Custom mode requires all seven electrical fields and three dimensions.","Pika", "01 Inputs") { presentation=new ProductInputs(this,"Remaining Capacity (%)");if(CapacityInput)presentation.Set(false,false); }
    public override Guid ComponentGuid=>new Guid("e8f23d57-f03c-49ba-b1c1-a4e648ae234e");
    protected virtual bool CapacityInput=>true;
    protected override Bitmap Icon=>Assets.Icon("01_Pika_Select_PV_Panel");
    protected override void RegisterInputParams(GH_InputParamManager p) {
        int i=p.AddTextParameter("Product ID","ID","Optional catalog model ID. Overrides the built-in dropdown when supplied.",GH_ParamAccess.item);p[i].Optional=true;
        p.AddBooleanParameter("Custom Module","Custom","True uses the custom electrical and dimension inputs instead of the catalog.",GH_ParamAccess.item,false);
        string[] names={"Rated DC Power","Module Efficiency","Pmax Temperature Coefficient","Vmp","Imp","Voc","Isc","Width","Height","Thickness"};
        string[] units={"STC power per module, Wp.","Module efficiency, percent.","Power temperature coefficient, percent per °C.","Maximum-power voltage, V.","Maximum-power current, A.","Open-circuit voltage, V.","Short-circuit current, A.","Module width, m.","Module height, m.","Module thickness, m."};
        for(int j=0;j<names.Length;j++) {
            int index=p.AddNumberParameter(names[j],names[j],units[j]+" Required in custom mode.",GH_ParamAccess.item);
            p[index].Optional=true;
        }
        if(CapacityInput)p.AddNumberParameter("Remaining Capacity (%)","Remaining %","For new panels use the default 100%. For decommissioned or reused panels enter the remaining output power as a percentage of the original rating (e.g. 85 means 85% remaining, 15% loss). Applied once to DC power, not to Vmp/Imp/Voc/Isc. User-supplied assumption, not a safety assessment. If custom ratings already represent measured degraded power, use 100% to avoid double counting.",GH_ParamAccess.item,100);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p) {
        p.AddGenericParameter("Panel Dimensions","Dims","Grouped dimensions in meters. Connect to PV Geometry Generator → Panel Dimensions.",GH_ParamAccess.item);
        p.AddGenericParameter("Module Specifications","Module Specs","Grouped STC electrical properties. Connect to PV Energy Calculator or a Panel to inspect electrical ratings.",GH_ParamAccess.item);
        p.AddTextParameter("Product","Product","Manufacturer and exact model ID.",GH_ParamAccess.item);
        p.AddTextParameter("Datasheet","Source","Manufacturer source and revision used for this catalog snapshot.",GH_ParamAccess.item);
        p.AddTextParameter("Available Products","Catalog","Supported product IDs for a Value List or text input.",GH_ParamAccess.list);
    }
    protected override void SolveInstance(IGH_DataAccess da) { PikaPortNames.Refresh(this);
        try {
            bool custom=false;ProductInputs.Get(this,da,"Custom Module",ref custom);
            string id="";bool supplied=!custom&&ProductInputs.Get(this,da,"Product ID",ref id);
            if(!custom&&!supplied&&HasExternalProduct)throw new ArgumentException("Connected Product ID has no valid value.");
            var item=supplied?UserLibrary.Panels().SingleOrDefault(x=>x.Id==id||x.Name==id):snapshot;
            if(supplied&&item==null)throw new ArgumentException("Unknown product ID: "+id);
            var product=item!=null?JsonSerializer.Deserialize<PanelProduct>(item.Payload):new PanelProduct{Specs=PvPanelCatalog.Specifications(selectedModel),Dimensions=PvPanelCatalog.Dimensions(selectedModel)};
            var values=ProductForms.UnpackPanel(JsonSerializer.Serialize(product));
            var keys=new[]{"PowerW","EfficiencyPct","GammaPmaxPctPerC","Vmp","Imp","Voc","Isc","WidthM","HeightM","ThicknessM"};
            bool overridden=false;
            for(int i=0;i<keys.Length;i++){double v=0;bool got=ProductInputs.Get(this,da,ProductForms.PanelInputs[i],ref v);if(!got&&(custom||ProductInputs.Supplied(this,ProductForms.PanelInputs[i])))throw new ArgumentException("Supply "+ProductForms.PanelInputs[i]+".");if(got){values[keys[i]]=EntryEditor.N(v);overridden=true;}}
            product=JsonSerializer.Deserialize<PanelProduct>(ProductForms.PackPanel(values));var specs=product.Specs;var dims=product.Dimensions;
            if(overridden){specs.Revision=(specs.Revision??"")+"; user input overrides applied";}
            double remaining=100;if(CapacityInput)ProductInputs.Get(this,da,"Remaining Capacity (%)",ref remaining);specs.RemainingCapacityPct=remaining;specs.Validate();
            da.SetData(0,new PvPanelDimensionsData(dims));
            da.SetData(1,new PvModuleSpecsData(specs));
            da.SetData(2,specs.Manufacturer+" "+specs.Model+FormattableString.Invariant($" | Original {specs.PowerW:0.###} Wp | Remaining {specs.RemainingCapacityPct:0.###}% (user assumption) | Effective {specs.EffectivePowerW:0.###} Wp"));da.SetData(3,custom?"User supplied":specs.SourceUrl+" | "+specs.Revision+(item?.UserEdited==true?" | User-edited model snapshot":""));da.SetDataList(4,UserLibrary.Panels().Select(x=>x.Id));
            Message=specs.RemainingCapacityPct<100?FormattableString.Invariant($"{specs.RemainingCapacityPct:0.###}% remaining"):null;
        }catch(Exception e){foreach(var output in Params.Output)output.ClearData();Message=null;AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}
    }
    public override void CreateAttributes() { m_attributes=new PvActionAttributes(this,()=>"Pick product… · "+(snapshot?.Name??selectedModel),(c,p)=>ChooseProduct(),tooltip:()=>"Choose a product, edit specifications or add a model to My Library."); }
    public string SelectedProduct => selectedModel;
    public bool HasExternalProduct => ProductInputs.Supplied(this,"Product ID");
    public string CompactProductLabel => selectedModel.StartsWith("Heliene") ? selectedModel.Replace("Heliene 60M G1 All Black ","Heliene ") : selectedModel.Replace("NEG9R.28", "").Replace("TSM-", "Trina ")+"W";
    public void SelectProduct(string id) {
        PvPanelCatalog.Specifications(id); // Reject unsupported IDs before changing state.
        if(HasExternalProduct)return;
        if(selectedModel==id)return;
        RecordUndoEvent("Select PV panel");selectedModel=id;snapshot=null;
        Attributes?.ExpireLayout();ExpireSolution(true);
    }
    public ContextMenuStrip CreateProductMenu() {
        var menu=new ContextMenuStrip();
        if(HasExternalProduct) {
            var hint=new ToolStripMenuItem("Product ID is supplied externally; disconnect or clear it to choose here.");hint.Enabled=false;menu.Items.Add(hint);
        }
        foreach(string id in PvPanelCatalog.ModelIds) {
            string choice=id;
            var item=new ToolStripMenuItem(id.StartsWith("Heliene")?id:"Trina Solar "+id);
            item.Checked=selectedModel==choice;item.Enabled=!HasExternalProduct;
            item.Click+=(s,e)=>SelectProduct(choice);menu.Items.Add(item);
        }
        return menu;
    }
    protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu) {
        base.AppendAdditionalComponentMenuItems(menu);Menu_AppendItem(menu,"Advanced inputs",(s,e)=>presentation.Set(!presentation.Advanced),true,presentation.Advanced);Menu_AppendItem(menu,"Pick product…",(s,e)=>ChooseProduct());Menu_AppendSeparator(menu);
        var products=Menu_AppendItem(menu,"Panel product");
        foreach(string id in PvPanelCatalog.ModelIds) {
            string choice=id;
            Menu_AppendItem(products.DropDown,id.StartsWith("Heliene")?id:"Trina Solar "+id,(s,e)=>SelectProduct(choice),!HasExternalProduct,selectedModel==choice);
        }
    }
    void ChooseProduct(){try{if(HasExternalProduct){AddRuntimeMessage(GH_RuntimeMessageLevel.Remark,"Product ID supplies the selection. Disconnect or clear it to choose a different product.");return;}var all=UserLibrary.Panels();var current=snapshot??all.First(x=>x.Id==selectedModel);using var dialog=new ProductPicker("panel",all,current,ProductForms.PanelFields,ProductForms.UnpackPanel,ProductForms.PackPanel,ProductInputs.External(this,ProductForms.PanelInputs,new[]{"PowerW","EfficiencyPct","GammaPmaxPctPerC","Vmp","Imp","Voc","Isc","WidthM","HeightM","ThicknessM"}));if(dialog.ShowModal(Rhino.UI.RhinoEtoApp.MainWindow)){RecordUndoEvent("Select panel");snapshot=dialog.Selection;Attributes?.ExpireLayout();ExpireSolution(true);}}catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
    public override bool Write(GH_IO.Serialization.GH_IWriter w){w.SetString("SelectedProduct",selectedModel);w.SetString("ProductSnapshot",JsonSerializer.Serialize(snapshot));w.SetBoolean("PickerAdvanced",presentation.Advanced);return base.Write(w);}
    public override bool Read(GH_IO.Serialization.GH_IReader r){presentation.Set(!r.ItemExists("PickerAdvanced")||r.GetBoolean("PickerAdvanced"),false);if(r.ItemExists("SelectedProduct"))selectedModel=r.GetString("SelectedProduct");if(r.ItemExists("ProductSnapshot"))snapshot=JsonSerializer.Deserialize<LibraryItem>(r.GetString("ProductSnapshot"));bool result=base.Read(r);presentation.Rebind();return result;}
}
}
