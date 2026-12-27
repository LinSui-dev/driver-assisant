using System.Text.RegularExpressions;
using System.Globalization;
namespace DriverAssistant;

public record Offer(string Key,string Title,string Version,string[] Ids,long Bytes,
    IntelPackage? Intel=null,string Entry="",bool Firmware=false,string Manufacturer="")
{
    public bool Fits(Device d)=>d.Hardware.Intersect(Ids,StringComparer.OrdinalIgnoreCase).Any();
    public bool Eligible(Device d)=>Fits(d) && !Firmware && d.Code is not (22 or 14)
        && !d.Category.Equals("Firmware",StringComparison.OrdinalIgnoreCase)
        && System.Version.TryParse(Version,out var v)
        && (d.Code==28 && d.Version.Length==0 ||
            System.Version.TryParse(d.Version,out var old) && (v>old || v==old && d.Code!=0));
}

public static class Matching
{
    static readonly Lazy<(string Brand,string Model)> Machine=new(()=>{
        try{
            using var search=new System.Management.ManagementObjectSearcher("SELECT Manufacturer,Model FROM Win32_ComputerSystem");
            using var results=search.Get();
            foreach(System.Management.ManagementObject item in results)
                using(item)return ((item["Manufacturer"] as string??"").Trim(),(item["Model"] as string??"").Trim());
        }catch(System.Management.ManagementException){}
        return ("","");
    });
    public static string? SupportPage()=>ComputerPage(Machine.Value.Brand,Machine.Value.Model);
    public static string? ComputerPage(string manufacturer,string model){
        var brand=manufacturer.ToUpperInvariant();
        if(brand.Contains("LENOVO"))return "https://pcsupport.lenovo.com/";
        if(brand.Contains("DELL"))return "https://www.dell.com/support/home";
        if(brand.Contains("ASUS"))return "https://www.asus.com/support/download-center/";
        if(brand.Contains("HP")||brand.Contains("HEWLETT"))return "https://support.hp.com/drivers";
        if(brand.Contains("ACER")){
            const string root="https://www.acer.com/us-en/support/";
            var code=Regex.Match(model.ToUpperInvariant(),@"(?:^|\s)([A-Z]{1,5}\d{2,4}-[A-Z0-9]{2,6})(?:\s|$|-)");
            return code.Success?root+"product-support/"+code.Groups[1].Value+"/downloads":root+"drivers-and-manuals";
        }
        if(brand.Contains("HUAWEI"))return "https://consumer.huawei.com/cn/support/driver-list/";
        return null;
    }
    static readonly Lazy<ILookup<string,Offer>> Index=new(ReadIndex);
    static ILookup<string,Offer> ReadIndex(){
        using var stream=typeof(Matching).Assembly.GetManifestResourceStream("DriverAssistant.Intel.tsv")!;
        using var reader=new StreamReader(stream);
        var offers=new List<Offer>();
        int build=Environment.OSVersion.Version.Build;
        while(reader.ReadLine() is string line){
            var t=line.Split('\t');
            if(int.Parse(t[2],CultureInfo.InvariantCulture)>build || !ClientInf(t[4],build))continue;
            var package=t[1]=="Wifi"?IntelPackage.Wifi:IntelPackage.Wired;
            offers.Add(new(t[1],package.Label,t[3],[t[0]],package==IntelPackage.Wifi?64545271:1474585772,package,t[4]));
        }
        return offers.ToLookup(x=>x.Ids[0],StringComparer.OrdinalIgnoreCase);
    }
    public static bool ClientInf(string path,int build)=>
        !path.Contains("/WS",StringComparison.OrdinalIgnoreCase) &&
        (build>=22000 || !path.Contains("/W11/",StringComparison.OrdinalIgnoreCase));

