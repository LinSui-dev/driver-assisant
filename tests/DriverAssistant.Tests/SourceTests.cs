using Xunit;
using System.IO;
namespace DriverAssistant.Tests;
public class SourceTests {
    static Device Mock(string id)=>new("id","test","Net",[id],"","","",28);
    const string Wifi=@"PCI\VEN_8086&DEV_4D40&SUBSYS_02948086";
    [Fact] public void Platform(){
        var inf=$"[Device.NTamd64.10.0...22000]\n%x%=install,{Wifi}";
        Assert.Null(Sources.Model(inf,Mock(Wifi),19045));
        Assert.Null(Sources.Model(inf.Replace("amd64","arm64"),Mock(Wifi),26000));
        Assert.Null(Sources.Model(inf,Mock(Wifi+"2"),26000));
        Assert.Equal(Wifi,Sources.Model(inf,Mock(Wifi),26000));
    }
    [Fact] public async Task Reject(){
        var source=IntelPackage.Wifi with{Url="invalid"};
        await Assert.ThrowsAsync<InvalidDataException>(()=>source.Download(new Progress<string>()));
        var temp=Path.GetTempFileName();
        try{
            File.WriteAllText(temp,"invalid");
            Assert.False(Sources.Signed(temp));
            Assert.Throws<InvalidDataException>(()=>Sources.Match(temp,Mock(Wifi)));
        }finally{File.Delete(temp);}
    }
    [IntelFact] [Trait("Category","Intel")] public void OfficialWired(){
        var file=Environment.GetEnvironmentVariable("DA_WIRED");
        Assert.NotNull(file);
        Assert.NotEmpty(Sources.Match(file,Mock(@"PCI\VEN_8086&DEV_153A")));
    }
    [IntelFact] [Trait("Category","Intel")] public void OfficialWifi(){
        var file=Environment.GetEnvironmentVariable("DA_WIFI");
        Assert.NotNull(file);
        Assert.NotEmpty(Sources.Match(file,Mock(Wifi)));
    }
}
public class IntelFactAttribute:FactAttribute{
 public IntelFactAttribute(){if(Environment.GetEnvironmentVariable("DA_WIFI")==null||Environment.GetEnvironmentVariable("DA_WIRED")==null)Skip="Set DA_WIFI and DA_WIRED to Intel ZIP files";}
}