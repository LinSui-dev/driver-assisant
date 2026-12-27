using Xunit;
namespace DriverAssistant.Tests;

public class SupportTests
{
    static Device Adapter()=>new("test","Wireless","Net",[@"PCI\VEN_8086&DEV_A0F0&SUBSYS_00748086"],"Intel","24.90.0.3","oem1.inf",0);
    [Fact] public void SupportDestinationsAreIndependent(){
        var wifi=Adapter();
        Assert.Equal(IntelPackage.Wifi.Site,Matching.DevicePage(wifi));
        Assert.Equal("https://www.acer.com/us-en/support/product-support/SF314-510G/downloads",Matching.ComputerPage("Acer","Swift SF314-510G"));
        Assert.Equal("https://www.acer.com/us-en/support/drivers-and-manuals",Matching.ComputerPage("Acer","Unknown"));
        Assert.Contains("catalog.update.microsoft.com",Matching.CatalogPage(wifi));
        Assert.Contains("%26SUBSYS",Matching.CatalogPage(wifi));
        var gpu=wifi with{Hardware=[@"PCI\VEN_10DE&DEV_1111"]};
        Assert.Contains("nvidia.com",Matching.DevicePage(gpu));
    }
    [Theory]
    [InlineData("24.90.0.3","版本相同",false)]
    [InlineData("25.0.0.1","本机较新",false)]
    [InlineData("21.0.0.1","24.90.0.3",true)]
    public void IntelResults(string installed,string label,bool update){
        var d=Adapter() with{Version=installed,Selected=true};
        Matching.Apply(d,[],null);
        Assert.Equal(label,d.Available);
        Assert.Equal(update,d.HasUpdate);
        if(!update)Assert.Equal(d.SkipReason,WorkItem.Plan([d]).Single().Reason);
    }
    [Fact] public void SeparateMissingAndUnmatched(){
        var d=Adapter() with{Hardware=["test"]};
        Matching.Apply(d,[],null);
        Assert.Equal("无推送",d.Available);
        var missing=d with{Code=28};
        Matching.Apply(missing,[],null);
        Assert.Equal("无自动安装包",missing.Available);
        var unknown=d with{Hardware=[]};
        Matching.Apply(unknown,[],null);
        Assert.Equal("缺少 ID",unknown.Available);
    }
}
