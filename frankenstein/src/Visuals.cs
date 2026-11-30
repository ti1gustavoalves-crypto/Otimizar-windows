using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FrankensteinTI
{
    internal enum NavIcon { Home, Diagnose, Care, Programs, Tools, Service, Theme }

    internal static class VisualShape
    {
        internal static GraphicsPath Path(Rectangle bounds,int radius)
        {
            var path=new GraphicsPath();int r=Math.Max(0,Math.Min(radius,Math.Min(bounds.Width,bounds.Height)/2));
            if(r<2){path.AddRectangle(bounds);path.CloseFigure();return path;}
            int d=r*2;path.AddArc(bounds.Left,bounds.Top,d,d,180,90);path.AddArc(bounds.Right-d,bounds.Top,d,d,270,90);
            path.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);path.AddArc(bounds.Left,bounds.Bottom-d,d,d,90,90);path.CloseFigure();return path;
        }
        internal static void Round(Control control,int radius)
        {
            if(control.Width<2||control.Height<2)return;
            using(var path=Path(new Rectangle(0,0,control.Width,control.Height),radius)){var old=control.Region;control.Region=new Region(path);if(old!=null)old.Dispose();}
        }
    }

    internal sealed class SoftButton : Button
    {
        public SoftButton(){FlatStyle=FlatStyle.Flat;UseVisualStyleBackColor=false;Resize+=delegate{VisualShape.Round(this,Style.Current.SmallRadius);};}
        protected override void OnPaint(PaintEventArgs e){VisualShape.Round(this,Style.Current.SmallRadius);base.OnPaint(e);}
    }

    internal sealed class SurfacePanel : Panel
    {
        public int Radius=-1;
        public SurfacePanel(){DoubleBuffered=true;ResizeRedraw=true;Tag="surface";}
        protected override void OnResize(EventArgs e){base.OnResize(e);VisualShape.Round(this,Radius<0?Style.Current.LargeRadius:Radius);}
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);int radius=Radius<0?Style.Current.LargeRadius:Radius;
            using(var path=VisualShape.Path(new Rectangle(0,0,Math.Max(1,Width-1),Math.Max(1,Height-1)),radius))using(var pen=new Pen(Style.Border))e.Graphics.DrawPath(pen,path);
        }
    }

    internal sealed class ThemedProgressBar : Control
    {
        int value,minimum,maximum=100;ProgressBarStyle style;
        readonly Timer pulse=new Timer{Interval=35};int phase;
        public int Minimum{get{return minimum;}set{minimum=value;Invalidate();}}
        public int Maximum{get{return maximum;}set{maximum=Math.Max(minimum+1,value);Invalidate();}}
        public int Value{get{return value;}set{this.value=Math.Max(minimum,Math.Min(maximum,value));Invalidate();}}
        public ProgressBarStyle Style{get{return style;}set{style=value;pulse.Enabled=value==ProgressBarStyle.Marquee;Invalidate();}}
        public int MarqueeAnimationSpeed{get{return pulse.Interval;}set{pulse.Interval=Math.Max(15,value==0?35:value);}}
        public ThemedProgressBar(){DoubleBuffered=true;Height=12;pulse.Tick+=delegate{phase=(phase+7)%Math.Max(1,Width+80);Invalidate();};}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Rectangle r=new Rectangle(0,0,Math.Max(1,Width-1),Math.Max(1,Height-1));using(var path=VisualShape.Path(r,Height/2))using(var b=new SolidBrush(StyleUtil.Surface()))e.Graphics.FillPath(b,path);Rectangle fill;if(style==ProgressBarStyle.Marquee)fill=new Rectangle(phase-80,0,80,Height);else fill=new Rectangle(0,0,(int)(Width*((value-minimum)/(double)(maximum-minimum))),Height);using(var path=VisualShape.Path(fill,Height/2))using(var b=new SolidBrush(FrankensteinTI.Style.Mint))e.Graphics.FillPath(b,path);}
        static class StyleUtil{internal static Color Surface(){return FrankensteinTI.Style.Border;}}
    }

    internal sealed class SidebarButton : Button
    {
        public NavIcon IconKind;public bool Selected;
        bool hover;
        public SidebarButton(string text,NavIcon icon){Text=text;IconKind=icon;Height=48;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;Cursor=Cursors.Hand;TextAlign=ContentAlignment.MiddleLeft;Padding=new Padding(50,0,8,0);MouseEnter+=delegate{hover=true;Invalidate();};MouseLeave+=delegate{hover=false;Invalidate();};Resize+=delegate{VisualShape.Round(this,Style.Current.SmallRadius);};}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;Color back=Selected?Style.Selected:hover?Style.Hover:Style.Sidebar,ink=Selected?Style.Mint:Style.Muted;
            using(var b=new SolidBrush(back))g.FillRectangle(b,ClientRectangle);
            if(Selected)using(var b=new SolidBrush(Style.Mint))g.FillRectangle(b,0,10,3,Height-20);
            DrawIcon(g,new Rectangle(17,(Height-20)/2,20,20),IconKind,ink);
            TextRenderer.DrawText(g,Text,new Font(Style.FontName,9.5f,Selected?FontStyle.Bold:FontStyle.Regular),new Rectangle(49,0,Width-57,Height),ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            VisualShape.Round(this,Style.Current.SmallRadius);
        }
        static void DrawIcon(Graphics g,Rectangle r,NavIcon icon,Color color)
        {
            using(var p=new Pen(color,1.7f)){p.StartCap=p.EndCap=LineCap.Round;int l=r.Left,t=r.Top,w=r.Width,h=r.Height,cx=l+w/2,cy=t+h/2;
                if(icon==NavIcon.Home){g.DrawLines(p,new[]{new Point(l+2,cy),new Point(cx,t+2),new Point(l+w-2,cy)});g.DrawRectangle(p,l+5,cy-1,w-10,h/2);g.DrawLine(p,cx,cy+4,cx,t+h-1);}
                else if(icon==NavIcon.Diagnose){g.DrawEllipse(p,l+2,t+2,w-7,h-7);g.DrawLine(p,l+w-6,t+h-6,l+w-1,t+h-1);g.DrawLines(p,new[]{new Point(l+5,cy),new Point(l+8,cy),new Point(l+10,cy-4),new Point(l+13,cy+4),new Point(l+15,cy)});}
                else if(icon==NavIcon.Care){g.DrawLines(p,new[]{new Point(cx,t+1),new Point(l+w-2,t+5),new Point(l+w-3,cy+4),new Point(cx,t+h-1),new Point(l+3,cy+4),new Point(l+2,t+5),new Point(cx,t+1)});g.DrawLine(p,cx-4,cy,cx+4,cy);g.DrawLine(p,cx,cy-4,cx,cy+4);}
                else if(icon==NavIcon.Programs){for(int x=0;x<2;x++)for(int y=0;y<2;y++)g.DrawRectangle(p,l+2+x*10,t+2+y*10,7,7);}
                else if(icon==NavIcon.Tools){g.DrawLine(p,l+3,t+h-3,l+w-4,t+4);g.DrawEllipse(p,l+1,t+h-7,6,6);g.DrawArc(p,l+w-9,t,9,9,30,210);g.DrawLine(p,l+4,t+4,l+w-3,t+h-3);g.DrawRectangle(p,l+1,t+1,5,5);}
                else if(icon==NavIcon.Service){g.DrawEllipse(p,l+1,t+1,w-2,h-2);g.DrawLine(p,cx,cy,cx,t+5);g.DrawLine(p,cx,cy,l+w-5,cy+3);g.DrawArc(p,l-2,t+5,7,9,80,180);}
                else {g.DrawEllipse(p,l+1,t+2,w-2,h-4);g.DrawEllipse(p,l+5,t+6,2,2);g.DrawEllipse(p,l+10,t+4,2,2);g.DrawEllipse(p,l+14,t+8,2,2);g.DrawEllipse(p,l+9,t+13,2,2);g.DrawArc(p,l+12,t+12,7,7,85,190);}
            }
        }
    }

    internal static class NativeCorners
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
        internal static void Apply(Form form){try{int preference=2;DwmSetWindowAttribute(form.Handle,33,ref preference,4);}catch{}}
    }
}
