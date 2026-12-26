namespace DriverAssistant;
public partial class MainWindow : Window
{
    List<Device> rows=[];
    Device[] Chosen=>rows.Where(x=>x.Selected).ToArray();
    public MainWindow(){
        InitializeComponent();
        ConfigureTray();
        Loaded+=(_,_)=>{
            if(settings.Resident && Environment.GetCommandLineArgs().Contains("--tray"))Hide();
            Refresh(this,new RoutedEventArgs());
        };
    }
    async void Refresh(object sender,RoutedEventArgs e)=>await Run(Scan);
    async Task Scan(){
        Summary.Text="正在读取本机设备…";
        rows=await Task.Run(Inventory.Scan);
        Summary.Text=$"在场设备  {rows.Count}      缺少驱动  {rows.Count(x=>x.Code==28)}      已禁用  {rows.Count(x=>x.Code==22)}      需关注  {rows.Count(x=>x.Status!="正常")}";
        Notice.Text="检测完成。悬停查看硬件 ID，未勾选的设备将跳过。";
        if(!Sources.Internet()){
            var net=rows.Where(d=>d.Network).ToArray();
            Notice.Text=$"未检测到互联网 · 网络设备 {net.Length} 项，缺驱动 {net.Count(d=>d.Code==28)} 项，禁用 {net.Count(d=>d.Code==22)} 项。请检查连接，或导入 Intel 网卡 ZIP。";
            rows=rows.OrderByDescending(d=>d.Network).ToList();
        }
        var pending=PendingFile;
        if(File.Exists(pending)){
            var last=File.ReadAllLines(pending);
            if(last.Length==2){
                var found=rows.FirstOrDefault(x=>x.Id==last[0]);
                var ok=found?.Code==0 && found.Version==last[1];
                Notice.Text+=ok?"  上次操作复检通过。":$"  上次操作待重启或未通过复检，目标 {last[1]}。";
                if(ok)File.Delete(pending);
            }
        }
        UpdateList();
    }
    Device One(){
        var list=Chosen;
        if(list.Length!=1)throw new InvalidOperationException("请只勾选一台目标设备，逐项确认驱动。");
        return list[0];
    }
    async void Online(object sender,RoutedEventArgs e)=>await Run(async ()=>{
        var d=One();
        if(!d.Hardware.Any(x=>x.StartsWith(@"PCI\VEN_8086",StringComparison.OrdinalIgnoreCase)) || !d.Network)
            throw new InvalidOperationException("当前自动匹配仅支持 Intel PCI 网卡。其他设备请使用整机厂商支持页。");
        var choice=MessageBox.Show(this,"请选择 Intel 官方驱动包。\n是  ·  无线网卡 24.90.0\n否  ·  有线网卡 31.4（约 1.47 GB）\n取消  ·  返回清单","官网匹配",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
        if(choice==MessageBoxResult.Cancel)return;
        var source=choice==MessageBoxResult.Yes?IntelPackage.Wifi:IntelPackage.Wired;
        Notice.Text="正在核对 Intel 官网目录…";
        var path=await source.Download(new Progress<string>(s=>Notice.Text=s));
        await Inspect(d,path);
    });
    async void Import(object sender,RoutedEventArgs e)=>await Run(async ()=>{
        var d=One();
        var dialog=new Microsoft.Win32.OpenFileDialog{Title="导入 Intel 无线 24.90.0 或有线 31.4 完整 ZIP",Filter="Intel 官方包|*.zip"};
        if(dialog.ShowDialog(this)==true)await Inspect(d,dialog.FileName);
    });
    async Task Inspect(Device d,string path){
        Notice.Text="正在验证来源、硬件 ID 和目录签名…";
        var options=await Task.Run(()=>Sources.Match(path,d));
        if(options.Count==0){Notice.Text="官方包中没有通过匹配的 x64 网卡驱动。";return;}
        var best=options[0];
        Notice.Text=$"{d.Name}  ·  当前 {d.Version}  →  候选 {best.Version}  ·  {best.Entry}";
        if(MessageBox.Show(this,Notice.Text+"\n确认进入备份和安装流程？","Intel 官方包",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
            await Elevate("install",d,path,best.Entry,best.Version);
    }
    static string PendingFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DriverAssistant","pending.txt");
    async void BackupNow(object sender,RoutedEventArgs e)=>await Run(()=>Elevate("backup",One(),"","",""));
    async void Restore(object sender,RoutedEventArgs e)=>await Run(async ()=>{
        var d=One();
        foreach(var item in Recovery.History(d.Id)){
            var answer=MessageBox.Show(this,$"{d.Name}  ·  {item.Info.Version}\\n备份 {item.Key}\\n是：恢复此包    否：查看更早备份".Replace("\\n","\n"),"恢复备份",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
            if(answer==MessageBoxResult.Cancel)return;
            if(answer==MessageBoxResult.No)continue;
            await Elevate("restore",d,item.Key,"",item.Info.Version);
            return;
        }
        Notice.Text="此设备没有更多可用的本机备份。";
    });
    async Task Elevate(string action,Device d,string file,string entry,string version){
        var start=new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!){
            Verb="runas",UseShellExecute=true,ArgumentList={"--service",action,d.Id,d.Version,d.Inf,file,entry}};
        using var p=System.Diagnostics.Process.Start(start)!;
        Notice.Text="等待管理员确认及处理…";
        await p.WaitForExitAsync();
        if(p.ExitCode is 3 or 4){
            Directory.CreateDirectory(Path.GetDirectoryName(PendingFile)!);
            File.WriteAllLines(PendingFile,[d.Id,version]);
        }
        await Scan();
        Notice.Text=p.ExitCode switch{
            0 when action=="backup"=>"备份已验证并保存至 "+Recovery.Root,
            0=>"操作完成，绑定版本及设备状态复检通过。",
            2=>"已取消。",3=>"需要重新启动电脑，重启后请再次打开驱动助手复检。",
            4=>"驱动状态或版本尚未通过复检，请检查设备或恢复备份。",
            _=>"操作未完成，请查看管理员窗口提示。"};
    }
    async Task Run(Func<Task> action){
        PanelRoot.IsEnabled=false;
        try {await action();}
        catch(Exception ex){Notice.Text="操作未完成 · "+ex.Message;}
        finally {PanelRoot.IsEnabled=true;}
    }
    void SelectShown(object sender,RoutedEventArgs e){
        foreach(Device device in Table.Items) device.Selected=true;
        UpdateList();
    }
    void Clear(object s,RoutedEventArgs e){foreach(var d in rows)d.Selected=false;UpdateList();}
    void Filter(object s,RoutedEventArgs e){if(Table!=null)UpdateList();}
    void UpdateList(){
        var query=Search.Text.Trim();
        var shown=rows.Where(x=>(Scope.SelectedIndex switch {1=>x.Status!="正常",2=>x.Network,3=>x.Selected,_=>true}) &&
            (x.Name+x.Detail+x.Provider).Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
        Table.ItemsSource=shown;
        SelectAllButton.IsEnabled=shown.Any(x=>!x.Selected);
        ClearButton.IsEnabled=rows.Any(x=>x.Selected);
        Foot.Text=$"显示 {shown.Count} 项    ·    已选 {Chosen.Length} 项（含隐藏项）    ·    可搜索设备名、硬件 ID 或厂商";
    }
}
