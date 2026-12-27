using Xunit;

namespace DriverAssistant.Tests;
public class ScopeTests
{
    [Fact] public async Task MissingFirstEvenWithoutBindingAndReuseWithoutInstall(){
        var missing=Net with {Id="missing",Category="未知",Code=28,Inf="",Version="",Hardware=[@"PCI\VEN_1234&DEV_0001"]};
        var noKey=missing with {Id="nosafeid",Hardware=[]};
        var offered=Net with {Id="offered",HasUpdate=true};
        var inventory=new List<Device>{Net,Cpu(),offered,noKey,missing};
        var plan=CatalogPlan.Automatic(inventory);
        Assert.Equal(2,plan.Groups.Length);
        Assert.Same(missing,plan.Groups[0].Members[0]);
        Assert.Equal("缺少型号 ID",noKey.ResultLabel);
        var candidate=new CatalogItem(Guid.NewGuid(),"Driver","Windows 11",new Version(2,0),123);
        await plan.Groups[0].Query((d,_)=>Task.FromResult(new List<(CatalogItem,string)>{(candidate,d.Hardware[0])}),default);
        Assert.Equal("缺少驱动",missing.Status);
        Assert.Contains("目录",missing.ResultLabel);
        Assert.False(missing.HasUpdate);
        Assert.False(missing.Selected);
        missing.Selected=true;
        Assert.Contains("候选包",Assert.Single(WorkItem.Plan(inventory)).Reason);
        var manual=new CatalogPlan([missing],inventory);
        Assert.Empty(manual.Pending());
        Assert.Equal(candidate,Assert.Single(manual.Groups[0].Matches).Item);
        Assert.Single(CatalogPlan.Automatic(inventory).Groups);
        await plan.Groups[1].Query((_,_)=>Task.FromResult(new List<(CatalogItem,string)>()),default);
        Assert.Empty(CatalogPlan.Automatic(inventory).Groups);
    }
    [Theory]
    [InlineData("HIDClass","input.inf")]
    [InlineData("HIDClass","mtconfig.inf")]
    [InlineData("System","ChargeArbitration.inf")]
    [InlineData("System","compositebus.inf")]
    [InlineData("PrintQueue","printqueue.inf")]
    [InlineData("Net","netrasa.inf")]
    [InlineData("UCM","ucmucsiacpiclient.inf")]
    [InlineData("SoftwareComponent","oem42.inf")]
    public void AuxiliaryDevicesReturnWhenActionable(string category,string inf){
        var d=Cpu() with {Category=category,Inf=inf};
        Assert.False(DeviceScope.Managed(d));
        Assert.Contains("仅在全部设备",DeviceScope.Explain(d,[d]));
        foreach(int code in new[]{28,22,14,10,-1})Assert.True(DeviceScope.Managed(d with {Code=code}));
        Assert.True(DeviceScope.Managed(d with {HasUpdate=true}));
        Assert.True(DeviceScope.Managed(d with {Inf=""}));
    }

