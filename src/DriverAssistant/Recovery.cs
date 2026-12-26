using System.Diagnostics;
using System.Text.Json;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.RegularExpressions;
namespace DriverAssistant;

public record Backup(string Id,string Inf,string Version,string Relative,Dictionary<string,string> Files);
public static class Recovery
{
    public static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DriverAssistantBackups");
    public static bool Exportable(string inf)=>Regex.IsMatch(inf,@"^oem[0-9]+\.inf\z",RegexOptions.IgnoreCase);
    public static Dictionary<string,string> Hashes(string folder){
        var hashes=new Dictionary<string,string>();
        foreach(var file in Directory.EnumerateFiles(folder,"*",SearchOption.AllDirectories)){
            using var input=File.OpenRead(file);
            hashes.Add(Path.GetRelativePath(folder,file),Convert.ToHexString(SHA256.HashData(input)));
        }
        return hashes;
    }
    public static void Verify(string folder,Backup manifest){
        var now=Hashes(folder);
        if(!now.ContainsKey(manifest.Relative)||now.Count!=manifest.Files.Count||
            manifest.Files.Any(x=>!now.TryGetValue(x.Key,out var value)||value!=x.Value))
            throw new InvalidDataException("备份文件缺失或已变更。");
    }
    public static IEnumerable<(string Key,Backup Info)> History(string id){
        if(!Directory.Exists(Root))yield break;
        foreach(var dir in Directory.GetDirectories(Root).OrderDescending()){
            var path=Path.Combine(dir,"backup.json");
            if(!File.Exists(path))continue;
            var info=JsonSerializer.Deserialize<Backup>(File.ReadAllText(path));
            if(info?.Id==id)yield return(Path.GetFileName(dir),info);
        }
    }
    internal static void Save(Device d){
        if(!Exportable(d.Inf))throw new InvalidOperationException("当前驱动不是可导出的第三方 OEM 包，已暂停。");
        var dir=Path.Combine(Root,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));
        var files=Path.Combine(dir,"files");
        Directory.CreateDirectory(files);
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"pnputil.exe")){
            UseShellExecute=false,CreateNoWindow=true,ArgumentList={"/export-driver",d.Inf,files}};
        using var p=Process.Start(start)!;
        p.WaitForExit();
        if(p.ExitCode!=0)throw new IOException($"导出失败 ({p.ExitCode})");
        var inf=Directory.GetFiles(files,"*.inf",SearchOption.AllDirectories).Single();
        if(!Directory.EnumerateFiles(files,"*.cat",SearchOption.AllDirectories).Any(Sources.Signed))
            throw new IOException("导出包无可信签名。");
        var manifest=new Backup(d.Id,d.Inf,d.Version,Path.GetRelativePath(files,inf),Hashes(files));
        Verify(files,manifest);
        File.WriteAllText(Path.Combine(dir,"backup.json"),JsonSerializer.Serialize(manifest));
    }
    public static Device Current(string id)=>Inventory.Scan().Single(x=>x.Id==id);
    public static int Execute(string[] args){
        if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("需要管理员权限。");
        if(args.Length!=7)throw new ArgumentException();
        if(args[1]=="windows"){
            Directory.CreateDirectory(Root);
            if((File.GetAttributes(Root)&FileAttributes.ReparsePoint)!=0)throw new IOException("备份路径无效。");
            return WindowsDrivers.Install(args[2],args[3]);
        }
        var d=Current(args[2]);
        if(d.Version!=args[3]||d.Inf!=args[4])throw new InvalidOperationException("驱动已变动，请重新扫描。");
        Directory.CreateDirectory(Root);
        if((File.GetAttributes(Root)&FileAttributes.ReparsePoint)!=0)throw new IOException("备份路径无效。");
        var action=args[1];
        var work=Path.Combine(Root,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try{
            string inf="",version="";
            if(action=="restore"){
                var previous=History(d.Id).Single(x=>x.Key==args[5]);
                var files=Path.Combine(Root,previous.Key,"files");
                Verify(files,previous.Info);
                inf=Path.Combine(files,previous.Info.Relative);
                version=previous.Info.Version;
            }else if(action=="install"){
                if(!Path.IsPathFullyQualified(args[5]) || args[5].StartsWith(@"\\"))
                    throw new IOException("请从本地磁盘导入。");
                var candidate=Sources.Match(args[5],d,work,args[6]).Single();
                inf=Path.Combine(work,Path.GetFileName(candidate.Entry));
                version=candidate.Version;
                if(Version.TryParse(d.Version,out var old) && old>Version.Parse(version))
                    throw new InvalidOperationException("拒绝降级，请通过备份恢复旧版。");
            }else if(action!="backup")throw new ArgumentException();
            if(action!="backup"){
                if(d.Code==22)throw new InvalidOperationException("设备已禁用，请先确认设备状态。");
                DeviceInstall.Bind(d.Id,inf,version,true);
            }
            var first=d.Code==28 && d.Inf=="" && d.Version=="";
            var wording=action switch{"restore"=>"恢复","backup"=>"备份",_=>"安装"};
            if(MessageBox.Show($"{wording} · {d.Name}\n{d.Id}\n当前 {d.Version}  {d.Inf}\n目标 {version}\n"+
                (first?"首次安装，无旧驱动可备份。":"将先备份当前驱动。")+"\n确认继续？","驱动助手 · 管理员确认",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return 2;
            if(!first || action=="backup")Save(d);
            if(action=="backup")return 0;
            var check=Current(d.Id);
            if(check.Inf!=d.Inf||check.Version!=d.Version||check.Code!=d.Code)throw new IOException("设备状态变化，已暂停。");
            if(DeviceInstall.Bind(d.Id,inf,version))return 3;
            var after=Current(d.Id);
            return after.Code==0 && after.Version==version ? 0:4;
        }finally{Directory.Delete(work,true);}
    }
}
