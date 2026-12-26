using System.Runtime.InteropServices;
using System.Text;

namespace DriverAssistant;

public static class DeviceScope
{
    public static bool Uncertain(Device d) =>
        string.IsNullOrWhiteSpace(d.Version) || string.IsNullOrWhiteSpace(d.Inf) ||
        d.Category.ToUpperInvariant() is "" or "UNKNOWN" or "未知";

    public static string SystemRole(Device d)
    {
        if (Uncertain(d) || !(d.Provider.Equals("Microsoft",StringComparison.OrdinalIgnoreCase) ||
            d.Provider.Equals("Microsoft Corporation",StringComparison.OrdinalIgnoreCase) ||
            d.Provider.Equals("Windows",StringComparison.OrdinalIgnoreCase))) return "";
        var inf=d.Inf.ToLowerInvariant();
        return (d.Category.ToUpperInvariant(),inf) switch {
            ("PROCESSOR","cpu.inf" or "processor.inf") => "逻辑处理器由 Windows 管理，通常无需单独下载处理器驱动。",
            ("AUDIOENDPOINT","audioendpoint.inf") => "音频端点无需单独下载，请检查音频控制器。",
            ("CAMERA" or "IMAGE","usbvideo.inf") => "摄像头使用 Windows 通用 UVC 驱动。",
            ("MEDIA","wdma_usb.inf" or "usbaudio2.inf") => "USB 音频使用 Windows 通用驱动。",
            ("SOFTWAREDEVICE","swd.inf" or "c_swdevice.inf") => "Windows 软件枚举节点。",
            ("SYSTEM","machine.inf") when !d.Hardware.Any(x=>x.StartsWith("PCI\\",StringComparison.OrdinalIgnoreCase)) => "Windows 标准系统组件。",
            ("VOLUME","volume.inf") or ("VOLUMESNAPSHOT","volsnap.inf") => "系统管理的存储卷。",
            _ => ""
        };
    }

    public static bool Managed(Device d) => d.Code!=0 || d.HasUpdate || SystemRole(d)=="";

    public static string Skip(Device d)
    {
        var category=d.Category.ToUpperInvariant();
        if(category=="FIRMWARE" || d.Hardware.Any(x=>x.StartsWith("UEFI\\",StringComparison.OrdinalIgnoreCase)))
            return "固件不在驱动包检索范围内。";
        if(category=="PROCESSOR")return "逻辑处理器通常无需单独下载处理器驱动。";
        if(category=="AUDIOENDPOINT")return "音频端点无需独立包，请检查音频控制器。";
        if(!Managed(d))return SystemRole(d);
        return DriverCatalog.Keys(d).Length==0 ? "缺少安全的型号标识。" : "";
    }

    public static string Explain(Device d,IEnumerable<Device> inventory)
    {
        var reason=Skip(d);
        var text=Managed(d)?"驱动设备":"仅在全部设备显示 · "+SystemRole(d);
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
