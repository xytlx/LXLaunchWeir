using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Weir
{
    internal static class Shortcut
    {
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder s,int n,IntPtr data,int flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription(IntPtr s,int n);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory(IntPtr s,int n);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
            void GetArguments(IntPtr s,int n);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int cmd);
            void SetShowCmd(int cmd);
            void GetIconLocation(IntPtr s,int n,out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path,int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,int reserved);
            void Resolve(IntPtr owner,uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }
        [ComImport, Guid("00000109-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPersistStream
        {
            void GetClassID(out Guid id);
            [PreserveSig] int IsDirty();
            void Load(IStream input);
            void Save(IStream output,[MarshalAs(UnmanagedType.Bool)] bool clean);
            void GetSizeMax(out long size);
        }
        [DllImport("ole32",PreserveSig=false)]
        static extern void CreateStreamOnHGlobal(IntPtr memory,bool release,out IStream stream);

        // Serialize in memory. IPersistFile.Save would be able to overwrite a late arrival.
        internal static byte[] Make(string path,string id)
        {
            var link=(IShellLinkW)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
            IStream stream=null;
            try
            {
                link.SetPath(path);
                link.SetWorkingDirectory(Path.GetDirectoryName(path));
                link.SetDescription("LXLaunchWeir "+id);
                link.SetIconLocation(path,0);
                var readback=new StringBuilder(512);
                link.GetPath(readback,512,IntPtr.Zero,4);
                if(!String.Equals(readback.ToString(),path,StringComparison.OrdinalIgnoreCase)) throw new IOException();
                CreateStreamOnHGlobal(IntPtr.Zero,true,out stream);
                ((IPersistStream)link).Save(stream,true);
                System.Runtime.InteropServices.ComTypes.STATSTG info;
                stream.Stat(out info,1);
                if(info.cbSize<76 || info.cbSize>65536) throw new IOException();
                var bytes=new byte[info.cbSize];
                stream.Seek(0,0,IntPtr.Zero);
                stream.Read(bytes,bytes.Length,IntPtr.Zero);
                return bytes;
            }
            finally
            {
                if(stream!=null) Marshal.FinalReleaseComObject(stream);
                Marshal.FinalReleaseComObject(link);
            }
        }
    }
}