    static IEnumerable<Offer> IntelMatches(Device d)=>d.Hardware.SelectMany(id=>Index.Value[id])
            .OrderByDescending(o=>o.Ids[0].Length)
            .ThenByDescending(o=>o.Entry.Contains("/W11/"))
            .ThenByDescending(o=>Version.Parse(o.Version));
    public static string CatalogPage(Device d){
        var reason=DeviceScope.Skip(d);
        if(reason!="")throw new InvalidOperationException(reason);
        var id=DriverCatalog.Keys(d)[0];
        return "https://www.catalog.update.microsoft.com/Search.aspx?q="+Uri.EscapeDataString(id);
    }
    public static string DevicePage(Device d){
        if(IntelMatches(d).FirstOrDefault()?.Intel is {} package)return package.Site;
        string ids=string.Join(" ",d.Hardware).ToUpperInvariant();
        if(ids.Contains("VEN_8086")||ids.Contains("VID_8087")||ids.Contains("GENUINEINTEL"))return "https://www.intel.com/content/www/us/en/download-center/home.html";
        if(ids.Contains("VEN_10DE"))return "https://www.nvidia.com/en-us/drivers/";
        if(ids.Contains("VEN_1002")||ids.Contains("VEN_1022")||ids.Contains("AUTHENTICAMD"))return "https://www.amd.com/en/support/download/drivers.html";
        if(ids.Contains("VEN_10EC")||ids.Contains("VID_0BDA"))return "https://www.realtek.com/Download";
        return CatalogPage(d);
    }
    public static Offer? Find(Device d,IEnumerable<Offer> windows){
        var intel=IntelMatches(d).FirstOrDefault(o=>o.Eligible(d));
        var candidates=windows.Where(o=>o.Eligible(d)).OrderByDescending(o=>o.Ids.Max(x=>x.Length))
            .ThenByDescending(o=>Version.Parse(o.Version));
        var oem=candidates.FirstOrDefault(o=>o.Manufacturer.Length>=2 &&
            Machine.Value.Brand.Equals(o.Manufacturer,StringComparison.OrdinalIgnoreCase));
        return oem??intel??candidates.FirstOrDefault();
    }
    public static void Apply(Device d,IReadOnlyList<Offer> windows,string? error){
        d.Offer=Find(d,windows);
        d.HasUpdate=d.Offer!=null;
        var review=d.Offer??IntelMatches(d).FirstOrDefault()??windows.FirstOrDefault(x=>x.Fits(d));
        var source=review==null?"":$"\n{review.Intel?.Site??"Windows Update"} · {review.Title} · {review.Version}";
        (string label,string reason)=d switch {
            _ when d.Offer!=null=>(d.Offer.Version,"匹配到可处理的驱动"),
            _ when review?.Firmware==true=>("固件 · 手动","匹配到固件更新，请通过整机厂商或系统设置核对，普通驱动批次不处理固件。"),
            {Code:22}=>("已禁用","设备已禁用，请先核对设备状态。"),
            {Code:14}=>("待重启","请重启后重新检测。"),
            _ when !d.Hardware.Any(x=>!string.IsNullOrWhiteSpace(x))=>("缺少 ID","系统未提供硬件或兼容 ID，无法自动匹配。"),
            _ when review!=null && Version.TryParse(review.Version,out var candidate) && Version.TryParse(d.Version,out var current)
                && candidate==current=>("版本相同","已匹配，当前版本与目录版本相同。"),
            _ when review!=null && Version.TryParse(review.Version,out var older) && Version.TryParse(d.Version,out var installed)
                && older<installed=>("本机较新","目录版本低于本机版本，已跳过降级。"),
            _ when review!=null=>("需核对","有匹配记录，但无法确认版本或安装条件。"),
            _ when error!=null=>("未查询",error),
            {Code:28}=>("无自动安装包","设备缺少驱动，自动安装来源没有适用包。可核对目录候选或整机厂商支持页。"),
            _=>("无推送","Windows Update 未返回此设备的适用更新，内置 Intel 网卡目录也未命中。如需备选或重装包，请点击“查找驱动包”。")
        };
        if(d.Code==0 && !d.HasUpdate && label is "无推送" or "缺少 ID" &&
            DeviceScope.SystemRole(d) is {Length:>0} role)
            (label,reason)=("系统管理",role);
        d.Available=label;
        d.SkipReason=reason;
        d.SourceInfo=reason+source+(review!=null && error!=null?"\n"+error:"");
    }
    public static string VersionFromTitle(string title)=>
        Regex.Match(title,@"(?<![\d.])\d+(?:\.\d+){1,3}\s*$").Value.Trim();
}

public record Target(string Id,string Version,string Inf,int Code)
{
    public static Target From(Device d)=>new(d.Id,d.Version,d.Inf,d.Code);
}
public static class BatchRules
{
    public static bool CanBackup(Device d)=>Recovery.Exportable(d.Inf) ||
        d.Code==28 && d.Version=="" && d.Inf=="";
    public static Device[] Check(Offer offer,Target[] chosen,IEnumerable<Device> inventory){
        var affected=inventory.Where(offer.Fits).ToArray();
        if(chosen.Length==0 || !chosen.ToHashSet().SetEquals(affected.Select(Target.From)))
            throw new InvalidOperationException("该更新还影响未选设备，或设备状态已改变。请切换至“全部设备”核查。");
        if(affected.Any(d=>!offer.Eligible(d)||!CanBackup(d)))
            throw new InvalidOperationException("设备不符合更新条件，或原驱动无法备份。");
        return affected;
    }
    public static void Protect(IEnumerable<Device> devices,Action<Device> save){
        foreach(var d in devices){
            if(!CanBackup(d))throw new InvalidOperationException("无法备份。");
            if(d.Inf.Length>0)save(d);
        }
    }
}