    [Fact] public void RootAndInputDoNotHideRealFailuresOrPhysicalAdapters(){
        var root=Cpu() with {Id=@"HTREE\ROOT\0",Category="未知",Inf="",Version=""};
        Assert.False(DeviceScope.Managed(root));
        Assert.Equal("正常",root.Status);
        Matching.Apply(root,[],null);
        Assert.Equal("系统管理",root.Available);
        Assert.True(DeviceScope.Managed(root with {Id=@"ROOT\UNKNOWN\0"}));
        Assert.True(DeviceScope.Managed(root with {Code=28}));
        var pad=Net with {Category="Mouse",Provider="ELAN",Hardware=[@"HID\VID_1234&PID_1234"]};
        Assert.False(DeviceScope.Managed(pad));
        Assert.Empty(DeviceScope.Skip(pad));
        Assert.False(DeviceScope.Managed(Net with {Id=@"ROOT\NET\001"}));
        Assert.False(DeviceScope.Managed(Net with {Category="System"}));
        Assert.True(DeviceScope.Managed(Net with {Category="System",Code=28}));
        Assert.True(DeviceScope.Managed(Net with {Category="System",HasUpdate=true}));
        foreach(var category in new[]{"Net","Display","MEDIA","Bluetooth","SCSIAdapter"})
            Assert.True(DeviceScope.Managed(Net with {Category=category,Available="无推送"}));
    }
    static Device Cpu() => new("cpu","CPU","Processor",[],"Microsoft","1.0","cpu.inf",0);
    static Device Net => Cpu() with {Id="net",Category="Net",Hardware=[@"PCI\VEN_1234&DEV_1234"],Inf="oem1.inf"};
    [Fact] public void RolesAndExceptions(){
        var camera=Cpu() with {Category="Camera",Inf="usbvideo.inf",Hardware=[@"USB\VID_1234&PID_1234"]};
        var mic=Cpu() with {Category="AudioEndpoint",Inf="audioendpoint.inf",ParentId="sound"};
        var sound=Net with {Category="MEDIA",Id="sound",Name="Audio"};
        Assert.Contains("Audio",DeviceScope.Explain(mic,[sound]));
        foreach(var d in new[]{Cpu(),camera,mic,Cpu() with {Category="MEDIA",Inf="usbaudio2.inf"}}){
            Assert.False(DeviceScope.Managed(d));
            foreach(int code in new[]{28,22,14,10,-1})Assert.True(DeviceScope.Managed(d with {Code=code}));
            Assert.True(DeviceScope.Managed(d with {HasUpdate=true}));
        }
        foreach(var d in new[]{Net,Net with {Category="Bluetooth"},sound,camera with {Provider="OEM",Inf="oem2.inf"},Cpu() with {Inf=""}})
            Assert.True(DeviceScope.Managed(d));
        Assert.Equal("待确认",(Cpu() with {Category="未知"}).Status);
        Assert.Equal("缺少驱动",(camera with {Code=28}).Status);
        camera.HasUpdate=true;
        Assert.Empty(DeviceScope.Skip(camera));
        Assert.False(camera.Selected);
    }

    [Fact] public void HiddenPeerBlocksPackage(){
        var net=Net;
        net.Selected=true;
        net.Offer=new("id","Driver","2.0",net.Hardware,1);
        var hidden=Cpu() with {Hardware=net.Hardware};
        Assert.False(DeviceScope.Managed(hidden));
        Assert.Contains("全部设备",Assert.Single(WorkItem.Plan([net,hidden])).Reason);
        Assert.False(hidden.Selected);
    }

    [Fact] public async Task SharedKeysRequireSharedResultId(){
        var first=Net;
        var key=first.Hardware[0];
        var specific=key+"&CC_0200";
        var second=first with {Id="second"};
        first=first with {Hardware=[specific,key]};
        var group=Assert.Single(new CatalogPlan([first,second],[]).Groups);
        var item=new CatalogItem(Guid.NewGuid(),"Driver","Win11",new Version(2,0),1);
        await group.Query((_,_)=>Task.FromResult(new List<(CatalogItem,string)>{(item,specific),(item,key)}),default);
        Assert.Equal(key,Assert.Single(group.Matches).Id);
    }

    [Fact] public async Task QueryOnlyEligibleModelsAndRetryErrors(){
        int calls=0;
        var cpu=Cpu();
        var net=Net;
        var other=net with {Id="2",Hardware=[@"USB\VID_0001&PID_0001"]};
        var mic=cpu with {Category="AudioEndpoint",Inf="audioendpoint.inf"};
        var unknown=cpu with {Category="未知",Code=28};
        var firmware=net with {Category="Firmware"};
        var empty=new CatalogPlan([cpu],[]);
        Task<List<(CatalogItem,string)>> Find(Device d,CancellationToken token){
            calls++;
            if(d==other && calls==2)throw new TimeoutException();
            return Task.FromResult(new List<(CatalogItem,string)>());
        }
        foreach(var g in empty.Pending())await g.Query(Find,default);
        Assert.Equal(0,calls);
        var plan=new CatalogPlan([mic,unknown,net,net with {Id="copy"},firmware,other],[]);
        Assert.Equal(3,plan.Skipped);
        Assert.Contains("音频端点",plan.Preview);
        Assert.Contains("型号标识",plan.Preview);
        Assert.Contains("固件",plan.Preview);
        foreach(var g in plan.Pending())await g.Query(Find,default);
        Assert.Equal(2,calls);
        Assert.Equal("目录未命中",net.CatalogSummary);
        Assert.Equal("目录查询失败",other.CatalogSummary);
        Assert.Equal("正常",other.Status);
        await Assert.Single(plan.Pending()).Query(Find,default);
        Assert.Equal(3,calls);
        Assert.Empty(plan.Pending());
    }
}
