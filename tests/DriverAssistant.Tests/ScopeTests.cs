using Xunit;

namespace DriverAssistant.Tests;
public class ScopeTests
{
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
