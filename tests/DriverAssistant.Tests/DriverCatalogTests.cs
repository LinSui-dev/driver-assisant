using System.IO;
using System.Threading;
using Xunit;
namespace DriverAssistant.Tests;
public class DriverCatalogTests
{
    sealed class LocalCatalogFactAttribute:FactAttribute {
        public LocalCatalogFactAttribute(){
            if(Environment.GetEnvironmentVariable("DA_LOCAL_CATALOG")!="1")Skip="Requires explicit local model lookup";
        }
    }
    [LocalCatalogFact] public async Task UnboundDeviceLiveCatalog(){
        // Simulate a missing binding without touching any installed device.
        var missing=new Device("local-only","未知设备","未知",
            [@"USB\VID_8087&PID_0026&REV_0002",@"USB\VID_8087&PID_0026"],"","","",28);
        Matching.Apply(missing,[],null);
        Assert.False(missing.HasUpdate);
        var plan=CatalogPlan.Automatic([missing]);
        var group=Assert.Single(plan.Pending());
        var catalog=new DriverCatalog();
        using var limit=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        await group.Query((d,token)=>catalog.Find(d,Environment.OSVersion.Version.Build,token),limit.Token);
        Assert.Null(group.Error);
        Assert.NotEmpty(group.Matches);
        Console.WriteLine("Matched IDs: "+string.Join(", ",group.Matches.Select(m=>m.Id)));
        Assert.Equal("缺少驱动",missing.Status);
        Assert.False(missing.Selected);
        Assert.False(missing.HasUpdate);
        Assert.Empty(new CatalogPlan([missing],[missing]).Pending());
        Console.WriteLine($"Verified unbound device: {group.Matches.Count} candidates");
    }
    [LocalCatalogFact] public async Task LocalCatalogDiagnostics(){
        var inventory=Inventory.Scan();
        var offers=WindowsDrivers.Query();
        foreach(var device in inventory)Matching.Apply(device,offers,null);
        Console.WriteLine($"Offers {offers.Count}, eligible {inventory.Count(d=>d.HasUpdate)}, missing {inventory.Count(d=>d.Code==28)}");
        var plan=CatalogPlan.Automatic(inventory);
        Console.WriteLine($"Inventory {inventory.Count}, visible {inventory.Count(DeviceScope.Managed)}, groups {plan.Groups.Length}");
        using var limit=new CancellationTokenSource(TimeSpan.FromMinutes(10));
        var catalog=new DriverCatalog{Waiting=seconds=>{if(seconds%30==0)Console.WriteLine($"Paused {seconds}");}};
        foreach(var group in plan.Groups){
            await group.Query((d,t)=>catalog.Find(d,Environment.OSVersion.Version.Build,t),limit.Token);
            Console.WriteLine($"Probe {group.Members[0].Category} {DriverCatalog.Keys(group.Members[0])[^1]} {group.Matches.Count} {group.Error}");
        }
        Console.WriteLine(plan.Summary);
        Assert.Empty(plan.Pending().Select(g=>g.Error));
    }
    [Fact] public async Task ThrottleLeavesCurrentAndLaterModelsPending(){
        var first=Dev(@"PCI\VEN_8086&DEV_1234");
        var plan=new CatalogPlan([first,Dev(@"PCI\VEN_8086&DEV_4321")],[]);
        Assert.Throws<CatalogThrottledException>(()=>DriverCatalog.Results("<span id='ctl00_catalogBody_searchThrottled'>Wait</span>",26100));
        await Assert.ThrowsAsync<CatalogThrottledException>(()=>plan.Groups[0].Query((d,t)=>throw new CatalogThrottledException(),default));
        Assert.Equal(2,plan.Pending().Length);
        Assert.Empty(first.CatalogSummary);
        Assert.Null(plan.Groups[0].Error);
        Assert.Empty(DriverCatalog.Results("<span id='ctl00_catalogBody_noResultText'></span>",26100));
    }
    [Fact] public async Task BadDetailsDoNotDiscardVerifiedCandidates(){
        var d=Dev(@"PCI\VEN_8086&DEV_1234");
        var good=Guid.NewGuid();
        string Row(Guid id,string version)=>$"<tr id='{id}_R'><td></td><td>Device</td><td>Windows 11 Client</td><td>Drivers</td><td></td><td>{version}</td><td id='{id}_originalSize'>10</td></tr>";
        var search="<table>"+Row(Guid.NewGuid(),"3.0")+Row(good,"2.0")+Row(Guid.NewGuid(),"1.0")+"</table>";
        string details=@"<div><span id='ScopedViewHandler_labelArchitecture_Separator'>Arch:</span>x64</div>
            <div id='driverhwIDs'><div>PCI\VEN_8086&amp;DEV_1234</div></div>";
        var result=await DriverCatalog.FindPages(d,26100,default,(url,_)=>Task.FromResult(
            url.Contains("Search.aspx")?search:url.Contains(good.ToString())?details:"<html>bad</html>"));
        Assert.Equal(good,Assert.Single(result).Item.Id);
        await Assert.ThrowsAsync<InvalidDataException>(()=>DriverCatalog.FindPages(d,26100,default,
            (url,_)=>Task.FromResult(url.Contains("Search.aspx")?search:"bad")));
    }
    static Device Dev(string id)=>new("private-instance","Example","Net",[id],"","1.0","",0);

