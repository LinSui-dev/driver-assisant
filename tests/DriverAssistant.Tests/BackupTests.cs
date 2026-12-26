using Xunit;
using System.IO;
namespace DriverAssistant.Tests;
public class BackupTests {
 [Theory]
 [InlineData("oem21.inf",true)]
 [InlineData("invalid",false)]
 [InlineData("net.inf",false)]
 public void ThirdParty(string inf,bool expected)=>Assert.Equal(expected,Recovery.Exportable(inf));
 [Fact] public void ModifiedBackup(){
    var dir=Directory.CreateTempSubdirectory();
    try{
        var file=Path.Combine(dir.FullName,"test.inf");
        File.WriteAllText(file,"original");
        var snapshot=new Backup("device","oem1.inf","1.0","test.inf",Recovery.Hashes(dir.FullName));
        Recovery.Verify(dir.FullName,snapshot);
        File.WriteAllText(file,"changed");
        Assert.Throws<InvalidDataException>(()=>Recovery.Verify(dir.FullName,snapshot));
        File.Delete(file);
        Assert.Throws<InvalidDataException>(()=>Recovery.Verify(dir.FullName,snapshot));
    }finally{dir.Delete(true);}
 }
}
