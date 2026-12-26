using Xunit;
namespace DriverAssistant.Tests;
public class GroupingTests {
    [Fact] public void MixedHealthAndSelectionSurviveExpansion(){
        var first=new Device("1","CPU","Processor",[],"Windows","10.0","cpu.inf",0){Selected=true};
        var second=first with {Id="2",Code=10,Selected=false};
        var other=first with {Id="3",Version="11.0"};
        var group=ViewRow.Build([first,second,other],[],false).ToArray();
        Assert.Equal(2,group.Length);
        Assert.Equal("处理器",group[0].Category);
        Assert.Null(group[0].Checked);
        Assert.Equal("1 项需关注",group[0].Status);
        var opened=ViewRow.Build([first,second],[group[0].Key],true).ToArray();
        Assert.Equal(3,opened.Length);
        Assert.Equal("Processor",opened[0].Category);
        Assert.True(opened[1].Checked);
        Assert.False(opened[2].Checked);
    }
}
