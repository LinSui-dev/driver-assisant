using System.Runtime.InteropServices;
using System.Text;

namespace DriverAssistant;

public static class DeviceScope
{
    static bool TreeRoot(Device d) => d.Id.Equals(@"HTREE\ROOT\0",StringComparison.OrdinalIgnoreCase);
    public static bool Uncertain(Device d) => !TreeRoot(d) &&
        (string.IsNullOrWhiteSpace(d.Version) || string.IsNullOrWhiteSpace(d.Inf) ||
        d.Category.ToUpperInvariant() is "" or "UNKNOWN" or "未知");

    public static string SystemRole(Device d)
    {
        if(TreeRoot(d))return "Windows 设备树根节点，无需独立驱动。";
        if (Uncertain(d) || !(d.Provider.Equals("Microsoft",StringComparison.OrdinalIgnoreCase) ||
            d.Provider.Equals("Microsoft Corporation",StringComparison.OrdinalIgnoreCase) ||
            d.Provider.Equals("Windows",StringComparison.OrdinalIgnoreCase))) return "";
        var inf=d.Inf.ToLowerInvariant();
        return (d.Category.ToUpperInvariant(),inf) switch {
            ("SYSTEM","chargearbitration.inf") => "Windows 充电管理组件。",
            ("SYSTEM","pci.inf" or "machine.inf" or "acpi.inf" or "wmiacpi.inf" or "acpipagr.inf"
                or "compositebus.inf" or "swenum.inf" or "umbus.inf" or "volmgr.inf" or "vdrvroot.inf"
                or "hvservice.inf" or "intelpep.inf" or "mssmbios.inf" or "ndisvirtualbus.inf"
                or "rdpbus.inf" or "uefi.inf" or "wstorvsp.inf" or "wvid.inf" or "wvmbusr.inf"
                or "wvpcivsp.inf" or "basicdisplay.inf" or "basicrender.inf") => "Windows 平台或总线组件。",
            ("NET","kdnic.inf" or "netavpna.inf" or "netrasa.inf" or "netsstpa.inf" or "netvwifimp.inf"
                or "wvms_mp_windows.inf" or "netvsc.inf") => "Windows 虚拟网络接口。",
            ("SCSIADAPTER","spaceport.inf" or "vhdmp.inf") => "Windows 虚拟存储组件。",
            ("USB","usb.inf" or "usbhub3.inf" or "usbxhci.inf" or "usbport.inf") => "Windows 通用 USB 总线或集线器。",
            ("DISKDRIVE","disk.inf") or ("MEDIA","ksfilter.inf") or ("SECURITYDEVICES","tpm.inf")
                or ("MONITOR","monitor.inf") => "使用 Windows 内置类驱动。",
            ("HIDCLASS","input.inf" or "mtconfig.inf" or "buttonconverter.inf" or "hidi2c.inf"
                or "hidserv.inf" or "fidohid.inf") or ("MOUSE","msmouse.inf") or ("KEYBOARD","keyboard.inf")
                => "Windows 通用输入设备。",
            ("BATTERY","cmbatt.inf" or "battery.inf") or ("UCM","ucmucsiacpiclient.inf")
                => "Windows 电源或接口管理组件。",
            ("COMPUTER",_) or ("PRINTQUEUE",_) => "Windows 计算机或打印队列节点。",
            ("PROCESSOR","cpu.inf" or "processor.inf") => "逻辑处理器由 Windows 管理，通常无需单独下载处理器驱动。",
            ("AUDIOENDPOINT","audioendpoint.inf") => "音频端点无需单独下载，请检查音频控制器。",
            ("CAMERA" or "IMAGE","usbvideo.inf") => "摄像头使用 Windows 通用 UVC 驱动。",
            ("MEDIA","wdma_usb.inf" or "usbaudio2.inf") => "USB 音频使用 Windows 通用驱动。",
            ("SOFTWAREDEVICE","swd.inf" or "c_swdevice.inf") => "Windows 软件枚举节点。",
            ("VOLUME","volume.inf") or ("VOLUMESNAPSHOT","volsnap.inf") => "系统管理的存储卷。",
            _ => ""
        };
    }

