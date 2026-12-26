using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

public static class PrivateScreen
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Startup
    {
        public int Size;
        public string Reserved, Desktop, Title;
        public int X,Y,Width,Height,Cols,Rows,Color,Flags;
        public short Show,Extra;
        public IntPtr Bytes,Input,Output,Error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Child { public IntPtr Process,Thread; public int Pid,Tid; }

    [DllImport("user32", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,int flags,int access,IntPtr security);
    [DllImport("user32")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateProcess(string file,string args,IntPtr sa,IntPtr ta,bool inherit,int flags,IntPtr environment,string cwd,ref Startup startup,out Child child);
    [DllImport("kernel32")] static extern int WaitForSingleObject(IntPtr handle,int timeout);
    [DllImport("kernel32")] static extern bool GetExitCodeProcess(IntPtr process,out int code);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr process,int code);

    public static int Run(string root)
    {
        Startup s = new Startup { Size=Marshal.SizeOf(typeof(Startup)), Desktop="WeirTest"+Guid.NewGuid().ToString("N") };
        IntPtr screen=CreateDesktop(s.Desktop,IntPtr.Zero,IntPtr.Zero,0,0x1ff,IntPtr.Zero);
        if(screen==IntPtr.Zero) throw new Win32Exception();
        try
        {
            Child child;
            string file=System.IO.Path.Combine(root,"Check.exe");
            if(!CreateProcess(file,null,IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,root,ref s,out child))
                throw new Win32Exception();
            try
            {
                if(WaitForSingleObject(child.Process,90000)!=0)
                {
                    TerminateProcess(child.Process,2);
                    WaitForSingleObject(child.Process,5000);
                    throw new TimeoutException("Isolated test timed out.");
                }
                int code;
                if(!GetExitCodeProcess(child.Process,out code)) throw new Win32Exception();
                return code;
            }
            finally { CloseHandle(child.Process); CloseHandle(child.Thread); }
        }
        finally { CloseDesktop(screen); }
    }
}
