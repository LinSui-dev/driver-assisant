using System.IO;
using System.Threading;
using Xunit;
namespace DriverAssistant.Tests;
public class DriverCatalogTests
{
    static Device Dev(string id)=>new("private-instance","Example","Net",[id],"","1.0","",0);

    [Fact] public void KeySafety(){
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
