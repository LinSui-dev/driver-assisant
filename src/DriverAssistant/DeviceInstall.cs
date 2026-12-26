using System.Runtime.InteropServices;
using System.ComponentModel;
namespace DriverAssistant;

// Build Windows' compatible list for ONE device and ONE INF before binding.
internal static class DeviceInstall
{
    [StructLayout(LayoutKind.Sequential)]
    struct Dev {public int Size; public Guid Class; public uint Instance; public IntPtr Reserved;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Params {
        public int Size,Flags,Extended;
        public IntPtr Window,Callback,Context,Queue,ClassReserved;
        public int Reserved;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Path;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Driver {
        public int Size,Type;
        public IntPtr Reserved;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string Description;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string Manufacturer;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string Provider;
        public System.Runtime.InteropServices.ComTypes.FILETIME Date;
        public ulong Version;
    }
    const string Setup="setupapi.dll";
    [DllImport(Setup,SetLastError=true)] static extern IntPtr SetupDiCreateDeviceInfoList(IntPtr cls,IntPtr parent);
    [DllImport(Setup,SetLastError=true,CharSet=CharSet.Unicode)] static extern bool SetupDiOpenDeviceInfo(IntPtr list,string id,IntPtr parent,int flags,ref Dev dev);
    [DllImport(Setup,SetLastError=true,CharSet=CharSet.Unicode)] static extern bool SetupDiGetDeviceInstallParams(IntPtr list,ref Dev dev,ref Params p);
    [DllImport(Setup,SetLastError=true,CharSet=CharSet.Unicode)] static extern bool SetupDiSetDeviceInstallParams(IntPtr list,ref Dev dev,ref Params p);
    [DllImport(Setup,SetLastError=true)] static extern bool SetupDiBuildDriverInfoList(IntPtr list,ref Dev dev,int type);
    [DllImport(Setup,SetLastError=true,CharSet=CharSet.Unicode)] static extern bool SetupDiEnumDriverInfo(IntPtr list,ref Dev dev,int type,int index,ref Driver driver);
    [DllImport(Setup)] static extern bool SetupDiDestroyDeviceInfoList(IntPtr list);
    [DllImport("newdev.dll",SetLastError=true)] static extern bool DiInstallDevice(IntPtr window,IntPtr list,ref Dev dev,ref Driver driver,int flags,out bool reboot);
    static void Check(bool ok){if(!ok)throw new Win32Exception(Marshal.GetLastWin32Error());}
    public static bool Bind(string id,string inf,string version,bool preview=false){
        if(inf.Length>=260)throw new IOException("驱动路径过长");
        var list=SetupDiCreateDeviceInfoList(IntPtr.Zero,IntPtr.Zero);
        Check(list!=new IntPtr(-1));
        try{
            var dev=new Dev{Size=Marshal.SizeOf<Dev>()};
            Check(SetupDiOpenDeviceInfo(list,id,IntPtr.Zero,0,ref dev));
            var p=new Params{Size=Marshal.SizeOf<Params>()};
            Check(SetupDiGetDeviceInstallParams(list,ref dev,ref p));
            p.Flags|=0x10000; // DI_ENUMSINGLEINF
            p.Path=inf;
            Check(SetupDiSetDeviceInstallParams(list,ref dev,ref p));
            const int compatible=2;
            Check(SetupDiBuildDriverInfoList(list,ref dev,compatible));
            var driver=new Driver{Size=Marshal.SizeOf<Driver>()};
            Check(SetupDiEnumDriverInfo(list,ref dev,compatible,0,ref driver));
            var v=driver.Version;
            var actual=new Version((ushort)(v>>48),(ushort)(v>>32),(ushort)(v>>16),(ushort)v);
            if(actual!=Version.Parse(version))throw new InvalidDataException("Windows 匹配版本与候选不一致。");
            if(preview)return false;
            Check(DiInstallDevice(IntPtr.Zero,list,ref dev,ref driver,0,out bool reboot));
            return reboot;
        }finally{SetupDiDestroyDeviceInfoList(list);}
    }
}