using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;

namespace Weir
{
    public sealed class Draft
    {
        public string Name {get;set;}
        public string Path {get;internal set;}
        public BitmapSource Image {get;internal set;}
        internal string Identity;
    }
    public sealed class Receipt
    {
        public string Id, Name, Target, Identity, Hash;
        internal string Stamp;
        internal BitmapSource Image;
        internal string Health {get;set;}
    }
    public sealed class Library
    {
        readonly string programs, data;
        readonly Func<byte[],byte[]> seal, unseal;
        public string Language { get; private set; }
        public bool ReadError { get; private set; }
        string Preference { get { return Path.Combine(data,"language.txt"); } }
        public Library(string menu,string storage,Func<byte[],byte[]> protect,Func<byte[],byte[]> open)
        {
            programs=menu; data=storage; seal=protect; unseal=open;
            Language="en";
            try
            {
                using(var g=new Guard())
                using(var file=g.FileAt(Preference))
                    if(Encoding.UTF8.GetString(Guard.Bytes(file))=="zh-CN") Language="zh-CN";
            }
            catch { }
        }
        public bool SetLanguage(string code)
        {
            Language=code=="zh-CN"?"zh-CN":"en";
            try
            {
                using(var g=new Guard())
                {
                    g.DirectoryPath(data,true);
                    FileStream output;
                    try { output=g.FileAt(Preference,false,false,true); }
                    catch(FileNotFoundException) { output=g.FileAt(Preference,true); }
                    using(output)
                    {
                        byte[] b=Encoding.UTF8.GetBytes(Language);
                        output.SetLength(0); output.Write(b,0,b.Length);
                    }
                }
                return true;
            }
            catch { return false; }
        }
        public static bool ValidName(string name)
        {
            return Guard.Component(name) && name.Length<=96 && !name.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase);
        }
        string Link(string name)
        {
            if(!ValidName(name)) throw new IOException();
            return Path.Combine(programs,name+".lnk");
        }
        public bool Free(string name)
        {
            try
            {
                string file=Link(name);
                Guard.Local(file);
                using(var g=new Guard())
                {
                    try { using(g.FileAt(file)) return false; }
                    catch(FileNotFoundException) { return true; }
                }
            }
            catch { return false; }
        }
        static FileStream Target(Guard g,string path)
        {
            if(String.IsNullOrEmpty(path) || !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)
                || path.Contains("%")) throw new IOException();
            var input=g.FileAt(path);
            try { Guard.Executable(input); return input; }
            catch { input.Dispose(); throw; }
        }
        public Draft Inspect(string path)
        {
            using(var g=new Guard())
            using(var f=Target(g,path))
                return new Draft { Name=Path.GetFileNameWithoutExtension(path), Path=path,
                    Image=Guard.Icon(path), Identity=Guard.Id(f,true)+Guard.Digest(f) };
        }
        public bool Present(string path)
        {
            try { using(var g=new Guard()) using(Target(g,path)) return true; }
            catch { return false; }
        }
        string Record(string id)
        {
            Guid parsed;
            if(!Guid.TryParseExact(id,"N",out parsed)) throw new IOException();
            return Path.Combine(data,id+".lwr");
        }
        static void WriteNew(Guard g,string file,byte[] b)
        {
            using(var f=g.FileAt(file,true,true))
            {
                try { f.Write(b,0,b.Length); f.Flush(true); }
                catch { Guard.Erase(f); throw; }
            }
        }
        public Receipt Create(Draft draft)
        {
            string name=draft.Name, output=Link(name);
            var r=new Receipt {Name=name,Target=draft.Path,Id=Guid.NewGuid().ToString("N")};
            using(var g=new Guard())
            using(var exe=Target(g,r.Target))
            {
                if(draft.Identity!=Guard.Id(exe,true)+Guard.Digest(exe)) throw new IOException();
                g.DirectoryPath(data,true);
                g.DirectoryPath(programs,true);
                var bytes=Shortcut.Make(r.Target,r.Id);
                using(var f=g.FileAt(output,true,true))
                {
                    try
                    {
                        f.Write(bytes,0,bytes.Length);
                        f.Flush(true);
                        r.Identity=Guard.LinkId(f,true);
                        r.Hash=Guard.Digest(f);
                        var json=new JavaScriptSerializer().Serialize(r);
                        byte[] receipt=seal(Encoding.UTF8.GetBytes(json));
                        WriteNew(g,Record(r.Id),receipt);
                        r.Stamp=Convert.ToBase64String(receipt);
                    }
                    catch { Guard.Erase(f); throw; }
                }
                return r;
            }
        }
        Receipt Parse(FileStream f,string path)
        {
            var bytes=Guard.Bytes(f);
            var json=Encoding.UTF8.GetString(unseal(bytes));
            var r=new JavaScriptSerializer().Deserialize<Receipt>(json);
            if(Record(r.Id)!=path || !ValidName(r.Name) || String.IsNullOrEmpty(r.Target)) throw new IOException();
            r.Stamp=Convert.ToBase64String(bytes);
            return r;
        }
        public List<Receipt> Read()
        {
            var list=new List<Receipt>();
            ReadError=false;
            using(var g=new Guard())
            {
                try
                {
                    g.DirectoryPath(data,false);
                    foreach(string file in Directory.EnumerateFiles(data,"*.lwr",SearchOption.TopDirectoryOnly))
                    {
                        try { using(var f=g.FileAt(file)) list.Add(Parse(f,file)); }
                        catch { ReadError=true; }
                    }
                }
                catch(FileNotFoundException) { }
                catch { ReadError=true; }
            }
            return list.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToList();
        }
        static bool Matches(FileStream f,Receipt r)
        {
            return f.Length<=65536 && Guard.LinkId(f)==r.Identity && Guard.Digest(f)==r.Hash;
        }
        public string Status(Receipt r)
        {
            r.Image=null;
            using(var g=new Guard())
            {
                try { using(var f=g.FileAt(Link(r.Name))) if(!Matches(f,r)) return "changed"; }
                catch(FileNotFoundException) { return "gone"; }
                catch { return "changed"; }
                try { using(Target(g,r.Target)) r.Image=Guard.Icon(r.Target); return "ok"; }
                catch { return "lost"; }
            }
        }
        public void Undo(Receipt selected)
        {
            using(var g=new Guard())
            using(var record=g.FileAt(Record(selected.Id),false,true))
            {
                var receipt=Parse(record,Record(selected.Id));
                if(selected.Stamp!=receipt.Stamp || selected.Name!=receipt.Name) throw new IOException();
                using(var link=g.FileAt(Link(receipt.Name),false,true))
                {
                    if(!Matches(link,receipt)) throw new IOException();
                    Guard.Erase(link);
                }
                Guard.Erase(record);
            }
        }
        internal static void Report(string file,string content)
        {
            if(!file.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)) throw new IOException();
            using(var g=new Guard()) WriteNew(g,file,Encoding.UTF8.GetBytes(content));
        }
    }
}
