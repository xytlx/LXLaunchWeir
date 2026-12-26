using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32.SafeHandles;

namespace Weir
{
    // Hold every directory without FILE_SHARE_DELETE while a path is in use.
    // Open the component itself, then check both attributes and final DOS name.
    internal sealed class Guard : IDisposable
    {
        const uint Read=0x80000000, Write=0x40000000, Delete=0x10000, NoFollow=0x200000;
        readonly List<SafeFileHandle> parents=new List<SafeFileHandle>();
        [StructLayout(LayoutKind.Sequential)]
        struct Info
        {
            public uint Attributes, CreatedLow, CreatedHigh, AccessLow, AccessHigh,
                WrittenLow, WrittenHigh, Serial, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }
        [DllImport("kernel32", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern SafeFileHandle CreateFile(string file,uint access,uint sharing,IntPtr security,uint disposition,uint flags,IntPtr template);
        [DllImport("kernel32", CharSet=CharSet.Unicode)]
        static extern uint GetFinalPathNameByHandle(SafeFileHandle handle,StringBuilder path,uint size,uint flags);
        [DllImport("kernel32", CharSet=CharSet.Unicode)]
        static extern uint GetDriveType(string root);
        [DllImport("kernel32", CharSet=CharSet.Unicode)]
        static extern uint QueryDosDevice(string name,StringBuilder path,int length);
        [DllImport("kernel32")] static extern bool GetFileInformationByHandle(SafeFileHandle handle,out Info info);
        [DllImport("kernel32")] static extern bool SetFileTime(SafeFileHandle h,IntPtr created,IntPtr accessed,ref long written);
        [DllImport("kernel32")] static extern bool SetFileInformationByHandle(SafeFileHandle h,int kind,ref int value,int size);
        [DllImport("shell32", CharSet=CharSet.Unicode)]
        static extern uint ExtractIconEx(string path,int index,out IntPtr large,IntPtr small,uint count);
        [DllImport("user32")] static extern bool DestroyIcon(IntPtr icon);

        static void Require(bool ok) { if(!ok) throw new IOException("Unsafe or unavailable path."); }
        internal static bool Component(string name)
        {
            return !String.IsNullOrWhiteSpace(name) && name==name.Trim() && !name.EndsWith(".")
                && name.IndexOfAny(Path.GetInvalidFileNameChars())<0
                && !Regex.IsMatch(name,@"\p{Cf}|^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$) *(?:\.|$)",
                    RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        }
        internal static void Local(string path)
        {
            Require(path!=null && path.Length<260 && Regex.IsMatch(path,@"^[A-Za-z]:\\"));
            foreach(string part in path.Substring(3).Split('\\')) Require(Component(part));
            Require(String.Equals(Path.GetFullPath(path),path,StringComparison.OrdinalIgnoreCase));
            var device=new StringBuilder(1024);
            Require(QueryDosDevice(path.Substring(0,2),device,device.Capacity)>0 &&
                device.ToString().StartsWith(@"\Device\HarddiskVolume",StringComparison.OrdinalIgnoreCase));
            uint type=GetDriveType(path.Substring(0,3));
            Require(type==2 || type==3);
        }
        static Info Check(SafeFileHandle h,string path,bool directory)
        {
            Info i;
            Require(GetFileInformationByHandle(h,out i));
            Require((i.Attributes&0x400)==0 && ((i.Attributes&16)!=0)==directory);
            var name=new StringBuilder(1024);
            uint n=GetFinalPathNameByHandle(h,name,1024,0);
            Require(n>0 && n<1024 && String.Equals(name.ToString(),@"\\?\"+path,StringComparison.OrdinalIgnoreCase));
            return i;
        }
        static SafeFileHandle Open(string path,uint access,uint sharing,uint mode,bool dir)
        {
            var h=CreateFile(path,access,sharing,IntPtr.Zero,mode,NoFollow|(dir?0x2000000u:0),IntPtr.Zero);
            if(h.IsInvalid)
            {
                int err=Marshal.GetLastWin32Error();
                h.Dispose();
                if(err==2 || err==3) throw new FileNotFoundException();
                throw new IOException("Cannot access file ("+err+").");
            }
            try { Check(h,path,dir); return h; }
            catch { h.Dispose(); throw; }
        }
        internal void DirectoryPath(string path,bool create)
        {
            if(path!=null && path.Length==3) { Local(path+"test"); return; }
            Local(path);
            string prefix=path.Substring(0,3);
            foreach(string part in path.Substring(3).Split('\\'))
            {
                prefix=Path.Combine(prefix,part);
                try { parents.Add(Open(prefix,128,3,3,true)); }
                catch(FileNotFoundException)
                {
                    if(!create) throw;
                    Directory.CreateDirectory(prefix);
                    parents.Add(Open(prefix,128,3,3,true));
                }
            }
        }
        internal FileStream FileAt(string path,bool create=false,bool remove=false,bool edit=false)
        {
            Local(path);
            DirectoryPath(Path.GetDirectoryName(path),false);
            bool write=create || edit;
            var h=Open(path,Read|(write?Write:0)|(remove?Delete:0),write || remove?0u:1u,create?1u:3u,false);
            try
            {
                if(write || remove) Require(Check(h,path,false).Links==1);
                return new FileStream(h,write?FileAccess.ReadWrite:FileAccess.Read);
            }
            catch { h.Dispose(); throw; }
        }
        internal static void Erase(FileStream f)
        {
            int yes=1;
            Require(SetFileInformationByHandle(f.SafeFileHandle,4,ref yes,4));
        }
        internal static string Id(FileStream f,bool written)
        {
            Info i;
            Require(GetFileInformationByHandle(f.SafeFileHandle,out i));
            return String.Format("{0:X8}{1:X8}{2:X8}{3:X8}{4:X8}",i.Serial,i.IndexHigh,i.IndexLow,i.CreatedHigh,i.CreatedLow)
                +(written?String.Format("{0:X8}{1:X8}",i.WrittenHigh,i.WrittenLow):"");
        }
        internal static string LinkId(FileStream f,bool newlyWritten=false)
        {
            // Make the timestamp explicit before saving the receipt while still holding the exclusive handle.
            if(newlyWritten)
            {
                long written=DateTime.UtcNow.ToFileTimeUtc();
                Require(SetFileTime(f.SafeFileHandle,IntPtr.Zero,IntPtr.Zero,ref written));
            }
            Info i;
            Require(GetFileInformationByHandle(f.SafeFileHandle,out i) && i.Links==1);
            return Id(f,true)+i.Attributes.ToString("X8");
        }
        internal static string Digest(FileStream f)
        {
            f.Position=0;
            using(var h=SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(f));
        }
        internal static void Executable(FileStream f)
        {
            var r=new BinaryReader(f,Encoding.UTF8,true);
            Require(f.Length>=128 && r.ReadUInt16()==0x5a4d);
            f.Position=60;
            uint offset=r.ReadUInt32();
            Require(offset>=64 && offset+96L<f.Length);
            f.Position=offset;
            Require(r.ReadUInt32()==0x4550);
            ushort cpu=r.ReadUInt16();
            Require((cpu==0x14c || cpu==0x8664) && r.ReadUInt16()>0);
            f.Position=offset+20;
            ushort size=r.ReadUInt16(), flags=r.ReadUInt16(), magic=r.ReadUInt16();
            Require(size>=96 && offset+24L+size<=f.Length && (flags&0x2002)==2 && (magic==267 || magic==523));
            f.Position=offset+24+68;
            ushort subsystem=r.ReadUInt16();
            Require(subsystem==2 || subsystem==3);
        }
        internal static BitmapSource Icon(string path)
        {
            IntPtr h=IntPtr.Zero;
            try
            {
                if(ExtractIconEx(path,0,out h,IntPtr.Zero,1)!=1 || h==IntPtr.Zero) return null;
                var image=Imaging.CreateBitmapSourceFromHIcon(h,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            catch { return null; }
            finally { if(h!=IntPtr.Zero) DestroyIcon(h); }
        }
        internal static byte[] Bytes(FileStream f)
        {
            Require(f.Length>0 && f.Length<=65536);
            f.Position=0;
            var b=new byte[f.Length];
            for(int i=0;i<b.Length;)
            {
                int n=f.Read(b,i,b.Length-i); Require(n>0); i+=n;
            }
            return b;
        }
        public void Dispose()
        {
            for(int i=parents.Count-1;i>=0;i--) parents[i].Dispose();
            parents.Clear();
        }
    }
}