    // Secondary devices remain searchable from All devices when a vendor package exists.
    static string SecondaryRole(Device d)
    {
        if(Uncertain(d))return "";
        bool Bus(string prefix)=>d.Id.StartsWith(prefix,StringComparison.OrdinalIgnoreCase);
        return d.Category.ToUpperInvariant() switch {
            "HIDCLASS" or "MOUSE" or "KEYBOARD" => "输入或触控设备，正常时默认省略。",
            "BATTERY" or "UCM" or "UCMCLIENT" => "电源或接口管理设备。",
            "SOFTWARECOMPONENT" or "SOFTWAREDEVICE" or "EXTENSION" => "配套软件组件。",
            "FIRMWARE" => "固件由系统或厂商工具管理。",
            "NET" when Bus(@"ROOT\") || Bus(@"SWD\") || Bus(@"VMBUS\") => "软件或虚拟网络适配器。",
            "SYSTEM" when d.Hardware.Any(x=>x.Contains("CC_060",StringComparison.OrdinalIgnoreCase))
                => "PCI 桥接组件。",
            "SYSTEM" when !d.Network && !d.Hardware.Any(x=>
                x.Contains("CC_0C03",StringComparison.OrdinalIgnoreCase) ||
                x.Contains("CC_01",StringComparison.OrdinalIgnoreCase)) =>
                "平台或芯片组配套组件，正常时可通过整机支持页维护。",
            "CTA DRIVER DEVICES" => "平台配套组件，正常时默认省略。",
            "MEDIA" when Bus(@"INTELAUDIO\CTLR_") => "音频控制器的配套功能，正常时仅列出主要音频设备。",
            _ => ""
        };
    }

    public static bool Managed(Device d) => d.Code!=0 || d.HasUpdate ||
        (SystemRole(d)=="" && SecondaryRole(d)=="");

    public static string Skip(Device d)
    {
        var category=d.Category.ToUpperInvariant();
        if(category=="FIRMWARE" || d.Hardware.Any(x=>x.StartsWith("UEFI\\",StringComparison.OrdinalIgnoreCase)))
            return "固件不在驱动包检索范围内。";
        if(category=="PROCESSOR")return "逻辑处理器通常无需单独下载处理器驱动。";
        if(category=="AUDIOENDPOINT")return "音频端点无需独立包，请检查音频控制器。";
        if(d.Code==0 && !d.HasUpdate && SystemRole(d) is {Length:>0} role)return role;
        return DriverCatalog.Keys(d).Length==0 ? "缺少安全的型号标识。" : "";
    }

    public static string Explain(Device d,IEnumerable<Device> inventory)
    {
        var reason=Skip(d);
        var text=Managed(d)?"驱动设备":"仅在全部设备显示 · "+
            (SystemRole(d) is {Length:>0} reasonText ? reasonText : SecondaryRole(d));
        if(reason!="" && !text.Contains(reason))text+="\n跳过检索 · "+reason;
        if(d.ParentId!=null && inventory.FirstOrDefault(x=>x.Id.Equals(d.ParentId,StringComparison.OrdinalIgnoreCase)) is {} parent)
            text+=$"\n关联设备 · {parent.Name}（在全部设备搜索 {parent.Id}）";
        return text;
    }

    // Resolve only a direct PnP relationship. Never infer a controller from a display name.
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_Parent(out uint parent,uint node,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Get_Device_IDW(uint node,StringBuilder buffer,uint length,uint flags);
    public static string? AudioParent(string id)
    {
        var buffer=new StringBuilder(256);
        return CM_Locate_DevNodeW(out var node,id,0)==0 && CM_Get_Parent(out var parent,node,0)==0 &&
            CM_Get_Device_IDW(parent,buffer,256,0)==0 ? buffer.ToString() : null;
    }
}
