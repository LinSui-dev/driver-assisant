global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Threading.Tasks;
global using System.Windows;
namespace DriverAssistant;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if(e.Args.FirstOrDefault()=="--service"){
            try{Shutdown(Recovery.Execute(e.Args));}
            catch(Exception ex){MessageBox.Show(ex.Message,"驱动助手 · 未完成");Shutdown(1);}
            return;
        }
        if(e.Args is ["--check"]){
            var rows=Inventory.Scan();
            Shutdown(rows.Count>0 && rows.Select(x=>x.Id).Distinct().Count()==rows.Count ? 0:1);
            return;
        }
        new MainWindow().Show();
    }
}
