using System.Threading;
namespace DriverAssistant;

public sealed class CatalogGroup(Device[] members)
{
    public Device[] Members { get; }=members;
    public List<(CatalogItem Item,string Id)> Matches { get; private set; }=[];
    public string? Error { get; private set; }
    public bool Completed { get; private set; }

    public async Task Query(Func<Device,CancellationToken,Task<List<(CatalogItem Item,string Id)>>> find,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try{
            var results=await find(Members[0],token);
            token.ThrowIfCancellationRequested();
            // Shared search keys do not guarantee that every hardware ID is shared.
            Matches=results.Where(hit=>Members.All(d=>d.Hardware.Contains(hit.Id,StringComparer.OrdinalIgnoreCase))).ToList();
            Error=null;
        }catch(Exception ex) when(!token.IsCancellationRequested){
            Error=ex is OperationCanceledException ? "连接超时" : ex.Message;
            Matches=[];
        }
        Completed=true;
        foreach(var d in Members)
            d.CatalogSummary=Error!=null?"目录查询失败":Matches.Count==0?"目录未命中":$"目录 {Matches.Count} 个包";
    }
}

public sealed class CatalogPlan
{
    public CatalogGroup[] Groups { get; }
    public string Preview { get; }
    public int Skipped { get; }
    public CatalogPlan(Device[] selected,IEnumerable<Device> inventory)
    {
        var entries=selected.Select(d=>(Device:d,Reason:DeviceScope.Skip(d))).ToArray();
        var skipped=entries.Where(x=>x.Reason!="").ToArray();
        Skipped=skipped.Length;
        Groups=entries.Where(x=>x.Reason=="").Select(x=>x.Device)
            .GroupBy(d=>string.Join("|",DriverCatalog.Keys(d).Order(StringComparer.OrdinalIgnoreCase)),StringComparer.OrdinalIgnoreCase)
            .Select(g=>new CatalogGroup(g.ToArray())).ToArray();
        var reasons=skipped.GroupBy(x=>x.Reason).Select(g=>$"跳过 {g.Count()} 项 · {g.Key}");
        var parents=skipped.Select(x=>x.Device.ParentId).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var links=inventory.Where(d=>parents.Contains(d.Id)).Select(d=>$"关联设备 · {d.Name}（全部设备搜索 {d.Id}）");
        Preview=string.Join("\n",new[]{$"选择 {selected.Length} 个实例，可查询 {Groups.Length} 个型号。"}
            .Concat(reasons).Concat(links));
    }

    public CatalogGroup[] Pending()=>Groups.Where(g=>!g.Completed || g.Error!=null).ToArray();
    public string Summary=>$"有候选 {Groups.Count(g=>g.Matches.Count>0)} · 未命中 {Groups.Count(g=>g.Completed && g.Error==null && g.Matches.Count==0)} · 失败 {Groups.Count(g=>g.Error!=null)}（型号） · 跳过 {Skipped} 个实例";
}
