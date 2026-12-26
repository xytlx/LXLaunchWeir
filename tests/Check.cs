using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading;
using System.Globalization;
using Weir;

static class Check
{
    static string Root = Directory.GetCurrentDirectory();
    static string P(string path) { return Path.Combine(Root,path); }
    static string Programs=P("Menu"), State=P("Settings");
    static Workspace view;
    static int total;
    static void Expect(bool ok,string what)
    {
        if(!ok) throw new Exception("FAIL "+what);
        File.AppendAllText("result.log","PASS  "+what+Environment.NewLine); total++;
    }
    static void Block(Action work,string what)
    {
        try { work(); }
        catch { Expect(true,what); return; }
        Expect(false,what);
    }
    // The private test session uses no Windows profile keys.
    static byte[] Wrap(byte[] x) { return x.Reverse().ToArray(); }
    static Library NewStore() { return new Library(Programs,State,Wrap,Wrap); }
    static string Fixture(string folder,string source,string label)
    {
        string dir=P(folder);
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,label+".exe");
        File.Copy(P(source+".exe"),file);
        return file;
    }
    static void Engine()
    {
        Directory.CreateDirectory(Programs);
        var db=NewStore();
        string a=Fixture("Library","Leafpad","Editor");
        string b=Fixture("Tools","Lens","Editor");
        File.WriteAllText("junk.exe","not an application");
        foreach(string bad in new[]{P("junk.exe"),P("Alias\\Editor.exe"),P("Library"),P("Sample.cs"),@"\\server\share\app.exe",@"\\?\C:\app.exe",a+":note.exe",P("Library\\..\\Leafpad.exe")})
            Block(()=>db.Inspect(bad),"reject unsafe source "+Path.GetFileName(bad));
        foreach(string bad in new[]{"","..","con","LPT1.a"," .","bad/dir","wrong.","x:y","name.lnk","a\u202eb"})
            Expect(!Library.ValidName(bad),"invalid shortcut name");
        var one=db.Inspect(a); var two=db.Inspect(b);
        Expect(one.Image!=null && one.Name=="Editor" && one.Path==a,"original icon, name and path");
        var rgba=new FormatConvertedBitmap(one.Image,PixelFormats.Bgra32,null,0);
        var corner=new byte[4];
        rgba.CopyPixels(new Int32Rect(0,0,1,1),corner,4,0);
        Expect(corner[3]==0,"transparent fixture icon corners");
        string slot=Path.Combine(Programs,"Editor.lnk");
        File.WriteAllText(slot,"existing");
        Block(()=>db.Create(one),"protect existing shortcut");
        Expect(File.ReadAllText(slot)=="existing","old shortcut intact");
        one.Name="Editor A"; two.Name="Editor B";
        var rec=db.Create(one);
        var twin=db.Create(two);
        string link=Path.Combine(Programs,"Editor A.lnk");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic check=shell.CreateShortcut(link);
        Expect(check.TargetPath==a && check.WorkingDirectory==Path.GetDirectoryName(a) && check.Arguments=="","independent Shell Link readback");
        Marshal.FinalReleaseComObject(check); Marshal.FinalReleaseComObject(shell);
        db=NewStore();
        Expect(db.Read().Count==2 && db.Status(rec)=="ok","persistent ownership records");
        Directory.Move(P("Tools"),P("Moved"));
        Expect(db.Status(twin)=="lost","moved directory");
        string drive=Enumerable.Range(68,23).Select(i=>((char)i)+@":\").First(d=>!Environment.GetLogicalDrives().Contains(d));
        Expect(!db.Present(drive+@"Tools\Editor.exe"),"unmounted drive");
        db.Undo(twin);
        Expect(File.Exists(P("Moved\\Editor.exe")) && !File.Exists(Path.Combine(Programs,"Editor B.lnk")),"safe undo of broken link");
        byte[] original=File.ReadAllBytes(link);
        File.AppendAllText(link,"changed");
        Block(()=>db.Undo(rec),"modified link retained");
        Expect(db.Status(rec)=="changed","modified status");
        File.Move(link,link+".saved");
        File.WriteAllBytes(link,original);
        Block(()=>db.Undo(rec),"byte-identical replacement retained");
        Expect(File.Exists(link),"replacement still present");
        var marked=db.Create(db.Inspect(P("Leafpad.exe")));
        string markedPath=P("Menu\\Leafpad.lnk");
        File.SetAttributes(markedPath,File.GetAttributes(markedPath)|FileAttributes.Hidden);
        Block(()=>db.Undo(marked),"attribute change protects shortcut");
        Expect(db.Status(marked)=="changed","attribute change visible");
        File.SetAttributes(markedPath,File.GetAttributes(markedPath)&~FileAttributes.Hidden);
        db.Undo(marked);
        var late=db.Inspect(a); late.Name="Delayed";
        File.AppendAllText(a,"v2");
        Block(()=>db.Create(late),"target changed since preview");
        string alias=P("Alias");
        Block(()=>new Library(alias,State,Wrap,Wrap).Create(db.Inspect(b.Replace("Tools","Moved"))),"reject menu junction");
        Block(()=>new Library(Programs,alias,Wrap,Wrap).Create(db.Inspect(P("Lens.exe"))),"reject history junction");
        Expect(!File.Exists(P("Menu\\Lens.lnk")),"no untracked write");
        var tamper=db.Create(db.Inspect(P("Chime.exe")));
        File.WriteAllText(Path.Combine(State,tamper.Id+".lwr"),"unreadable");
        Block(()=>db.Undo(tamper),"corrupt receipt denied");
        Expect(db.Read().Count==1 && db.ReadError && File.Exists(P("Menu\\Chime.lnk")),"damaged record skipped without deletion");
        var broken=new Library(Programs,State,x=>{throw new IOException();},Wrap);
        Block(()=>broken.Create(broken.Inspect(P("Lens.exe"))),"receipt write failed");
        Expect(!File.Exists(P("Menu\\Lens.lnk")),"rollback on storage failure");
        var blocked=new Library(Programs,P("junk.exe"),Wrap,Wrap);
        Expect(blocked.Language=="en" && !blocked.SetLanguage("zh-CN") && blocked.Language=="zh-CN","preference storage unavailable");
        db.SetLanguage("zh-CN");
        Expect(NewStore().Language=="zh-CN","reopen language");
        File.WriteAllText(Path.Combine(State,"language.txt"),"bad");
        Expect(NewStore().Language=="en","bad preference falls back to English");
        var clean=db.Create(db.Inspect(P("Quartz.exe")));
        File.Delete(P("Menu\\Quartz.lnk"));
        Expect(db.Status(clean)=="gone","missing shortcut");
        Block(()=>db.Undo(clean),"absent shortcut cannot be removed");
    }

    static IEnumerable<DependencyObject> Tree(DependencyObject parent)
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
        {
            var item=VisualTreeHelper.GetChild(parent,i);
            yield return item;
            foreach(var node in Tree(item)) yield return node;
        }
    }
    static void Pump()
    {
        var until=DateTime.UtcNow.AddSeconds(15);
        do {
            view.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            view.UpdateLayout();
            if(DateTime.UtcNow>until) throw new Exception("UI timeout");
            if(view.Busy) Thread.Sleep(12);
        } while(view.Busy);
    }
    static Button Button(string key)
    {
        return Tree(view).OfType<Button>().First(x=>x.IsVisible && (string)x.Tag==key);
    }
    static void Click(string key)
    {
        var b=Button(key);
        if(!b.IsEnabled) throw new Exception("disabled "+key);
        var peer=new ButtonAutomationPeer(b);
        ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        Pump();
    }
    static bool Has(string value)
    {
        return Tree(view).OfType<TextBlock>().Any(t=>t.IsVisible && t.Text.Contains(value));
    }
    static void Capture(string name)
    {
        Pump();
        var root=(FrameworkElement)view.Content;
        var img=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
        img.Render(root);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(img));
        using(var output=File.Create(name+".png")) png.Save(output);
        Expect(Tree(view).OfType<Button>().Where(b=>b.IsVisible).All(b=>AutomationProperties.GetName(b).Length>0),"button names "+name);
        Expect(!Has(Root),"private paths collapsed "+name);
    }
    static void Screen()
    {
        Programs=P("Sandbox"); State=P("Preferences");
        Directory.CreateDirectory(Programs);
        var db=NewStore();
        string[] pick=new[]{Fixture("Writing","Leafpad","Ink Tern"),Fixture("Studio","Lens","Mist Lens"),
            Fixture("Audio","Chime","Echo Pier"),Fixture("Design","Quartz","Violet Fold")};
        string output=P("report.txt");
        view=new Workspace(db,()=>pick,()=>output);
        view.Show(); Pump();
        Expect(Has("Start menu") && db.Language=="en" && !Directory.Exists(State),"English first run on Chinese culture");
        Capture("en");
        Click("history"); Expect(Has("No shortcuts yet"),"empty history"); Click("new");
        Click("choose");
        Expect(Tree(view).OfType<TextBox>().Count()==4 && Directory.GetFiles(Programs).Length==0,"manual picker only stages");
        Tree(view).OfType<TextBox>().First().Text="Ink Tern Pro";
        Click("zh-CN");
        Expect(Has("开始菜单") && Tree(view).OfType<TextBox>().First().Text=="Ink Tern Pro","draft survives language change");
        Capture("zh");
        Expect(Tree(view).OfType<ScrollViewer>().Single(x=>x.Name=="Scroll").ScrollableHeight==0,"four visible rows at default size");
        Click("en"); Click("review");
        Expect(Directory.GetFiles(Programs).Length==0 && Has(Root),"confirm shows complete targets");
        Click("cancel"); Click("review"); Click("confirm");
        Expect(Directory.GetFiles(Programs,"*.lnk").Length==4 && db.Read().Count==4,"batch confirmed");
        Capture("action");
        Directory.Move(P("Audio"),P("Sound"));
        Click("check");
        Expect(Has("Target missing"),"visible broken link after refresh");
        Click("export");
        string text=File.ReadAllText("report.txt");
        Expect(text.Contains("Target missing") && text.Contains("Ink Tern Pro") && !text.Contains(Root),"report excludes paths");
        Click("zh-CN"); Click("export");
        Expect(File.ReadAllText("report.txt")==text,"report never overwritten");
        output=P("中文.txt"); Click("export");
        Expect(File.ReadAllText(output).Contains("目标不可用") && File.ReadAllText(output).Contains("Ink Tern Pro"),"Chinese report preserves names");
        Click("undo"); Click("cancel");
        Expect(db.Read().Count==4,"undo cancel");
        Click("undo"); Click("confirm");
        Expect(db.Read().Count==3 && Directory.GetFiles(Programs).Length==3,"undo confirmed for one shortcut");
        Click("add");
        pick=new[]{Fixture("Alpha","Leafpad","Same"),Fixture("Beta","Chime","Same")};
        Click("choose");
        Expect(!Button("review").IsEnabled,"duplicate batch names blocked");
        Tree(view).OfType<TextBox>().Last().Text="Same II";
        Expect(Button("review").IsEnabled,"rename clears conflict");
        Click("review");
        File.WriteAllText(P("Sandbox\\Same.lnk"),"outside");
        Click("confirm");
        Expect(File.ReadAllText(P("Sandbox\\Same.lnk"))=="outside" && File.Exists(P("Sandbox\\Same II.lnk")),"late conflict skips only unsafe row");
        Click("add"); Click("remove");
        pick=new[]{P("Alias\\Editor.exe")}; Click("choose");
        Expect(!Tree(view).OfType<TextBox>().Any(),"reject junction in GUI");
        view.Width=view.MinWidth; view.Height=view.MinHeight; Pump();
        Click("help"); Expect(Has("使用说明"),"help in compact window");
        Click("back");
        pick=new[]{Fixture("线稿","Lens",new string('长',80))};
        Click("choose"); Click("paths");
        Expect(Has(Root) && Button("review").IsVisible && Button("review").IsEnabled,"long Unicode path at minimum size");
        Click("en"); Click("review"); Click("zh-CN"); Click("confirm");
        Expect(File.Exists(Path.Combine(Programs,new string('长',80)+".lnk")),"Unicode shortcut persisted");
        Click("history"); Click("paths"); Click("add"); Click("history");
        Expect(Tree(view).OfType<Button>().Where(b=>b.IsVisible).All(b=>b.ActualWidth>=b.DesiredSize.Width-b.Margin.Left-b.Margin.Right-1),"compact toolbar has space");
        view.Close();
        var locked=new Library(Programs,P("junk.exe"),Wrap,Wrap);
        view=new Workspace(locked,()=>new string[0],()=>null);
        view.Show(); Pump();
        Click("choose"); Click("zh-CN");
        Expect(Has("仅在本次生效") && Has("添加便携程序"),"cancel picker and switch with blocked storage");
        Click("en"); Expect(Has("Add portable apps"),"English restored despite storage failure");
        view.Close();
        Expect(!Directory.EnumerateDirectories(Root).Where(d=>d!=P("Alias")).Any(d=>File.Exists(Path.Combine(d,"ran.flag"))) && !File.Exists(P("ran.flag")),"no target ran");
    }
    [STAThread]
    static int Main()
    {
        try {
            Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-CN");
            new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            Engine(); Screen();
            File.AppendAllText("result.log",total+" checks passed\n");
            return 0;
        } catch(Exception e) { File.AppendAllText("result.log",e.ToString()); return 1; }
    }
}
