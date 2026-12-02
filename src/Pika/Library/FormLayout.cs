using System.Linq;using Eto.Forms;using Eto.Drawing;
namespace PlugInSolar {public static class FormLayout {
 // Separate horizontal groups prevent DynamicLayout sharing columns across unrelated rows.
 public static TableLayout Row(params object[] values){var row=new TableRow();foreach(var value in values){var control=value is string text?new Label{Text=text,VerticalAlignment=VerticalAlignment.Center}:value as Control;if(control is Label label)label.TextAlignment=TextAlignment.Left;row.Cells.Add(new TableCell(control,values.Length==1||value==null||control is TextBox||control is DropDown||control is PasswordBox));}return new TableLayout{Spacing=new Size(8,4),Rows={row}};}
}}
