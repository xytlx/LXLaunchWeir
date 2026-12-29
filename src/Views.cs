using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace Weir
{
    public sealed partial class Workspace
    {
        Button Toggle()
        {
            return Btn("paths",L(paths?"hide":"details"),()=>{paths=!paths; Render(true);},"","\uE8B7");
        }
        static TextBlock Source(string source,bool full)
        {
            var path=Text(full?source:Path.GetFileName(source),13,Secondary);
            path.Margin=new Thickness(0,5,0,0);
            path.ToolTip=source;
            AutomationProperties.SetName(path,source);
            return path;
        }
        DockPanel Line(BitmapSource image)
        {
            var row=new DockPanel();
            var icon=AppIcon(image,32);
            icon.Margin=new Thickness(0,0,14,0);
            Place(row,icon,Dock.Left);
            PanelAt("Items").Children.Add(Rule(row));
            return row;
        }
        void Edit()
        {
            Heading("list","edit",Btn("choose",L("more"),Choose,"border","\uE710"));
            var options=new DockPanel {LastChildFill=false};
            Place(options,Text(L("count",batch.Count),14,Teal,true),Dock.Left);
            Place(options,Btn("clear",L("clear"),()=>{ batch.Clear(); rejected.Clear(); Go("add"); }),Dock.Right);
            Place(options,Toggle(),Dock.Right);
            PanelAt("Heading").Children.Add(Rule(options));
            foreach(var d in batch)
            {
                var row=Line(d.Image);
                var remove=Btn("remove",L("remove"),()=>{batch.Remove(d); rejected.Remove(d); Speak(""); Render(true);},"only","\uE711");
                remove.ToolTip=L("remove"); remove.Padding=new Thickness(10);
                AutomationProperties.SetName(remove,L("remove")+" "+Path.GetFileName(d.Path));
                Place(row,remove,Dock.Right);
                var badge=badges[d]=Text("",13,Teal,true);
                badge.Margin=new Thickness(10,0,4,0); Place(row,badge,Dock.Right);
                var column=new StackPanel();
                var field=fields[d]=new TextBox {Text=d.Name,MaxLength=96,MinHeight=34};
                AutomationProperties.SetName(field,L("rename")+" "+Path.GetFileName(d.Path));
                field.TextChanged+=(s,e)=>{ d.Name=field.Text; Validate(); Preview(); };
                column.Children.Add(field); column.Children.Add(Source(d.Path,paths));
                row.Children.Add(column);
            }
            review=Btn("review",L("review"),()=>Go("review"),"primary","\uE72A");
            summary=Text("",13); summary.Margin=new Thickness(0,0,14,0);
            var commands=new DockPanel { Margin=new Thickness(0,15,0,0)};
            Place(commands,review,Dock.Right);
            commands.Children.Add(summary);
            PanelAt("Commands").Children.Add(commands);
            Validate();
        }
        void Validate()
        {
            var groups=batch.GroupBy(d=>d.Name,StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.OrdinalIgnoreCase);
            bool ok=batch.Count>0;
            foreach(var d in batch)
            {
                string error=rejected.Contains(d)?"retry":!Library.ValidName(d.Name)?"invalid":
                    groups[d.Name]>1?"duplicate":!db.Free(d.Name)?"used":null;
                var badge=badges[d];
                badge.Text=L(error??"ready");
                badge.Tag=error; badge.Foreground=Paint(error==null?Teal:Rust);
                AutomationProperties.SetHelpText(fields[d],badge.Text);
                if(error!=null) ok=false;
            }
            review.IsEnabled=ok;
            summary.Foreground=Paint(ok?Secondary:Rust);
            summary.Text=L(ok?"pathHint":"fix");
        }
        void ConfirmRow(string name,string path,BitmapSource image)
        {
            var row=Line(image);
            var body=new StackPanel();
            body.Children.Add(Text(name+".lnk",16,Ink,true));
            body.Children.Add(Source(path,true));
            row.Children.Add(body);
        }
        void Confirmation()
        {
            bool undo=page=="undo";
            Heading(undo?"undoTitle":"confirmTitle",undo?"undoText":"confirmHelp");
            PanelAt("Heading").Children.Add(Rule(Text(L("scopeHint"),14,Teal,true)));
            if(undo) ConfirmRow(removing.Name,removing.Target,removing.Image);
            else foreach(var d in batch) ConfirmRow(d.Name,d.Path,d.Image);
            var controls=Row(); controls.HorizontalAlignment=HorizontalAlignment.Right;
            var cancel=Btn("cancel",L("cancel"),GoBack,"border");
            cancel.Margin=new Thickness(0,0,12,0);
            controls.Children.Add(cancel);
            controls.Children.Add(Btn("confirm",L(undo?"delete":"confirm"),()=>{if(undo) Undo(); else Create();},undo?"danger":"primary"));
            controls.Margin=new Thickness(0,16,0,0);
            PanelAt("Commands").Children.Add(controls);
        }
        void History()
        {
            Heading("history","manage",Btn("check",L("check"),()=>Check(true),"border","\uE72C"));
            if(history.Count==0)
            {
                var empty=PanelAt("Empty");
                empty.Children.Add(Center(L("none"),21,Ink,true));
                var text=Center(L("noneHelp"),15,Secondary);
                text.Margin=new Thickness(0,10,0,18); text.MaxWidth=340;
                empty.Children.Add(text);
                var add=Btn("new",L("add"),()=>Go("add"),"primary","\uE710");
                add.HorizontalAlignment=HorizontalAlignment.Center; empty.Children.Add(add);
                return;
            }
            foreach(var r in history)
            {
                var row=Line(r.Image);
                if(r.Health=="ok" || r.Health=="lost")
                {
                    var undo=Btn("undo",L("undo"),()=>{removing=r;Go("undo");},"","\uE7A7");
                    AutomationProperties.SetName(undo,L("undo")+" "+r.Name);
                    Place(row,undo,Dock.Right);
                }
                var state=Frame(Text(L(r.Health),12,r.Health=="ok"?Teal:Rust,true),
                    r.Health=="ok"?"#DCF3EC":"#E9EFFD",7,9,5);
                state.Margin=new Thickness(8,0,6,0); Place(row,state,Dock.Right);
                var text=new StackPanel();
                text.Children.Add(Text(r.Name,16,Ink,true));
                text.Children.Add(Source(r.Target,paths));
                row.Children.Add(text);
            }
            var bottom=new DockPanel {LastChildFill=false,Margin=new Thickness(0,14,0,0)};
            Place(bottom,Toggle(),Dock.Left);
            Place(bottom,Btn("export",L("export"),Export,"border","\uE74E"),Dock.Right);
            PanelAt("Commands").Children.Add(bottom);
        }
        void Help()
        {
            var area=PanelAt("Items");
            PanelAt("Heading").Children.Add(Text(L("info"),26,Ink,true));
            for(int i=1;i<=3;i++)
            {
                var title=Text(L("section"+i),17,Teal,true);
                title.Margin=new Thickness(0,20,0,7); area.Children.Add(title);
                var text=Text(L("p"+i),15,Secondary); text.LineHeight=23;
                area.Children.Add(text);
            }
            var back=Btn("back",L("back"),GoBack,"border","\uE72B");
            back.Margin=new Thickness(0,12,0,0); back.HorizontalAlignment=HorizontalAlignment.Left;
            PanelAt("Commands").Children.Add(back);
        }
    }
}
