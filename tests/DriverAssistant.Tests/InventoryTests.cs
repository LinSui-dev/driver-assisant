using Xunit;
namespace DriverAssistant.Tests;
public class InventoryTests {
 [Theory]
 [InlineData(28,"缺少驱动")]
 [InlineData(22,"已禁用")]
 [InlineData(0,"待确认")]
 [InlineData(10,"异常 (10)")]
 public void Status(int code,string expected){
    var d=new Device("1","同名","",[],"","","",code);
    Assert.Equal(expected,d.Status);
    var other=d with {Id="2"};
    d.Selected=true;
    Assert.False(other.Selected);
 }
 [Fact] public void Scan(){
    var rows=Inventory.Scan();
    Assert.NotEmpty(rows);
    Assert.Equal(rows.Count,rows.Select(x=>x.Id).Distinct().Count());
 }
}