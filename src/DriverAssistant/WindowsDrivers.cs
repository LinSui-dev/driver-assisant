using System.Text.Json;
namespace DriverAssistant;

// Keep COM objects on the thread which created the session. Only metadata leaves it.
public static class WindowsDrivers
{
    static dynamic Create(string name)=>Activator.CreateInstance(Type.GetTypeFromProgID(name,true)!)!;
    static IEnumerable<(Offer Info,object Update)> Search(object session){
        dynamic searcher=((dynamic)session).CreateUpdateSearcher();
        searcher.ServerSelection=2; // ssWindowsUpdate, no changes to the registered services
        dynamic result=searcher.Search("IsInstalled=0 and IsHidden=0 and Type='Driver'");
        if((int)result.ResultCode!=2)throw new IOException("Windows Update 未完成查询。");
        for(int i=0;i<(int)result.Updates.Count;i++){
            dynamic item=result.Updates.Item(i);
            string title=item.Title;
            string key=$"{item.Identity.UpdateID}:{item.Identity.RevisionNumber}";
            var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool firmware=false;
            void Include(dynamic entry){
                string id=entry.DriverHardwareID??"";
                if(!string.IsNullOrWhiteSpace(id))ids.Add(id);
                firmware|=string.Equals((string)entry.DriverClass,"Firmware",StringComparison.OrdinalIgnoreCase) ||
                    id.StartsWith("UEFI\\",StringComparison.OrdinalIgnoreCase);
            }
            Include(item);
            dynamic entries=item.WindowsDriverUpdateEntries;
            for(int j=0;j<(int)entries.Count;j++)Include(entries.Item(j));
            if(ids.Count==0)continue;
            yield return (new Offer(key,title,Matching.VersionFromTitle(title),ids.ToArray(),
                Convert.ToInt64(item.MaxDownloadSize),Firmware:firmware,Manufacturer:(string)item.DriverManufacturer??""),item);
        }
    }
    public static List<Offer> Query()=>Search((object)Create("Microsoft.Update.Session")).Select(x=>x.Info).ToList();

    public static int Install(string key,string targets){
        var chosen=JsonSerializer.Deserialize<Target[]>(Convert.FromBase64String(targets))!;
        object session=Create("Microsoft.Update.Session");
        var (offer,raw)=Search(session).Single(x=>x.Info.Key==key);
        var devices=BatchRules.Check(offer,chosen,Inventory.Scan());
        dynamic update=raw;
        if((bool)update.InstallationBehavior.CanRequestUserInput)
            throw new InvalidOperationException("交互式更新请通过系统设置安装。");
        var description=string.Join("\n",devices.Select(x=>$"{x.Name} · {x.Version}\n{x.Id}"));
        if(MessageBox.Show($"Windows Update · {offer.Title}\n{description}\n将先备份已有驱动，再下载并安装。继续？",
            "驱动助手 · 管理员确认",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return 2;
        if(!(bool)update.EulaAccepted){
            if(MessageBox.Show((string)update.EulaText,"接受此更新的许可条款？",MessageBoxButton.YesNo,
                MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return 2;
            update.AcceptEula();
        }
        BatchRules.Protect(devices,Recovery.Save);
        dynamic collection=Create("Microsoft.Update.UpdateColl");
        collection.Add(update);
        if(!(bool)update.IsDownloaded){
            dynamic downloader=((dynamic)session).CreateUpdateDownloader();
            downloader.Updates=collection;
            dynamic download=downloader.Download();
            if((int)download.ResultCode!=2 || !(bool)update.IsDownloaded)throw new IOException("Windows Update 下载未完成。");
        }
        BatchRules.Check(offer,chosen,Inventory.Scan());
        dynamic installer=((dynamic)session).CreateUpdateInstaller();
        installer.Updates=collection;
        installer.AllowSourcePrompts=false;
        dynamic result=installer.Install();
        if((int)result.ResultCode!=2 || (int)result.GetUpdateResult(0).ResultCode!=2)
            throw new IOException("Windows Update 未成功安装。");
        if((bool)result.RebootRequired)return 3;
        var after=Inventory.Scan();
        return chosen.All(x=>after.Any(y=>y.Id==x.Id && y.Code==0 && y.Version==offer.Version))?0:4;
    }
}
