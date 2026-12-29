using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly:AssemblyTitle("LXLaunchWeir")]
[assembly:AssemblyCompany("xytlx")]
[assembly:AssemblyProduct("LXLaunchWeir")]
[assembly:AssemblyCopyright("Copyright (c) 2026 xytlx")]
[assembly:AssemblyVersion("0.1.1.0")]
[assembly:AssemblyFileVersion("0.1.1.0")]
[assembly:AssemblyInformationalVersion("0.1.1")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Weir
{
    public sealed partial class Workspace : Window
    {
        readonly Library db;
        readonly Func<string[]> choose;
        readonly Func<string> save;
        readonly Grid root;
        readonly Dictionary<string,Dictionary<string,string>> strings;
        readonly List<Draft> batch=new List<Draft>();
        readonly HashSet<Draft> rejected=new HashSet<Draft>();
        readonly List<Receipt> history=new List<Receipt>();
        readonly Dictionary<Draft,TextBlock> badges=new Dictionary<Draft,TextBlock>();
        readonly Dictionary<Draft,TextBox> fields=new Dictionary<Draft,TextBox>();
        Receipt removing;
        Button review;
        TextBlock summary;
        string page="add", previous="add", notice="";
        object[] noticeArgs;
        bool warn, paths, prefFailed;
        public bool Busy {get;private set;}
        bool Managed {get { return page=="history" || page=="undo" || (page=="help" && previous=="history"); } }
        const string Ink="#112D42", Secondary="#465F72", Teal="#00685F", Rust="#1A51C0";

        [STAThread]
        static void Main()
        {
            var app=new Application();
            var menu=Environment.GetFolderPath(Environment.SpecialFolder.Programs,Environment.SpecialFolderOption.DoNotVerify);
            var storage=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify);
            var library=new Library(menu,Path.Combine(storage,"LXLaunchWeir"),
                b=>ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser),
                b=>ProtectedData.Unprotect(b,null,DataProtectionScope.CurrentUser));
            app.Run(new Workspace(library,null,null));
        }

        static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
        T Get<T>(string name) where T:FrameworkElement { return (T)root.FindName(name); }
        StackPanel PanelAt(string name) { return Get<StackPanel>(name); }
        string L(string key,params object[] args)
        {
            string text=strings[db.Language][key];
            return args==null || args.Length==0 ? text : String.Format(text,args);
        }

        public Workspace(Library library,Func<string[]> picker,Func<string> exporter)
        {
            db=library;
            choose=picker??Pick;
            save=exporter??Destination;
            using(var r=new StreamReader(Resource("messages.json")))
                strings=new JavaScriptSerializer().Deserialize<Dictionary<string,Dictionary<string,string>>>(r.ReadToEnd());
            using(var xaml=Resource("Shell.xaml")) Content=root=(Grid)XamlReader.Load(xaml);
            using(var ico=Resource("Weir.ico"))
                Icon=Get<Image>("Brand").Source=BitmapDecoder.Create(ico,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames.Last();
            Width=1080; Height=720; MinWidth=900; MinHeight=590;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            for(int i=0;i<17;i++)
            {
                var curve=new System.Windows.Shapes.Path {
                    Data=Geometry.Parse("M-30 538 C98 390 320 710 520 379"),
                    Stroke=Paint("#72A5FFEE"),StrokeThickness=0.9, Margin=new Thickness(0,i*6,0,0) };
                Get<Canvas>("Lines").Children.Add(curve);
            }
            Closing+=(s,e)=>{ if(Busy) e.Cancel=true; };
            PreviewKeyDown+=(s,e)=>{
                if(Busy) { e.Handled=true; return; }
                if(e.Key==Key.Escape && (page=="help" || page=="review" || page=="undo")) { GoBack(); e.Handled=true; }
            };
            Render();
        }
        string[] Pick()
        {
            var dlg=new OpenFileDialog { Title=L("choose"),Filter=L("picked")+" (*.exe)|*.exe",
                CheckFileExists=true, Multiselect=true, DereferenceLinks=false, RestoreDirectory=true };
            return dlg.ShowDialog(this)==true?dlg.FileNames:new string[0];
        }
        string Destination()
        {
            var dlg=new SaveFileDialog { Title=L("export"),Filter=L("txt")+" (*.txt)|*.txt",
                DefaultExt=".txt",FileName="LXLaunchWeir-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",
                DereferenceLinks=false,RestoreDirectory=true,OverwritePrompt=false };
            return dlg.ShowDialog(this)==true?dlg.FileName:null;
        }
        void Speak(string key,bool error=false,params object[] args)
        {
            notice=key; noticeArgs=args; warn=error;
        }
        void Note(string key,bool error)
        {
            Speak(key,error); DrawNotice();
        }
        void DrawNotice()
        {
            var area=PanelAt("Notice"); area.Children.Clear();
            if(notice!="") area.Children.Add(Flag(L(notice,noticeArgs),warn));
            if(prefFailed) area.Children.Add(Flag(L("storage"),true));
            if(db.ReadError && Managed) area.Children.Add(Flag(L("problem"),true));
        }
        void Switch(string lang)
        {
            int[] caret=fields.Values.Select(x=>x.CaretIndex).ToArray();
            prefFailed=!db.SetLanguage(lang);
            Render(true);
            int i=0;
            foreach(var field in fields.Values) if(i<caret.Length) field.CaretIndex=caret[i++];
        }
        void Go(string dest)
        {
            if(page=="help") { page=previous; }
            if(dest=="help") previous=page;
            page=dest;
            Speak("");
            Render();
        }
        void GoBack() { Go(page=="help"?previous:Managed?"history":"add"); }
        void Work(string caption,Action task,Action done)
        {
            if(Busy) return;
            Busy=true;
            Get<TextBlock>("Waiting").Text=L(caption);
            Get<Border>("Shade").Visibility=Visibility.Visible;
            Get<Grid>("Main").IsEnabled=PanelAt("Tabs").IsEnabled=PanelAt("Tools").IsEnabled=false;
            var t=new Thread(new ThreadStart(delegate {
                bool success=true;
                try { task(); } catch { success=false; }
                Dispatcher.BeginInvoke(new Action(delegate {
                    Busy=false;
                    Get<Border>("Shade").Visibility=Visibility.Collapsed;
                    Get<Grid>("Main").IsEnabled=PanelAt("Tabs").IsEnabled=PanelAt("Tools").IsEnabled=true;
                    if(success) done(); else Speak("err",true);
                    Render();
                }));
            }));
            t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        void Choose()
        {
            var pathsToAdd=choose();
            if(pathsToAdd==null || pathsToAdd.Length==0) return;
            var results=new List<Draft>();
            var seen=new HashSet<string>(batch.Select(d=>d.Path),StringComparer.OrdinalIgnoreCase);
            Work("busy",()=>{
                foreach(string file in pathsToAdd)
                    try { if(seen.Add(file)) results.Add(db.Inspect(file)); } catch { }
            },()=>{
                batch.AddRange(results);
                int skipped=pathsToAdd.Length-results.Count;
                if(skipped==0) Speak(""); else Speak("skipped",true,skipped);
            });
        }
        void Reload()
        {
            var list=db.Read();
            foreach(var r in list) r.Health=db.Status(r);
            history.Clear(); history.AddRange(list);
        }
        void Check(bool report)
        {
            Work("busy",Reload,()=>{
                page="history";
                if(report) Speak("checked",false,history.Count,history.Count(r=>r.Health!="ok"));
                else Speak("");
            });
        }
        void Create()
        {
            var good=new List<Draft>();
            Work("writing",()=>{
                foreach(var item in batch)
                    try { db.Create(item); good.Add(item); } catch { }
                Reload();
            },()=>{
                foreach(var item in good) batch.Remove(item);
                rejected.Clear();
                foreach(var item in batch) if(db.Free(item.Name)) rejected.Add(item);
                page=good.Count==0?"add":"history";
                paths=false;
                if(good.Count==0) Speak("blocked",true);
                else if(batch.Count>0) Speak("partial",true,good.Count,batch.Count);
                else Speak("created",false,good.Count);
            });
        }
        void Undo()
        {
            bool ok=true;
            Work("removing",()=>{
                try { db.Undo(removing); } catch { ok=false; }
                Reload();
            },()=>{
                page="history"; removing=null;
                Speak(ok?"removed":"failed",!ok);
            });
        }
        void Export()
        {
            string target=save();
            if(String.IsNullOrEmpty(target)) return;
            try
            {
                var report=new StringBuilder("LXLaunchWeir  |  "+L("report")+Environment.NewLine);
                foreach(var r in history) report.AppendLine(r.Name+"\t"+L(r.Health));
                Library.Report(target,report.ToString()); Note("savedReport",false);
            }
            catch { Note("saveError",true); }
        }
        void Render(bool keep=false)
        {
            var scroll=Get<ScrollViewer>("Scroll"); var right=Get<ScrollViewer>("MenuScroll");
            double leftOffset=keep?scroll.VerticalOffset:0, rightOffset=keep?right.VerticalOffset:0;
            Title="LXLaunchWeir  ·  "+L("destination");
            root.Language=XmlLanguage.GetLanguage(db.Language=="en"?"en-US":"zh-CN");
            foreach(string key in new[]{"Heading","Empty","Commands","Items","Tabs","Tools"}) PanelAt(key).Children.Clear();
            fields.Clear(); badges.Clear();
            Get<DockPanel>("Foot").Children.Clear();
            Navigation();
            DrawNotice();
            if(page=="help") Help();
            else if(page=="undo" || page=="review") Confirmation();
            else if(Managed) History();
            else if(batch.Count==0) Welcome();
            else Edit();
            Preview();
            scroll.ScrollToVerticalOffset(leftOffset); right.ScrollToVerticalOffset(rightOffset);
        }
    }
}
