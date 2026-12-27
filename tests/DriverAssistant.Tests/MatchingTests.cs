using Xunit;
using System.IO;
namespace DriverAssistant.Tests;
public class MatchingTests
{
    const string Gpu=@"PCI\VEN_10DE&DEV_1234";
    static Device Display(string id)=>new(id,"Display","Display",[Gpu],"Vendor","1.0","oem1.inf",0);
    static readonly Offer Update=new("update","Vendor - Display - 2.0","2.0",[Gpu],500);
    [Fact] public void MissingWithoutClassOrBoundVersionCanReceiveAnOffer(){
        var d=Display("missing") with {Category="未知",Version="",Inf="",Provider="",Code=28};
        Matching.Apply(d,[],null);
        Assert.Equal("缺少驱动",d.Status);
        Assert.Single(CatalogPlan.Automatic([d]).Groups);
        Matching.Apply(d,[Update],null);
        Assert.True(d.HasUpdate);
        Assert.Equal("2.0",d.ResultLabel);
        Assert.Empty(CatalogPlan.Automatic([d]).Groups);
        Assert.False(d.Selected);
        d.Selected=true;
        Assert.Empty(Assert.Single(WorkItem.Plan([d])).Reason);
    }
    [Fact] public void MatchAnyClass(){
        var d=Display("1");
        Assert.Equal(Update.Key,Matching.Find(d,[Update])?.Key);
        Assert.Null(Matching.Find(d,[Update with{Firmware=true}]));
        Assert.Null(Matching.Find(d,[Update with{Version="0.5"}]));
        Assert.Null(Matching.Find(d,[Update with{Version=""}]));
        Assert.Equal("2.0",Matching.VersionFromTitle(Update.Title));
        Assert.Null(Matching.Find(d with{Code=22},[Update]));
        Matching.Apply(d,[],"服务不可用");
        Assert.Equal("未查询",d.Available);
    }
    [Theory]
    [InlineData(@"PCI\VEN_8086&DEV_4D40&SUBSYS_02948086","Wifi")]
    [InlineData(@"PCI\VEN_8086&DEV_153A","Wired")]
    public void IntelWithoutManualChoice(string id,string key){
        var d=Display("1") with {Hardware=[id],Category="Net",Code=28,Inf="",Version=""};
        Assert.Equal(key,Matching.Find(d,[])?.Key);
    }
    [Fact] public void NoPartialTargets(){
        var a=Display("1");var b=Display("2");
        Assert.Throws<InvalidOperationException>(()=>BatchRules.Check(Update,[Target.From(a)],[a,b]));
        var set=BatchRules.Check(Update,[Target.From(a),Target.From(b)],[a,b]);
        Assert.Equal(2,set.Length);
        Assert.Throws<IOException>(()=>BatchRules.Protect(set,_=>throw new IOException()));
    }
    [Fact] public void SharedUpdateRequiresAllInstancesAndDownloadsOnce(){
        var a=Display("1") with {Selected=true};
        var b=Display("2");
        foreach(var d in new[]{a,b})Matching.Apply(d,[Update],null);
        Assert.NotEmpty(Assert.Single(WorkItem.Plan([a,b])).Reason);
        b.Selected=true;
        var job=Assert.Single(WorkItem.Plan([a,b]));
        Assert.Empty(job.Reason);
        Assert.Equal(2,job.Members.Length);
        Assert.Equal(500,job.Package!.Bytes);
        int backups=0;
        BatchRules.Protect(job.Members,_=>backups++);
        Assert.Equal(2,backups);
    }
    [Fact] public void MissingAndUnbackable(){
        var first=Display("1") with {Version="",Inf="",Code=28,Selected=true};
        Matching.Apply(first,[Update],null);
        Assert.Empty(Assert.Single(WorkItem.Plan([first])).Reason);
        BatchRules.Protect([first],_=>Assert.Fail("No previous package"));
        var inbox=Display("2") with {Inf="display.inf",Selected=true};
        Matching.Apply(inbox,[Update],null);
        Assert.NotEmpty(Assert.Single(WorkItem.Plan([inbox])).Reason);
    }
    [Fact] public void FirmwareDoesNotInstall(){
        var firmware=Display("test") with {Category="Firmware",Selected=true};
        Matching.Apply(firmware,[Update with {Firmware=true}],null);
        Assert.False(firmware.HasUpdate);
        Assert.NotEmpty(Assert.Single(WorkItem.Plan([firmware])).Reason);
    }
    [LiveFact] public void WindowsUpdateReadOnly(){
        var drivers=WindowsDrivers.Query();
        Assert.All(drivers,x=>Assert.NotEmpty(x.Ids));
        var devices=Inventory.Scan();
        Assert.NotEmpty(devices);
        foreach(var d in devices)Matching.Apply(d,[],"未联网");
        var offline=devices.Count(DeviceScope.Managed);
        foreach(var d in devices)Matching.Apply(d,drivers,null);
        Assert.All(devices.Where(x=>x.Code!=0 || x.HasUpdate),d=>Assert.True(DeviceScope.Managed(d)));
        Console.WriteLine("Visible classes: "+string.Join(", ",devices.Where(DeviceScope.Managed)
            .GroupBy(d=>d.Category).Select(g=>$"{g.Key}={g.Count()}")));
        Assert.DoesNotContain(devices,d=>d.Selected);
        Console.WriteLine($"Scope total={devices.Count}, offline simulation={offline}, online={devices.Count(DeviceScope.Managed)}, offers={drivers.Count}");
        Assert.All(devices,d=>Assert.False(string.IsNullOrWhiteSpace(d.SourceInfo)));
        Console.WriteLine("Windows Update: "+drivers.Count+" / "+string.Join(", ",devices.GroupBy(x=>x.Available).Select(x=>$"{x.Key}={x.Count()}")));
        Console.WriteLine("OEM: "+Matching.SupportPage());
    }
}
public class LiveFactAttribute:FactAttribute{
    public LiveFactAttribute(){if(Environment.GetEnvironmentVariable("DA_LIVE")!="1")Skip="Set DA_LIVE=1 for Windows Update";}
}
