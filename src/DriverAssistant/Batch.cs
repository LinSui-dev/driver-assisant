using System.Diagnostics;
using System.Text.Json;
using System.Windows.Controls;
namespace DriverAssistant;

public record WorkItem(string Key,Device[] Members,string Reason)
{
    public Offer? Package=>Members[0].Offer;
    public static WorkItem[] Plan(IEnumerable<Device> rows,bool backup=false){
        var inventory=rows.ToList();
        return inventory.Where(d=>d.Selected).GroupBy(d=>backup||d.Offer==null?d.Id:d.Offer.Key)
            .Select(g=>{
                var devices=g.ToArray();
                var first=devices[0];
                string issue="";
                if(backup){
                    if(!Recovery.Exportable(first.Inf))issue="无可导出驱动";
                }else if(first.Offer is not {} offer)issue=first.CatalogHits is {Count:>0}
                    ?"仅有目录候选包，请在“查找驱动包”核对并下载，不能直接安装。":first.SkipReason;
                else if(devices.Any(d=>!BatchRules.CanBackup(d)))issue="无法备份原驱动";
                else if(inventory.Any(d=>!d.Selected && offer.Fits(d)))issue="该更新还影响未选设备，请切换至“全部设备”核查。";
                else if(offer.Intel==null){
                    try{BatchRules.Check(offer,devices.Select(Target.From).ToArray(),inventory);}
                    catch(InvalidOperationException ex){issue=ex.Message;}
                }
                return new WorkItem(g.Key,devices,issue);
            }).ToArray();
    }
}

public partial class MainWindow
{
    static string SizeText(long size)=>size<1048576?$"{size/1024.0:F0} KB":$"{size/1048576.0:F1} MB";
    static string PendingPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DriverAssistant","pending.json");
    readonly Dictionary<string,string> pending=new(StringComparer.OrdinalIgnoreCase);
    string CheckPending(){
        if(File.Exists(PendingPath)){
            try{
                var saved=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(PendingPath));
                if(saved!=null)foreach(var item in saved)pending.TryAdd(item.Key,item.Value);
            }catch(JsonException){return " · 无法读取复检记录";}
        }
        if(File.Exists(PendingFile)){
            var old=File.ReadAllLines(PendingFile);
            if(old.Length==2)pending.TryAdd(old[0],old[1]);
        }
        if(pending.Count==0)return "";
        int before=pending.Count;
        foreach(var d in rows)
            if(d.Code==0 && pending.TryGetValue(d.Id,out var expected) && expected==d.Version)pending.Remove(d.Id);
        SavePending();
        if(File.Exists(PendingFile))File.Delete(PendingFile);
        return $" · 复检通过 {before-pending.Count} 项，待重启或核查 {pending.Count} 项";
    }
    void SavePending(){
        Directory.CreateDirectory(Path.GetDirectoryName(PendingPath)!);
        File.WriteAllText(PendingPath,JsonSerializer.Serialize(pending));
    }
    bool Report(string title,string text,bool confirm){
        var host=new DockPanel{Margin=new Thickness(18)};
        var dialog=new Window{Owner=this,Title=title,Content=host,Width=Math.Min(660,ActualWidth),
            Height=Math.Min(480,ActualHeight),WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily};
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};
        DockPanel.SetDock(actions,Dock.Bottom);host.Children.Add(actions);
        actions.Children.Add(new Button{Content=confirm?"取消":"关闭",IsCancel=true});
        if(confirm){
            var proceed=new Button{Content="确认继续"};
            proceed.Click+=(_,_)=>dialog.DialogResult=true;
            actions.Children.Add(proceed);
        }
        host.Children.Add(new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(12),FontSize=14});
        return dialog.ShowDialog()==true;
    }
    async Task<int> InvokeService(params string[] arguments){
        var start=new ProcessStartInfo(Environment.ProcessPath!){Verb="runas",UseShellExecute=true};
        start.ArgumentList.Add("--service");
        foreach(var arg in arguments)start.ArgumentList.Add(arg);
        using var process=Process.Start(start)!;
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
    async Task ProcessSelection(bool backup){
        var jobs=WorkItem.Plan(rows,backup);
        if(jobs.Length==0)throw new InvalidOperationException("请先勾选设备。");
        var ready=jobs.Where(x=>x.Reason=="").ToList();
        long bytes=backup?0:ready.Sum(x=>x.Package!.Bytes);
        var summary=string.Join("\n",jobs.SelectMany(j=>j.Members.Select(d=>
            $"{d.Name} · {d.Id}\n    "+(j.Reason!=""?"跳过 · "+j.Reason:backup?"备份 "+d.Inf:$"{d.Version} → {d.Available} · {d.Offer!.Title}"))));
        if(ready.Count==0){Report("无可执行操作",summary,false);return;}
        var heading=backup?"导出第三方驱动":$"预计最多下载 {SizeText(bytes)}，安装前自动备份。首次安装无旧包。";
        if(!Report("确认所选设备",heading+"\n包含筛选隐藏项。管理员确认时可逐项取消。\n\n"+summary,true))return;
        var results=new List<(string Status,string Detail)>();
        void Record(Device d,int code,string detail=""){
            string status=code switch{0=>"成功",2=>"跳过",3=>"待重启",4=>"待复检",_=>"失败"};
            results.Add((status,$"{d.Name}  ·  {d.Id}\n    {status}  {detail}"));
            if(code is 3 or 4){
                pending[d.Id]=d.Available;
                SavePending();
            }
        }
        int index=0;
        Progress.Visibility=Visibility.Visible;
        Progress.Maximum=ready.Count;Progress.Value=0;
        foreach(var job in jobs){
            if(job.Reason!=""){foreach(var d in job.Members)Record(d,2,job.Reason);continue;}
            string prefix=$"[{++index}/{ready.Count}] ";
            Notice.Text=prefix+(job.Package?.Title??job.Members[0].Name)+" · 等待管理员确认与处理";
            try{
                if(backup){
                    var d=job.Members.Single();
                    Record(d,await InvokeService("backup",d.Id,d.Version,d.Inf,"",""));
                }else if(job.Package!.Intel is {} intel){
                    var path=await intel.Download(new Progress<string>(s=>Notice.Text=prefix+s));
                    foreach(var d in job.Members){
                        try{
                            Notice.Text=prefix+"验证并处理 "+d.Name;
                            Record(d,await InvokeService("install",d.Id,d.Version,d.Inf,path,d.Offer!.Entry));
                        }catch(Exception ex){Record(d,1,ex.Message);}
                    }
                }else{
                    var targets=Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(job.Members.Select(Target.From)));
                    if(targets.Length>30000)throw new InvalidOperationException("设备数量超过单个更新支持范围。");
                    int code=await InvokeService("windows",job.Key,targets,"","","");
                    foreach(var d in job.Members)Record(d,code);
                }
            }catch(Exception ex){foreach(var d in job.Members)Record(d,1,ex.Message);}
            Progress.Value=index;
        }
        Progress.Visibility=Visibility.Collapsed;
        var total=string.Join("    ",results.GroupBy(x=>x.Status).Select(g=>$"{g.Key} {g.Count()}"));
        Report(total,string.Join("\n",results.Select(x=>x.Detail)),false);
        if(!backup)await Scan();
        else Notice.Text=total;
    }
}
