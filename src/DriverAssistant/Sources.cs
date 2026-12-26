using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace DriverAssistant;

public record Candidate(string Zip,string Entry,string Version,string Digest,string Model);
public record IntelPackage(string Label,string Page,string Url,string Digest)
{
    public static readonly IntelPackage Wifi=new("Intel 无线 24.90.0","18231/intel-proset-wireless-software-and-wi-fi-drivers-for-it-administrators","933046/WiFi-24.90.0-Driver64-Win10-Win11.zip","692f884d56e77c7275d42085c93af41b62d426f2044e20612f1de762d969b7eb598cb20251306ec2018e0496b4ff59b4e0834302fa4158f8998d060f575b0dd0");
    public static readonly IntelPackage Wired=new("Intel 有线 31.4","15084/intel-ethernet-adapter-complete-driver-pack","935450/Release_31_4.zip","4ae7d86bfa44ec22854b0632e626d4d6323ad4c505741d39ac8acd947350d0f63362fbe64e652d84858126b7dbd029e3e1a367b200435b1196942a127c0e567b");
    public string Site=>"https://www.intel.com/content/www/us/en/download/"+Page+".html";
    public string Link=>"https://downloadmirror.intel.com/"+Url;
    static readonly HttpClient Client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(20)};
    public async Task<string> Download(IProgress<string> progress){
        if(this!=Wifi && this!=Wired)throw new InvalidDataException("来源未授权");
        var page=await Client.GetStringAsync(Site);
        if(!page.Contains(Link) || !page.Contains(Digest,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("官网版本或校验信息已变动，请等待更新受信目录。");
        var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DriverAssistant","Packages");
        Directory.CreateDirectory(folder);
        var path=Path.Combine(folder,Path.GetFileName(Url));
        if(File.Exists(path) && await Task.Run(()=>Verified(path)))return path;
        var tmp=path+Guid.NewGuid()+".part";
        try{
            using var response=await Client.GetAsync(Link,HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await using var input=await response.Content.ReadAsStreamAsync();
            await using(var output=File.Create(tmp)){
                byte[] buf=new byte[131072];int read;
                using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(30));
                var timer=System.Diagnostics.Stopwatch.StartNew();
                long next=0;
                while((read=await input.ReadAsync(buf,timeout.Token))>0){
                    await output.WriteAsync(buf.AsMemory(0,read));
                    if(output.Position>2L*1024*1024*1024)throw new InvalidDataException("文件超限");
                    if(timer.ElapsedMilliseconds>=next){
                        next=timer.ElapsedMilliseconds+300;
                        progress.Report($"正在下载 {Label} · {output.Position/1048576} / {response.Content.Headers.ContentLength/1048576} MB · {output.Position/1048576.0/Math.Max(.1,timer.Elapsed.TotalSeconds):F1} MB/s");
                    }
                }
            }
            if(!await Task.Run(()=>Verified(tmp)))throw new InvalidDataException("官网包校验失败");
            File.Move(tmp,path,true);
            return path;
        }finally{File.Delete(tmp);}
    }
    bool Verified(string path){
        using var file=File.OpenRead(path);
        return Convert.ToHexStringLower(SHA512.HashData(file))==Digest;
    }
}
public static class Sources
{
    public static bool Internet(){
        try{
            dynamic mgr=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"))!)!;
            return mgr.IsConnectedToInternet;
        }catch{return System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();}
    }
    public static string? Model(string inf,Device d,int build){
        bool eligible=false;
        foreach(var raw in inf.Split('\n')){
            var line=raw.Split(';')[0].Trim();
            if(line.StartsWith('[')){
                var m=Regex.Match(line,@"(?i)\.NTamd64(?:\.10\.0(?:\.(?:1)?\.\.(\d+))?)?\]$");
                eligible=m.Success && (!m.Groups[1].Success || int.Parse(m.Groups[1].Value)<=build);
            }else if(eligible && line.Contains('=')){
                var id=line.Split(',').ElementAtOrDefault(1)?.Trim();
                if(id!=null && id.StartsWith(@"PCI\VEN_8086&DEV_",StringComparison.OrdinalIgnoreCase)
                    && d.Hardware.Contains(id,StringComparer.OrdinalIgnoreCase))return id;
            }
        }
        return null;
    }
    public static bool Signed(string path)=>CatalogTrust.Verify(path);
    public static List<Candidate> Match(string zip,Device d,string? extract=null,string? entry=null){
        using var stream=File.OpenRead(zip);
        var digest=Convert.ToHexStringLower(SHA512.HashData(stream));
        if(digest!=IntelPackage.Wifi.Digest && digest!=IntelPackage.Wired.Digest)
            throw new InvalidDataException("不在 Intel 官方包目录中，请导入指定版本的完整 ZIP。");
        stream.Position=0;
        using var archive=new ZipArchive(stream,ZipArchiveMode.Read);
        var results=new List<Candidate>();
        foreach(var item in archive.Entries.Where(x=>x.Name.EndsWith(".inf",StringComparison.OrdinalIgnoreCase))){
            if(entry!=null && item.FullName!=entry)continue;
            if(!Matching.ClientInf(item.FullName,Environment.OSVersion.Version.Build))continue;
            using var reader=new StreamReader(item.Open());
            var text=reader.ReadToEnd();
            string Field(string name)=>Regex.Match(text,@"(?im)^\s*"+name+@"\s*=\s*([^;\r\n]+)").Groups[1].Value.Trim();
            if(!Field("Class").Equals("Net",StringComparison.OrdinalIgnoreCase))continue;
            var model=Model(text,d,Environment.OSVersion.Version.Build);
            if(model==null)continue;
            var version=Field("DriverVer").Split(',').Last().Trim();
            if(!Version.TryParse(version,out _))continue;
            var dir=item.FullName[..^item.Name.Length];
            var cat=archive.Entries.FirstOrDefault(x=>x.FullName.Equals(dir+Field(@"CatalogFile(?:\.NTamd64)?"),StringComparison.OrdinalIgnoreCase));
            if(cat==null)continue;
            var temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".cat");
            try{
                cat.ExtractToFile(temp);
                if(!Signed(temp))throw new InvalidDataException("驱动目录签名未通过验证。");
            }finally{File.Delete(temp);}
            results.Add(new(zip,item.FullName,version,digest,model));
            if(extract!=null && item.FullName==entry){
                foreach(var part in archive.Entries.Where(x=>x.Name!="" && x.FullName[..^x.Name.Length]==dir))
                    part.ExtractToFile(Path.Combine(extract,part.Name));
            }
        }
        return results.OrderByDescending(x=>Version.Parse(x.Version)).ToList();
    }
}