    [Fact] public void MissingRevisionDoesNotAuthorizeRevisionSpecificDownload(){
        const string html=@"<div><span id='ScopedViewHandler_labelArchitecture_Separator'>Arch:</span>x64</div>
            <div id='driverhwIDs'><div>USB\VID_8087&amp;PID_0026&amp;REV_0002</div></div>";
        Assert.Null(DriverCatalog.MatchDetails(html,Dev(@"USB\VID_8087&PID_0026")));
        Assert.NotNull(DriverCatalog.MatchDetails(html,Dev(@"USB\VID_8087&PID_0026&REV_0002")));
    }
    [Fact] public void KeySafety(){
        var revisions=Dev(@"PCI\VEN_8086&DEV_9A49") with {
            Hardware=[@"PCI\VEN_8086&DEV_9A49&SUBSYS_14821025&REV_01",@"PCI\VEN_8086&DEV_9A49&REV_01"]};
        Assert.Contains(@"PCI\VEN_8086&DEV_9A49",DriverCatalog.Keys(revisions));
        Assert.Equal(@"PCI\VEN_8086&DEV_9A49 Windows 11",DriverCatalog.Searches(revisions,26100).First());
        Assert.Equal(new[]{@"PCI\VEN_8086&DEV_9A49&SUBSYS_14821025&REV_01",@"PCI\VEN_8086&DEV_9A49&SUBSYS_14821025",@"PCI\VEN_8086&DEV_9A49"},
            DriverCatalog.Keys(Dev(@"PCI\VEN_8086&DEV_9A49&SUBSYS_14821025&REV_01")));
        Assert.Empty(DriverCatalog.Keys(Dev(@"SWD\USER_ID")));
        Assert.Empty(DriverCatalog.Keys(Dev(@"USB\VID_0001&PID_0002\private")));
        Assert.Empty(DriverCatalog.Keys(Dev(@"ROOT\GENERIC")));
    }
    [Fact] public void RejectCrossModelAndPlatform(){
        string html=@"<div><span id='ScopedViewHandler_labelArchitecture_Separator'>Arch:</span>AMD64</div>
            <div id='driverhwIDs'><div>pci\ven_8086&amp;dev_1234&amp;subsys_11111111</div></div>";
        var right=Dev(@"PCI\VEN_8086&DEV_1234&SUBSYS_11111111");
        Assert.NotNull(DriverCatalog.MatchDetails(html,right));
        Assert.Null(DriverCatalog.MatchDetails(html.Replace("AMD64","ARM64"),right));
        Assert.Null(DriverCatalog.MatchDetails(html,Dev(@"PCI\VEN_8086&DEV_1234&SUBSYS_22222222")));
        Assert.False(DriverCatalog.ProductMatches("Windows 11 Client, version 24H2 and later",22631));
        Assert.False(DriverCatalog.ProductMatches("Windows 11 Client",19045));
    }
    [Fact] public void DownloadGuard(){
        string page="downloadInformation[0].files[0].url = 'https://catalog.s.download.windowsupdate.com/file.cab';\n"+
        "downloadInformation[0].files[0].sha256 = '"+Convert.ToBase64String(new byte[32])+"';";
        Assert.Equal(32,DriverCatalog.ReadFile(page).Digest.Length);
        Assert.Throws<InvalidDataException>(()=>DriverCatalog.ReadFile(page.Replace(".com/",".com.invalid/")));
        Assert.Throws<InvalidDataException>(()=>DriverCatalog.ReadFile(page.Replace("sha256","sha1")));
        Assert.Throws<InvalidDataException>(()=>DriverCatalog.ReadFile(page.Replace(".cab",".exe")));
    }
    [LiveFact] public async Task CatalogProbe(){
        using var limit=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var catalog=new DriverCatalog();
        var all=new List<CatalogItem>();
        foreach(string model in new[]{@"PCI\VEN_8086&DEV_A0A3",@"USB\VID_8087&PID_0026&REV_0002",@"PCI\VEN_10EC&DEV_8168&SUBSYS_337517AA&REV_1B",@"PCI\VEN_10DE&DEV_2684&SUBSYS_51011028",@"PCI\VEN_8086&DEV_9A49&SUBSYS_14821025"}){
            var found=await catalog.Find(Dev(model),model.Contains("8086")?19045:26200,limit.Token);
            Console.WriteLine($"{model} matches {found.Count} {found.FirstOrDefault().Item}");
            all.AddRange(found.Select(x=>x.Item));
        }
        Assert.NotEmpty(all);
        var small=all.MinBy(x=>x.Bytes)!;
        var file=await DriverCatalog.Resolve(small.Id,limit.Token);
        Console.WriteLine($"Resolved {small.Title} {file.Url.Host} {small.Bytes}");
        if(small.Bytes<=10_000_000){
            var tmp=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".cab");
            try{
                await DriverCatalog.Download(small,tmp,new Progress<long>(),limit.Token);
                Assert.Equal(small.Bytes,new FileInfo(tmp).Length);
                Console.WriteLine("Verified SHA-256 and size");
            }finally{File.Delete(tmp);}
        }
    }
}
