using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Text;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Reflection;
[assembly:AssemblyTitle("米泡 · 鲸鱼娘")]
[assembly:AssemblyVersion("1.10.0.0")]
namespace Mipao {
internal static class Program {
    const string Single=@"Local\MipaoPet_Run_v1",StopEvent=@"Local\MipaoPet_Exit_v1";
    static readonly string Self=Assembly.GetExecutingAssembly().Location;
    static readonly string Target=Home.FileAt("Mipao.exe");
    static string Desktop(string name){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),name+".lnk");}
    static void Shortcut(string name,string path,bool remove){
        string full=Desktop(name);
        if(remove&&!File.Exists(full))return;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(full);
        try{
            if(File.Exists(full)&&!String.Equals((string)link.TargetPath,path,StringComparison.OrdinalIgnoreCase))return;
            if(remove)File.Delete(full);
            else{link.TargetPath=path;link.WorkingDirectory=Home.Root;link.IconLocation=Target+",0";link.Save();}
        }finally{Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);}
    }
    static void Links(bool remove){
        Shortcut("米泡 · 鲸鱼娘",Target,remove);
        Shortcut("卸载米泡",Home.FileAt("Uninstall.cmd"),remove);
    }
    static void Stop(){
        EventWaitHandle ev;
        if(EventWaitHandle.TryOpenExisting(StopEvent,out ev))using(ev)ev.Set();
        using(var gate=new Mutex(false,Single)){
            try{if(!gate.WaitOne(4500))throw new IOException("请先在托盘退出米泡。");}
            catch(AbandonedMutexException){}
            gate.ReleaseMutex();
        }
        for(int i=0;i<30&&File.Exists(Target)&&Self!=Target;i++){
            try{using(File.Open(Target,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}break;}
            catch(IOException){Thread.Sleep(100);}
        }
    }
    static byte[] Hash(string f){using(var h=SHA256.Create())using(var x=File.OpenRead(f))return h.ComputeHash(x);}
    static int Install(){
        if(MessageBox.Show("将为当前账户安装米泡，并在桌面创建启动和卸载快捷方式。\n默认离线，不改开机启动，不需要管理员权限。\n\n"+Home.Root,"米泡 · 安装",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return 1;
        Home.Ensure();Stop();
        if(!Self.Equals(Target,StringComparison.OrdinalIgnoreCase)){
            string temp=Home.FileAt("Mipao-"+Guid.NewGuid().ToString("N")+".new");
            File.Copy(Self,temp,false);
            try{
                if(!System.Linq.Enumerable.SequenceEqual(Hash(Self),Hash(temp)))throw new IOException("文件校验失败");
                if(File.Exists(Target))File.Replace(temp,Target,null);
                else File.Move(temp,Target);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Uninstall.cmd"))
        using(var dest=File.Create(Home.FileAt("Uninstall.cmd")))stream.CopyTo(dest);
        Links(false);
        Process.Start(new ProcessStartInfo(Target){UseShellExecute=false,WorkingDirectory=Home.Root});
        return 0;
    }
    static int Remove(){
        if(!Self.Equals(Target,StringComparison.OrdinalIgnoreCase))return 3;
        if(MessageBox.Show("退出并卸载米泡？将删除桌宠昵称、陪伴记录、用量统计、本机保存的密钥与桌面快捷方式。不修改环境变量、DSH 或下载的安装包。","卸载米泡",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return 1;
        Home.Ensure();Stop();Links(true);File.Delete(Home.FileAt("key.bin"));File.Delete(Home.FileAt("name.txt"));File.Delete(Home.FileAt("dsh-path.txt"));File.Delete(Home.FileAt("diary.bin"));File.Delete(Home.FileAt("usage.bin"));File.Delete(Home.FileAt("Mipao.previous"));
        return 0;
    }
    [STAThread] static int Main(string[] args){
        try{
            if(args.Length==1&&args[0]=="--check")return Checks.Run();
            if((args.Length==1&&args[0]=="--studio")||(args.Length==0&&Path.GetFileName(Self).Equals("Mipao-Studio.exe",StringComparison.OrdinalIgnoreCase)))
                return new Application().Run(new Studio());
            if(args.Length==1&&args[0]=="--remove")return Remove();
            if((args.Length==1||args.Length==2)&&(args[0]=="--probe-release"||args[0]=="--probe-zip")){
                int route=args.Length==1?1:Array.IndexOf(new[]{"auto","direct","mirror1","mirror2"},args[1]);
                if(route<0)return 2;
                System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
                try{Updater.Probe(route,args[0]=="--probe-zip").GetAwaiter().GetResult();return 0;}catch{return 5;}
            }
            if(args.Length==1&&args[0]=="--check-signature"){
                try{Updater.CheckFile(Self,"v"+Updater.Current.ToString(3),File.ReadAllBytes(Self+".sig"));return 0;}catch{return 6;}
            }
            if(args.Length!=0)return 2;
            if(Path.GetFileName(Self).StartsWith("Mipao-Setup",StringComparison.OrdinalIgnoreCase))return Install();
            System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
            Nick.Load(Home.FileAt("name.txt"));Diary.Load(Home.FileAt("diary.bin"));
            bool first;
            using(var gate=new Mutex(true,Single,out first)){
                if(!first){MessageBox.Show(Nick.Current+"已经在桌面啦。按 Ctrl + Alt + M 聊天，或右键托盘图标叫回她。");return 0;}
                using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset,StopEvent)){
                    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                    UsageBook.Active=new UsageBook(Home.FileAt("usage.bin"));
                    var pet=new Pet();
                    var signal=ThreadPool.RegisterWaitForSingleObject(stop,(s,t)=>app.Dispatcher.BeginInvoke(new Action(pet.Close)),null,-1,true);
                    int result=app.Run(pet);signal.Unregister(null);return result;
                }
            }
        }catch(Exception e){
            if(args.Length==1&&args[0]=="--check")File.WriteAllText("check-error.txt",e.ToString());
            else MessageBox.Show("米泡没能完成操作："+e.GetBaseException().Message,"米泡",MessageBoxButton.OK,MessageBoxImage.Error);
            return 4;
        }
    }
}
}



