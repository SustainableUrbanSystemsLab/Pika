using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Grasshopper.GUI;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Attributes;
namespace PlugInSolar {
public enum PvActionState { Normal, Loading, Ready, Failed }
// Shared canvas button. Mouse capture allows dragging out to cancel a click.
public sealed class PvActionAttributes : GH_ComponentAttributes {
    readonly Func<string> label;
    readonly Action<GH_Canvas,Point> action;
    readonly Func<bool> enabled;
    readonly Func<string> tooltip;
    readonly Func<PvActionState> state;
    RectangleF body,button;
    bool hovered,pressed;
    public PvActionAttributes(GH_Component owner,Func<string> text,Action<GH_Canvas,Point> click,
        Func<bool> enabled=null,Func<string> tooltip=null,Func<PvActionState> state=null):base(owner) {
        label=text;action=click;this.enabled=enabled;this.tooltip=tooltip;this.state=state;
    }
    bool CanClick => !Owner.Locked && (enabled?.Invoke() ?? true);
    protected override void Layout() {
        base.Layout();body=Bounds;
        // Expand parameter lanes, preserving the central name/icon and wire grips.
        float extra=Math.Max(0,260-body.Width)/2;
        if(extra>0) {
            body.Inflate(extra,0);
            foreach(var param in Owner.Params.Input) {
                var bounds=param.Attributes.Bounds;
                bounds.X-=extra;bounds.Width+=extra;param.Attributes.Bounds=bounds;
            }
            foreach(var param in Owner.Params.Output) {
                var bounds=param.Attributes.Bounds;
                bounds.Width+=extra;param.Attributes.Bounds=bounds;
            }
        }
        button=new RectangleF(body.Left,body.Bottom+4,body.Width,26);
        Bounds=RectangleF.Union(body,button);
    }
    bool UpdateHover(PointF point) {
        bool next=button.Contains(point)&&CanClick;
        if(next==hovered)return false;hovered=next;return true;
    }
    public override bool InvalidateCanvas(GH_Canvas canvas,GH_CanvasMouseEvent e) {
        bool changed=UpdateHover(e.CanvasLocation);
        return base.InvalidateCanvas(canvas,e)||changed;
    }
    protected override void Render(GH_Canvas canvas,Graphics graphics,GH_CanvasChannel channel) {
        var all=Bounds;
        try{Bounds=body;base.Render(canvas,graphics,channel);}finally{Bounds=all;}
        if(channel!=GH_CanvasChannel.Objects)return;
        bool active=CanClick,down=pressed&&hovered&&active;
        var status=state?.Invoke()??PvActionState.Normal;
        Color top=Color.FromArgb(104,110,116),bottom=Color.FromArgb(65,71,77);
        if(status==PvActionState.Ready){top=Color.FromArgb(76,120,88);bottom=Color.FromArgb(43,82,54);}
        if(status==PvActionState.Failed){top=Color.FromArgb(159,99,62);bottom=Color.FromArgb(114,66,38);}
        if(status==PvActionState.Loading){top=Color.FromArgb(89,119,147);bottom=Color.FromArgb(62,87,112);}
        else if(!active){top=Color.FromArgb(179,181,184);bottom=Color.FromArgb(151,154,158);}
        if(hovered&&active){top=Color.FromArgb(88,144,111);bottom=Color.FromArgb(51,102,73);}
        if(down){top=Color.FromArgb(32,67,47);bottom=Color.FromArgb(57,105,76);}
        using(var fill=new LinearGradientBrush(button,top,bottom,LinearGradientMode.Vertical))graphics.FillRectangle(fill,button);
        using(var border=new Pen(down?Color.FromArgb(25,50,35):Color.FromArgb(47,53,59)))graphics.DrawRectangle(border,button.X,button.Y,button.Width,button.Height);
        if(!down)using(var highlight=new Pen(Color.FromArgb(85,255,255,255)))graphics.DrawLine(highlight,button.Left+1,button.Top+1,button.Right-1,button.Top+1);
        var text=button;text.Inflate(-6,-2);if(down)text.Offset(0,1);
        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
        using(var ink=new SolidBrush(active||status==PvActionState.Loading?Color.White:Color.FromArgb(58,61,64)))
            graphics.DrawString(label(),GH_FontServer.Standard,ink,text,format);
    }
    public override bool IsTooltipRegion(PointF point)=>button.Contains(point)||base.IsTooltipRegion(point);
    public override void SetupTooltip(PointF point,GH_TooltipDisplayEventArgs e) {
        if(!button.Contains(point)){base.SetupTooltip(point,e);return;}
        e.Title=label();e.Text=tooltip?.Invoke()??("Click to "+label().TrimEnd('…','.'));e.Description=Owner.Locked?"Unlock the component to use this button.":"";
    }
    public override GH_ObjectResponse RespondToMouseDown(GH_Canvas canvas,GH_CanvasMouseEvent e) {
        if(e.Button!=MouseButtons.Left||!button.Contains(e.CanvasLocation))return base.RespondToMouseDown(canvas,e);
        if(!CanClick||e.Clicks>1)return GH_ObjectResponse.Handled;
        pressed=true;hovered=true;canvas.Invalidate();return GH_ObjectResponse.Capture;
    }
    public override GH_ObjectResponse RespondToMouseMove(GH_Canvas canvas,GH_CanvasMouseEvent e) {
        if(UpdateHover(e.CanvasLocation))canvas.Invalidate();
        return pressed?GH_ObjectResponse.Handled:base.RespondToMouseMove(canvas,e);
    }
    public override GH_ObjectResponse RespondToMouseUp(GH_Canvas canvas,GH_CanvasMouseEvent e) {
        if(!pressed)return base.RespondToMouseUp(canvas,e);
        bool execute=e.Button==MouseButtons.Left&&button.Contains(e.CanvasLocation)&&CanClick;
        pressed=false;UpdateHover(e.CanvasLocation);canvas.Invalidate();
        if(execute)action(canvas,e.ControlLocation);
        return GH_ObjectResponse.Release;
    }
    public override GH_ObjectResponse RespondToMouseDoubleClick(GH_Canvas canvas,GH_CanvasMouseEvent e)=>button.Contains(e.CanvasLocation)?GH_ObjectResponse.Handled:base.RespondToMouseDoubleClick(canvas,e);
}
}
