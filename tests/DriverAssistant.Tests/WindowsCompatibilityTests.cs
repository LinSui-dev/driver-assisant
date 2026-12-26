using Xunit;
using System.IO;
using System.Reflection;
namespace DriverAssistant.Tests;
public class WindowsCompatibilityTests
{
    [Fact]
    public void ExistingDriverCanBeEnumeratedWithoutInstallation()
    {
        var method=typeof(Device).Assembly.GetType("DriverAssistant.DeviceInstall")!.GetMethod("Bind")!;
        var errors=new List<string>();
        foreach(var d in Inventory.Scan().Where(x=>x.Code==0 && Version.TryParse(x.Version,out _) && x.Inf.Length>0).Take(12)){
            var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"INF",d.Inf);
            if(!File.Exists(path))continue;
            try{
                Assert.False((bool)method.Invoke(null,[d.Id,path,d.Version,true])!);
                return;
            }catch(TargetInvocationException ex){errors.Add(ex.InnerException!.Message);}
        }
        Assert.Fail(string.Join(" / ",errors));
    }
}
