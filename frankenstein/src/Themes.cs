using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace FrankensteinTI
{
    internal sealed class Palette
    {
        public string Name, Font;public int SmallRadius,MediumRadius,LargeRadius;
        public Color Bg, Surface, Border, Text, Muted, Accent, Amber, Sidebar, Selected, Hover;
        public Palette(string name,string font,params string[] colors)
        { Name=name;Font=font;Bg=C(colors[0]);Surface=C(colors[1]);Border=C(colors[2]);Text=C(colors[3]);Muted=C(colors[4]);Accent=C(colors[5]);Amber=C(colors[6]);Sidebar=C(colors[7]);Selected=C(colors[8]);Hover=C(colors[9]);
          if(name=="Minecraft"){SmallRadius=0;MediumRadius=0;LargeRadius=0;}else if(name=="Gamer"){SmallRadius=12;MediumRadius=18;LargeRadius=24;}else if(name=="Tecnologia"){SmallRadius=5;MediumRadius=8;LargeRadius=12;}else if(name=="Claro"){SmallRadius=10;MediumRadius=15;LargeRadius=20;}else{SmallRadius=8;MediumRadius=13;LargeRadius=18;} }
        static Color C(string hex){return ColorTranslator.FromHtml(hex);}
    }
    internal static partial class Style
    {
        public static readonly Palette[] Themes={
            new Palette("Frankenstein","Segoe UI","#0A1015","#141E26","#2C3E48","#F1F7F5","#9CB0B8","#69F0B0","#F2C66D","#080E12","#19382F","#1B2A32"),
            new Palette("Minecraft","Consolas","#151B11","#252D1D","#65744A","#F4F1D8","#C0C5A2","#8DD650","#F0C75E","#0E140C","#35482A","#2D3A24"),
            new Palette("Gamer","Segoe UI","#0B0714","#191126","#493267","#F8F4FF","#B9A8D3","#A875FF","#FF5CA8","#08050E","#382252","#27183A"),
            new Palette("Tecnologia","Segoe UI","#05141B","#0B2530","#236078","#ECFAFF","#94BFCC","#42DDF5","#F2C45C","#071B23","#123E4D","#10313D"),
            new Palette("Claro","Segoe UI","#F3F6F5","#FFFFFF","#C6D1CE","#142721","#536961","#007A59","#9A6500","#E7EEEC","#D3E8E0","#EAF1EF")
        };
        public static Palette Current=Themes[0];
        public static Color Sidebar {get{return Current.Sidebar;}}
        public static Color Selected {get{return Current.Selected;}}
        public static Color Hover {get{return Current.Hover;}}
        public static string FontName {get{return Current.Font;}}
        public static string PreferencesPath {get{return Path.Combine(Distribution.DataRoot,"interface.json");}}
        public static void LoadTheme()
        {
            string name="Frankenstein";
            try { if(File.Exists(PreferencesPath)) { var p=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(PreferencesPath)); if(p.ContainsKey("Theme"))name=p["Theme"]; } } catch {}
            foreach(Palette p in Themes)if(p.Name==name){Set(p);return;}
            Set(Themes[0]);
        }
        public static void SaveTheme(Palette palette)
        {
            Directory.CreateDirectory(Distribution.DataRoot);
            string temp=PreferencesPath+".tmp";File.WriteAllText(temp,new JavaScriptSerializer().Serialize(new Dictionary<string,string>{{"Theme",palette.Name}}));
            if(File.Exists(PreferencesPath))File.Replace(temp,PreferencesPath,null);else File.Move(temp,PreferencesPath);
        }
        static void Set(Palette p){Current=p;Bg=p.Bg;Surface=p.Surface;Border=p.Border;Text=p.Text;Muted=p.Muted;Mint=p.Accent;Amber=p.Amber;}
        public static void ApplyTheme(Control root,Palette palette)
        {
            Palette before=Current;Set(palette);ApplyControl(root,before,palette);root.Invalidate(true);
        }
        static Color Translate(Color c,Palette a,Palette b)
        {
            Color[] from={a.Bg,a.Surface,a.Border,a.Text,a.Muted,a.Accent,a.Amber,a.Sidebar,a.Selected,a.Hover};
            Color[] to={b.Bg,b.Surface,b.Border,b.Text,b.Muted,b.Accent,b.Amber,b.Sidebar,b.Selected,b.Hover};
            for(int i=0;i<from.Length;i++)if(c.ToArgb()==from[i].ToArgb())return to[i];return c;
        }
        static void ApplyControl(Control c,Palette before,Palette after)
        {
            c.BackColor=Translate(c.BackColor,before,after);c.ForeColor=Translate(c.ForeColor,before,after);
            if(c.Font.FontFamily.Name==before.Font)c.Font=new Font(after.Font,c.Font.Size,c.Font.Style);
            Button button=c as Button;if(button!=null){button.FlatAppearance.BorderColor=after.Border;button.FlatAppearance.MouseOverBackColor=button.BackColor==after.Accent?after.Accent:after.Hover;}
            if(button!=null)VisualShape.Round(button,after.SmallRadius);
            if(c is SurfacePanel || c is Atmosphere || c is WorkspaceTabs || c is DataGridView)VisualShape.Round(c,after.LargeRadius);
            DataGridView grid=c as DataGridView;if(grid!=null){grid.BackgroundColor=after.Bg;grid.GridColor=after.Border;grid.DefaultCellStyle.BackColor=after.Surface;grid.DefaultCellStyle.ForeColor=after.Text;grid.DefaultCellStyle.SelectionBackColor=after.Selected;grid.DefaultCellStyle.SelectionForeColor=after.Text;grid.ColumnHeadersDefaultCellStyle.BackColor=after.Surface;grid.ColumnHeadersDefaultCellStyle.ForeColor=after.Accent;}
            foreach(Control child in c.Controls)ApplyControl(child,before,after);
        }
    }
}
