using System.Threading;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
namespace DriverAssistant;

public record CatalogItem(Guid Id,string Title,string Product,Version Version,long Bytes)
{
    public string Updated { get; init; } = "—";
    public string Details=>$"https://www.catalog.update.microsoft.com/ScopedViewInline.aspx?updateid={Id}";
    public string Compare(string installed)=>!System.Version.TryParse(installed,out var current)?"供核对":
        Version==current?"同版":Version>current?"版本更高":"旧版";
}
public record CatalogFile(Uri Url,byte[] Digest);
public sealed class CatalogThrottledException() : Exception("微软目录限制了搜索频率，请稍后继续。");

public sealed class DriverCatalog
{
    static readonly SemaphoreSlim Gate=new(1,1);
    static long resumeAfter;
    public Action<int>? Waiting {get;init;}
    const string Root="https://www.catalog.update.microsoft.com/";
    static readonly HttpClient Pages=new(new HttpClientHandler{AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.All}){
        Timeout=TimeSpan.FromSeconds(20),MaxResponseContentBufferSize=8*1024*1024
    };
    static readonly HttpClient Payloads=new(new HttpClientHandler{AllowAutoRedirect=false}){
        Timeout=TimeSpan.FromSeconds(45)
    };
    readonly Dictionary<string,string> cache=new();
    // Never send instance paths, serial numbers, container IDs or local machine names.
    public static string[] Keys(Device device){
        if(device.Category.Equals("Firmware",StringComparison.OrdinalIgnoreCase))return [];
        var result=new List<string>();
        foreach(string hw in device.Hardware){
            var id=hw.ToUpperInvariant();
            var match=Regex.Match(id,@"^(PCI\\VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}|(?:USB|HID)\\VID_[0-9A-F]{4}&PID_[0-9A-F]{4}|(?:HDAUDIO|INTELAUDIO)\\FUNC_[0-9A-F]{2}&VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4})(&SUBSYS_[0-9A-F]{8})?(?=&|$)");
            if(match.Success){
                var suffix=Regex.Match(id[match.Length..],@"^(?:&REV_[0-9A-F]{2,4})?(?:&MI_[0-9A-F]{2})?(?=&|$)").Value;
                if(suffix.Length>0)result.Add(match.Value+suffix);
                if(match.Groups[2].Success)result.Add(match.Value);
                result.Add(match.Groups[1].Value);
            }else if(Regex.IsMatch(id,@"^(ACPI\\[A-Z0-9]{6,9}|BTH\\MS_[A-Z0-9_]{2,24})$"))result.Add(id);
        }
        var keys=result.Distinct().OrderByDescending(x=>x.Length).ToArray();
        return keys.Length<=3 ? keys : [keys[0],keys[1],keys[^1]];
    }
    internal static IEnumerable<string> Searches(Device device,int build){
        var keys=Keys(device);
        if(keys.Length==0)yield break;
        var model=keys[^1];
        yield return model+(build>=22000?" Windows 11":" Windows 10");
        foreach(var key in keys.Where(x=>x.Contains("&SUBSYS_") && !x.Contains("&REV_")))yield return key;
        yield return model;
        foreach(var key in keys.Where(x=>x!=model && (!x.Contains("&SUBSYS_") || x.Contains("&REV_"))))yield return key;
    }
    static HtmlDocument Parse(string html){
        var doc=new HtmlDocument();
        doc.LoadHtml(html);
        return doc;
    }
    static string Text(HtmlNode? node)=>WebUtility.HtmlDecode(node?.InnerText??"").Trim();
    public static bool ProductMatches(string product,int build){
        var target=build>=22000?"Windows 11":"Windows 10";
        foreach(var part in Regex.Split(product,@",\s*(?=Windows )",RegexOptions.IgnoreCase)){
            if(!part.StartsWith(target,StringComparison.OrdinalIgnoreCase))continue;
            var release=Regex.Match(part,@"(?i)version\s+(\d\dH\d|\d{4})");
            var min=release.Groups[1].Value.ToUpperInvariant() switch{
                "25H2"=>26200,"24H2"=>26100,"23H2"=>22631,"22H2"=>build>=22000?22621:19045,
                "21H2"=>build>=22000?22000:19044,"21H1"=>19043,"20H2"=>19042,"2004"=>19041,
                "1909"=>18363,"1903"=>18362,"1809"=>17763,"1803"=>17134,"1709"=>16299,
                ""=>0,_=>int.MaxValue};
            if(build>=min && !Regex.IsMatch(part,@"(?i)^Windows 10 S\b"))return true;
        }
        return false;
    }
    public static List<CatalogItem> Results(string html,int build){
        var doc=Parse(html);
        if(doc.GetElementbyId("ctl00_catalogBody_searchThrottled")!=null)throw new CatalogThrottledException();
        if(doc.GetElementbyId("ctl00_catalogBody_noResultText")!=null)return [];
        var entries=doc.DocumentNode.SelectNodes("//tr[contains(@id,'_R')]");
        if(entries==null)throw new InvalidDataException("目录返回格式异常，无法确认结果。");
        var results=new List<CatalogItem>();
        foreach(var row in entries){
            var cells=row.SelectNodes("./td");
            if(cells==null||cells.Count<7||!Guid.TryParse(row.Id.Split('_')[0],out var id))continue;
            string title=Text(cells[1]),products=Text(cells[2]);
            if(!ProductMatches(products,build) || Regex.IsMatch(title+" "+Text(cells[3]),@"(?i)\b(firmware|bios|uefi)\b|固件"))continue;
            if(!Version.TryParse(Text(cells[5]),out var version) &&
                !Version.TryParse(Matching.VersionFromTitle(title.TrimEnd(')')),out version))continue;
            if(!long.TryParse(Text(doc.GetElementbyId(id+"_originalSize")),out var size)||size<=0)continue;
            var date=Text(cells[4]);
            results.Add(new(id,title,products,version,size){Updated=string.IsNullOrWhiteSpace(date)?"—":date});
        }
        return results.OrderByDescending(x=>x.Version).ToList();
    }
    public static string? MatchDetails(string html,Device device){
        var doc=Parse(html);
        var arch=doc.GetElementbyId("ScopedViewHandler_labelArchitecture_Separator");
        var supported=doc.GetElementbyId("driverhwIDs");
        if(arch==null || supported==null)throw new InvalidDataException("目录没有可核对的平台或硬件信息。");
        if(!Regex.IsMatch(Text(arch.ParentNode),@"(?i)\b(AMD64|x64)\b") ||
            Text(doc.GetElementbyId("ScopedViewHandler_driverClass")).Equals("Firmware",StringComparison.OrdinalIgnoreCase))return null;
        var ids=supported.Descendants("div").Select(Text).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return device.Hardware.FirstOrDefault(x=>ids.Contains(x) && x.Contains("VEN_",StringComparison.OrdinalIgnoreCase))
            ?? device.Hardware.FirstOrDefault(x=>ids.Contains(x) && (x.Contains("VID_",StringComparison.OrdinalIgnoreCase) ||
            x.StartsWith("ACPI\\",StringComparison.OrdinalIgnoreCase) || x.StartsWith("BTH\\",StringComparison.OrdinalIgnoreCase)));
    }
    async Task<string> Get(string url,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(cache.TryGetValue(url,out var body))return body;
        await Gate.WaitAsync(token);
        try{
            for(int attempt=0;;attempt++){
                bool notified=false;
                while(resumeAfter>Environment.TickCount64){
                    notified=true;
                    Waiting?.Invoke((int)Math.Ceiling((resumeAfter-Environment.TickCount64)/1000.0));
                    await Task.Delay(1000,token);
                }
                if(notified)Waiting?.Invoke(0);
                try{
                    using var response=await Pages.GetAsync(url,token);
                    if(response.StatusCode==HttpStatusCode.TooManyRequests ||
                       response.StatusCode==HttpStatusCode.ServiceUnavailable && response.Headers.RetryAfter!=null){
                        var retry=response.Headers.RetryAfter;
                        var wait=retry?.Delta ?? (retry?.Date-DateTimeOffset.UtcNow) ?? TimeSpan.FromMinutes(2);
                        resumeAfter=Environment.TickCount64+(long)Math.Max(1000,wait.TotalMilliseconds);
                        throw new CatalogThrottledException();
                    }
                    response.EnsureSuccessStatusCode();
                    body=await response.Content.ReadAsStringAsync(token);
                    if(body.Contains("ctl00_catalogBody_searchThrottled",StringComparison.OrdinalIgnoreCase)
                        && Parse(body).GetElementbyId("ctl00_catalogBody_searchThrottled")!=null){
                        resumeAfter=Environment.TickCount64+120000;
                        throw new CatalogThrottledException();
                    }
                    if(cache.Count<64)cache[url]=body;
                    return body;
                }catch(CatalogThrottledException) when(attempt==0 && Waiting!=null && resumeAfter-Environment.TickCount64<=180000){
                    // Retry once after the service cooldown. Cancellation interrupts the wait.
                }catch(HttpRequestException ex) when(attempt==0 && ex.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout or HttpStatusCode.ServiceUnavailable){
                    await Task.Delay(1500,token);
                }
            }
        }finally{Gate.Release();}
    }
    public Task<List<(CatalogItem Item,string Id)>> Find(Device d,int build,CancellationToken token)
        => FindPages(d,build,token,Get);
    internal static async Task<List<(CatalogItem Item,string Id)>> FindPages(Device d,int build,CancellationToken token,
        Func<string,CancellationToken,Task<string>> get){
        var matches=new List<(CatalogItem,string)>();
        var seen=new HashSet<Guid>();
        Exception? failure=null;
        foreach(var key in Searches(d,build).Distinct()){
            List<CatalogItem> candidates;
            try{
                var page=await get(Root+"Search.aspx?q="+Uri.EscapeDataString(key),token);
                candidates=Results(page,build);
            }catch(InvalidDataException ex){failure=ex;continue;}
            catch(Exception ex) when(!token.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException){
                throw new InvalidDataException("型号搜索失败 · "+Describe(ex),ex);
            }
            foreach(var item in candidates.Where(x=>!seen.Contains(x.Id)).Take(25)){
                seen.Add(item.Id);
                try{
                    var id=MatchDetails(await get(item.Details,token),d);
                    if(id!=null)matches.Add((item,id));
                }catch(CatalogThrottledException) when(matches.Count>0){return matches;}
                catch(Exception ex) when(!token.IsCancellationRequested && ex is InvalidDataException or HttpRequestException or OperationCanceledException){
                    failure=new InvalidDataException("候选详情核对失败 · "+Describe(ex),ex);
                    if(ex is OperationCanceledException or HttpRequestException {StatusCode:null})break;
                }
                if(matches.Count==3)break;
            }
            if(matches.Count>0)break;
        }
        if(matches.Count==0 && failure!=null)throw failure;
        return matches;
    }
    public static string Describe(Exception ex)=>ex switch{
        OperationCanceledException or TimeoutException=>"连接超时，请稍后重试。",
        HttpRequestException {StatusCode:{} code}=>$"微软目录响应 HTTP {(int)code}，请稍后重试。",
        HttpRequestException=>"无法连接微软目录，请检查网络或代理。",
        _=>ex.Message
    };
    public static CatalogFile ReadFile(string html){
        static string Field(string text,string name){
            var found=Regex.Matches(text,@"downloadInformation\[0\]\.files\[\d+\]\."+name+@"\s*=\s*'([^']+)'");
            if(found.Count!=1)throw new InvalidDataException("仅支持具有 SHA-256 的单个 CAB 文件。");
            return found[0].Groups[1].Value;
        }
        var url=new Uri(Field(html,"url"),UriKind.Absolute);
        if(url.Scheme!="https"||!url.IsDefaultPort||url.UserInfo!=""||
            !(url.Host=="download.windowsupdate.com"||url.Host.EndsWith(".download.windowsupdate.com",StringComparison.OrdinalIgnoreCase))
            ||!url.AbsolutePath.EndsWith(".cab",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("下载地址不是受信任的微软 CAB 地址。");
        var digest=Convert.FromBase64String(Field(html,"sha256"));
        if(digest.Length!=32)throw new InvalidDataException("摘要长度异常。");
        return new(url,digest);
    }
    public static async Task<CatalogFile> Resolve(Guid id,CancellationToken token){
        var json=JsonSerializer.Serialize(new[]{new{uidInfo=id,updateID=id,size=0}});
        using var content=new FormUrlEncodedContent(new Dictionary<string,string>{{"updateIDs",json}});
        using var reply=await Pages.PostAsync(Root+"DownloadDialog.aspx",content,token);
        reply.EnsureSuccessStatusCode();
        return ReadFile(await reply.Content.ReadAsStringAsync(token));
    }
    public static async Task Download(CatalogItem item,string target,IProgress<long> progress,CancellationToken token){
        var file=await Resolve(item.Id,token);
        using var response=await Payloads.GetAsync(file.Url,HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        var tmp=target+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            await using var input=await response.Content.ReadAsStreamAsync(token);
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true)){
                byte[] buf=new byte[131072];
                long next=0;
                while(true){
                    int count=await input.ReadAsync(buf,token);
                    if(count==0)break;
                    if(output.Position+count>item.Bytes)throw new InvalidDataException("文件超过目录声明大小。");
                    hash.AppendData(buf,0,count);
                    await output.WriteAsync(buf.AsMemory(0,count),token);
                    if(output.Position>=next){progress.Report(output.Position);next=output.Position+524288;}
                }
                if(output.Position!=item.Bytes||!hash.GetHashAndReset().SequenceEqual(file.Digest))
                    throw new InvalidDataException("文件大小或 SHA-256 校验失败。");
            }
            token.ThrowIfCancellationRequested();
            File.Move(tmp,target,false);
        }finally{File.Delete(tmp);}
    }
}
