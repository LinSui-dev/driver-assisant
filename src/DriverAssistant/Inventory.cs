using System.Management;
namespace DriverAssistant;

public sealed record Device(string Id,string Name,string Category,string[] Hardware,string Provider,string Version,string Inf,int Code)
{
    public string? ParentId {get;init;}
    public bool Selected {get; set;}
    public string Available {get; set;}="—";
    public string SourceInfo {get; set;}="";
    public string CatalogSummary {get; set;}="";
    public string CatalogError {get; set;}="";
    public List<(CatalogItem Item,string Id)>? CatalogHits {get;set;}
    public string ResultLabel=>!HasUpdate && CatalogSummary!=""?CatalogSummary:Available;
    public bool HasUpdate {get; set;}
    public string SkipReason {get; set;}="尚未完成匹配";
    public Offer? Offer {get; set;}
    public bool Network => Category.Equals("Net",StringComparison.OrdinalIgnoreCase) ||
        Hardware.Any(x=>x.Contains("CC_02",StringComparison.OrdinalIgnoreCase));
    public string Status => Code switch {
        28=>"缺少驱动",22=>"已禁用",14=>"待重启",-1=>"待确认",
        0 when DeviceScope.Uncertain(this)=>"待确认",0=>"正常",_=>$"异常 ({Code})"};
    public string Detail => $"{Id}\n{string.Join("\n",Hardware)}\n{Inf}"+(CatalogError==""?"":"\n目录查询失败 · "+CatalogError);
}
public static class Inventory
{
    public static List<Device> Scan()
    {
        var drivers=new Dictionary<string,(string Provider,string Version,string Inf)>(StringComparer.OrdinalIgnoreCase);
        using var signed=new ManagementObjectSearcher("SELECT DeviceID,DriverProviderName,DriverVersion,InfName FROM Win32_PnPSignedDriver");
        using var records=signed.Get();
        foreach(ManagementObject obj in records)
        using(obj)
            if(obj["DeviceID"] is string key)
                drivers[key]=(obj["DriverProviderName"] as string??"",obj["DriverVersion"] as string??"",obj["InfName"] as string??"");
        using var devices=new ManagementObjectSearcher("SELECT DeviceID,Name,PNPClass,HardwareID,CompatibleID,ConfigManagerErrorCode FROM Win32_PnPEntity WHERE Present=TRUE");
        using var instances=devices.Get();
        List<Device> result=[];
        foreach(ManagementObject obj in instances)
        using(obj){
            var key=(string)obj["DeviceID"];
            drivers.TryGetValue(key,out var driver);
            result.Add(new Device(key,obj["Name"] as string??key,obj["PNPClass"] as string??"未知",
                [..obj["HardwareID"] as string[]??[],..obj["CompatibleID"] as string[]??[]],
                driver.Provider??"",driver.Version??"",driver.Inf??"",
                obj["ConfigManagerErrorCode"] is uint code?(int)code:-1){
                ParentId=string.Equals(obj["PNPClass"] as string,"AudioEndpoint",StringComparison.OrdinalIgnoreCase)
                    ? DeviceScope.AudioParent(key) : null
            });
        }
        return result.OrderBy(x=>x.Status=="正常").ThenBy(x=>x.Name).ToList();
    }
}
