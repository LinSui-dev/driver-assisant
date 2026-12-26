namespace DriverAssistant;

public static class Categories
{
    static readonly Dictionary<string,string> Labels=new(StringComparer.OrdinalIgnoreCase){
        ["Processor"]="处理器",["Display"]="显示适配器",["Net"]="网络适配器",["Bluetooth"]="蓝牙",
        ["MEDIA"]="声音、视频和游戏控制器",["AudioEndpoint"]="音频输入和输出",["System"]="系统设备",
        ["USB"]="USB 控制器",["DiskDrive"]="磁盘驱动器",["Monitor"]="监视器",["Battery"]="电池",
        ["Keyboard"]="键盘",["Camera"]="摄像头",["Unknown"]="未知设备",["Mouse"]="鼠标和指针设备",
        ["HIDClass"]="人机接口设备",["SoftwareDevice"]="软件设备",["SoftwareComponent"]="软件组件",
        ["Firmware"]="固件",["SCSIAdapter"]="存储控制器",["Volume"]="存储卷",["SecurityDevices"]="安全设备",
        ["Biometric"]="生物识别设备",["Image"]="图像设备",["USBDevice"]="USB 设备",["Printer"]="打印机",
        ["PrintQueue"]="打印队列",["Ports"]="端口",["Sensors"]="传感器",["Computer"]="计算机",
        ["HDC"]="磁盘控制器",["Extension"]="扩展",["WPD"]="便携设备",["SmartCardReader"]="智能卡读卡器",
        ["VolumeSnapshot"]="卷影副本",["Memory"]="内存",["Modem"]="调制解调器",["CDROM"]="光盘驱动器"
    };
    public static string Label(string key,bool english){
        if(key is "未知" or "")key="Unknown";
        return english?key:Labels.GetValueOrDefault(key,key);
    }
}

public sealed record ViewRow(Device[] Members,bool English,bool Expanded=false,int Child=0)
{
    public Device First=>Members[0];
    public string Key=>KeyOf(First);
    public static string KeyOf(Device d)=>string.Join('\t',d.Category,d.Name,d.Provider,d.Inf,d.Version,
        d.Category=="Processor"?"":d.Hardware.FirstOrDefault()??d.Id);
    public bool Group=>Members.Length>1;
    public string Arrow=>Group?(Expanded?"▾":"▸"):"";
    public string Name=>Group?$"×{Members.Length}   {First.Name}":Child>0?$"    {Child:D2}   {First.Name}":First.Name;
    public string Category=>Categories.Label(First.Category,English);
    public string Version=>First.Version==""?"—":First.Version;
    public string Provider=>First.Provider;
    public string Available=>Joined(Members.Select(x=>x.ResultLabel));
    public string Detail=>Group?$"{Name}\n双击展开设备实例":$"{First.Name}\n{First.Detail}\n{First.SourceInfo}\n{First.CatalogSummary}";
    public static string Joined(IEnumerable<string> items){
        var unique=items.Distinct().Take(2).ToArray();
        return unique.Length==1?unique[0]:"多种结果";
    }
    public string Status{
        get{
            int bad=Members.Count(d=>d.Status!="正常");
            if(Group && bad>0)return $"{bad} 项需关注";
            if(bad==0 && Members.Any(d=>d.HasUpdate))return "可更新";
            return First.Status;
        }
    }
    public bool? Checked=>Selection(Members);
    public static bool? Selection(IReadOnlyList<Device> items){
        int count=items.Count(x=>x.Selected);
        return count==0?false:count==items.Count?true:null;
    }
    public static IEnumerable<ViewRow> Build(IEnumerable<Device> devices,HashSet<string> open,bool english){
        foreach(var group in devices.GroupBy(KeyOf,StringComparer.OrdinalIgnoreCase)){
            var row=new ViewRow(group.ToArray(),english,open.Contains(group.Key));
            yield return row;
            if(row.Group && row.Expanded)
                for(int i=0;i<row.Members.Length;i++)yield return new([row.Members[i]],english,false,i+1);
        }
    }
}
