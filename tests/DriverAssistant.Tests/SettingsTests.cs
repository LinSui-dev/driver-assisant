using Xunit;
namespace DriverAssistant.Tests;
public class SettingsTests{
 [Fact] public void Defaults(){
    var p=new Preferences();
    Assert.True(p.Resident);
    Assert.False(p.Startup);
    Assert.False((p with {Resident=false}).Startup);
 }
}
