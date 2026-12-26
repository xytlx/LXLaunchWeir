using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Weir
{
    public sealed partial class Workspace
    {
        static Brush Paint(string hex)
        {
            var brush=(Brush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze(); return brush;
        }
        static TextBlock Text(string value,double size=14,string color=Ink,bool bold=false)
        {
            return new TextBlock { Text=value, FontSize=size, TextWrapping=TextWrapping.Wrap,
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                Foreground=Paint(color),VerticalAlignment=VerticalAlignment.Center };
        }
        static TextBlock Center(string value,double size,string color,bool bold=false)
        {
            var t=Text(value,size,color,bold); t.TextAlignment=TextAlignment.Center;
            t.HorizontalAlignment=HorizontalAlignment.Center; return t;
        }
        static StackPanel Row() { return new StackPanel {Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center}; }
        static void Place(DockPanel parent,UIElement control,Dock edge)
        {
            DockPanel.SetDock(control,edge); parent.Children.Add(control);
        }
        static Border Frame(UIElement content,string fill,double radius,double x,double y)
        {
            return new Border { Background=Paint(fill),CornerRadius=new CornerRadius(radius),
                Padding=new Thickness(x,y,x,y),Child=content,VerticalAlignment=VerticalAlignment.Center };
        }
        static Border Rule(UIElement child)
        {
            return new Border { Child=child,BorderBrush=Paint("#D7E4EC"),BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(0,9,0,9) };
        }
        static FrameworkElement Glyph(string code,double size,string color)
        {
            var glyph=Text(code,size,color);
            glyph.FontFamily=new FontFamily("Segoe MDL2 Assets");
            glyph.TextWrapping=TextWrapping.NoWrap;
            return glyph;
        }
        Button Btn(string tag,string label,Action action,string style="",string icon="")
        {
            bool primary=style=="primary", active=style=="active", danger=style=="danger";
            string fg=primary || danger?"#FFFFFF":active?Teal:"#25485D";
            var b=new Button {Tag=tag, Foreground=Paint(fg),VerticalAlignment=VerticalAlignment.Center};
            if(primary || danger)
            {
                b.Background=Paint(primary?"#006E68":"#A3371D");
                b.Padding=new Thickness(18,11,18,11);
            }
            if(active) b.Background=Paint("#D8F3EF");
            if(style=="border")
            {
                b.Background=Paint("#FFFFFF"); b.BorderBrush=Paint("#C4D6DF");
            }
            var contents=Row();
            if(icon!="")
            {
                var glyph=Glyph(icon,16,fg);
                if(style!="only") glyph.Margin=new Thickness(0,0,8,0);
                contents.Children.Add(glyph);
            }
            if(style!="only") contents.Children.Add(Text(label,14,fg,true));
            b.Content=contents;
            AutomationProperties.SetName(b,label);
            b.Click+=(s,e)=>{ if(!Busy) try { action(); } catch { Note("err",true); } };
            return b;
        }
        static Border Flag(string message,bool problem)
        {
            var bar=new DockPanel();
            var icon=Glyph(problem?"\uE7BA":"\uE73E",16,problem?Rust:Teal);
            icon.Margin=new Thickness(0,0,10,0);
            Place(bar,icon,Dock.Left); bar.Children.Add(Text(message,14,problem?Rust:Teal,true));
            var flag=Frame(bar,problem?"#FFF0DE":"#DAF5EA",9,14,11);
            flag.Margin=new Thickness(0,0,0,12); flag.HorizontalAlignment=HorizontalAlignment.Stretch;
            AutomationProperties.SetName(flag,message);
            AutomationProperties.SetLiveSetting(flag,AutomationLiveSetting.Polite);
            return flag;
        }
        static FrameworkElement AppIcon(BitmapSource image,int size)
        {
            if(image==null) return Frame(Glyph("\uECAA",size*0.6,Teal),"#D9F2F1",7,6,6);
            var icon=new Image {Source=image,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
            RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
            return icon;
        }
        static System.Windows.Shapes.Path Shape(string data,string color)
        {
            return new System.Windows.Shapes.Path {Data=Geometry.Parse(data),Fill=Paint(color)};
        }
        void Navigation()
        {
            var tabs=PanelAt("Tabs"); var tools=PanelAt("Tools");
            tabs.Children.Add(Btn("add",L("add"),()=>Go("add"),!Managed?"active":""));
            tabs.Children.Add(Btn("history",L("history"),()=>Check(false),Managed?"active":""));
            tools.Children.Add(Btn("help",L(page=="help"?"back":"help"),()=>{if(page=="help") GoBack(); else Go("help");},"","\uE897"));
            var languages=Row();
            foreach(string lang in new[]{"en","zh-CN"})
            {
                var b=Btn(lang,lang=="en"?"English":"简体中文",()=>Switch(lang),db.Language==lang?"active":"");
                b.Padding=new Thickness(11,6,11,6);
                b.MinHeight=34;
                if(db.Language==lang) { b.Background=Paint("#FFFFFF"); b.BorderBrush=Paint("#D3E2EB"); }
                AutomationProperties.SetItemStatus(b,db.Language==lang?"✓":"");
                languages.Children.Add(b);
            }
            var outer=Frame(languages,"#EBF1F6",11,3,3);
            outer.Margin=new Thickness(10,0,0,0); tools.Children.Add(outer);
            var foot=Get<DockPanel>("Foot");
            var guard=Glyph("\uEA18",16,Teal); guard.Margin=new Thickness(0,0,9,0);
            Place(foot,guard,Dock.Left);
            Place(foot,Text(L(Managed?"unavailable":"safe"),13,Secondary),Dock.Left);
            Place(foot,Text("LXLaunchWeir   /   0.1.0",12,Secondary,true),Dock.Right);
        }
        void Heading(string title,string lead,Button action=null)
        {
            var header=PanelAt("Heading");
            var dock=new DockPanel();
            if(action!=null) Place(dock,action,Dock.Right);
            dock.Children.Add(Text(L(title),26,Ink,true));
            header.Children.Add(dock);
            var sub=Text(L(lead),14,Secondary); sub.Margin=new Thickness(0,7,0,15);
            header.Children.Add(sub);
        }
        void Welcome()
        {
            var center=PanelAt("Empty");
            var art=new Canvas {Width=118,Height=100,HorizontalAlignment=HorizontalAlignment.Center};
            art.Children.Add(Shape("M15 26 Q15 19 23 19 H48 L57 28 H94 Q101 28 101 36 V77 H15Z","#135776"));
            art.Children.Add(Shape("M24 32 L76 11 Q82 9 84 15 L96 48 H24Z","#8ADFD3"));
            art.Children.Add(Shape("M25 36 H91 V69 H25Z","#F1FFFD"));
            var folder=Shape("M9 49 Q8 41 16 41 H100 Q108 41 106 50 L98 79 Q97 85 88 85 H26 Q19 85 18 78Z","#109999");
            folder.Fill=new LinearGradientBrush(Color.FromRgb(52,210,183),Color.FromRgb(0,120,147),50);
            art.Children.Add(folder);
            art.Children.Add(Shape("M27 57 H60 V61 H27Z M27 66 H49 V70 H27Z","#DAFFF9"));
            art.Children.Add(Shape("M89 57 A20 20 0 1 1 88.9 57Z","#FAFCFE"));
            art.Children.Add(Shape("M89 60 A17 17 0 1 1 88.9 60Z","#063E62"));
            art.Children.Add(Shape("M87 68 H91 V75 H98 V79 H91 V86 H87 V79 H80 V75 H87Z","#FFFFFF"));
            center.Children.Add(art);
            var headline=Center(L("title"),31,Ink,true); headline.Margin=new Thickness(0,20,0,10);
            center.Children.Add(headline);
            var guide=Center(L("lead"),16,Secondary); guide.MaxWidth=385; guide.LineHeight=25;
            center.Children.Add(guide);
            var pick=Btn("choose",L("choose"),Choose,"primary","\uE710");
            pick.HorizontalAlignment=HorizontalAlignment.Center; pick.Margin=new Thickness(0,26,0,0);
            pick.MinHeight=49; pick.MinWidth=191;
            center.Children.Add(pick);
        }
        void Preview()
        {
            var top=Get<DockPanel>("PreviewTop"); top.Children.Clear();
            Place(top,Text(L("destination"),20,Ink,true),Dock.Left);
            Place(top,Frame(Text(L(Managed?"saved":"preview"),12,Teal,true),"#BCF0E5",12,10,5),Dock.Right);
            var rows=PanelAt("MenuRows"); rows.Children.Clear();
            var blank=PanelAt("MenuBlank"); blank.Children.Clear();
            var bottom=PanelAt("PreviewBottom"); bottom.Children.Clear();
            var note=Row();
            var person=Glyph("\uE77B",16,Ink); person.Margin=new Thickness(0,0,10,0);
            note.Children.Add(person); note.Children.Add(Text(L("scope"),14,Ink,true));
            bottom.Children.Add(note);
            var caption=Text(L("destinationNote"),13,"#2C5064"); caption.Margin=new Thickness(0,5,0,0);
            bottom.Children.Add(caption);
            if(Managed)
            {
                foreach(var r in history.Where(x=>x.Health=="ok" || x.Health=="lost"))
                    MenuItem(rows,r.Name,r.Image,r.Health=="lost"?"lost":null);
            }
            else foreach(var d in batch.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase))
            {
                if(page!="add" || (badges.ContainsKey(d) && badges[d].Tag==null)) MenuItem(rows,d.Name,d.Image,null);
            }
            if(rows.Children.Count>0) return;
            var stack=new Canvas {Width=160,Height=135,HorizontalAlignment=HorizontalAlignment.Center};
            stack.Children.Add(Shape("M9 92 L80 57 151 92 80 127Z","#5720749B"));
            stack.Children.Add(Shape("M9 76 L80 41 151 76 V84 L80 119 9 84Z","#0B78A0"));
            stack.Children.Add(Shape("M9 73 L80 38 151 73 80 108Z","#38C6CE"));
            stack.Children.Add(Shape("M9 55 L80 20 151 55 V63 L80 98 9 63Z","#079C94"));
            stack.Children.Add(Shape("M9 55 L80 20 151 55 80 90Z","#68E3CC"));
            stack.Children.Add(Shape("M9 38 L80 3 151 38 V46 L80 81 9 46Z","#9DEFE1"));
            stack.Children.Add(Shape("M9 38 L80 3 151 38 80 73Z","#F1FFFC"));
            stack.Children.Add(Shape("M48 44 L81 28 69 23 110 20 114 40 101 35 68 52Z","#12627D"));
            blank.Children.Add(stack);
            var msg=Center(L(Managed?"empty":batch.Count==0?"blank":"noReady"),16,Ink,true);
            msg.Margin=new Thickness(0,18,0,6); blank.Children.Add(msg);
            if(!Managed && batch.Count==0) blank.Children.Add(Center(L("hint"),13,"#294D60"));
        }
        static void MenuItem(StackPanel area,string name,BitmapSource image,string missing)
        {
            var row=new DockPanel();
            var icon=AppIcon(image,32); icon.Margin=new Thickness(0,0,14,0); Place(row,icon,Dock.Left);
            if(missing!=null) Place(row,Glyph("\uE7BA",17,Rust),Dock.Right);
            row.Children.Add(Text(name,15,Ink,true));
            var item=Frame(row,"#B3FFFFFF",12,15,12); item.Margin=new Thickness(0,0,0,8);
            area.Children.Add(item);
        }
    }
}
