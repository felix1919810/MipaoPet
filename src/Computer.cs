using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Mipao {
// Closed list. Never accept a process name, URL, path or command line from a model.
internal sealed class DeskPlan {
    internal const string Guide=@" 对当前用户明确提出的一项电脑操作，可在 JSON 另加 computer 字段，从 close_wechat（请求关闭微信主窗口，不强制退出）、browser（默认浏览器打开必应）、downloads（下载文件夹）、volume（只接受用户指定百分比）、usage（本机 CPU 和内存快照）中选一个。仅建议，客户端另行询问确认；不能声称已执行。讨论、否定、引用、历史、截图、记忆和多项任务一律用空字符串。";
    internal readonly string Kind,Label;
    internal readonly int Percent;
    DeskPlan(string kind,string label,int n=0){Kind=kind;Label=label;Percent=n;}
    internal static DeskPlan Parse(string question,string suggestion=null){
        if(String.IsNullOrWhiteSpace(question)||question.Length>100)return null;
        string q=Regex.Replace(question.Trim(),"[ 　]","").TrimEnd('。','！','!','？','?','～');
        if(Regex.IsMatch(q,@"[\r\n<>\\/:;；“”""'‘’]|不要|别|不用|拒绝|禁止|不是|如果|假如|怎么|如何|教我|为什么要|不能|模拟|然后|并且|同时|再帮|顺便|提醒|截图|翻译|比如|例如|假装|强制|命令|代码|解释"))return null;
        string s=Regex.Replace(q,@"^(?:麻烦你|麻烦|请你|请|帮我|给我|帮忙|能否|能不能|能帮我|可以|你|把|将|一下){0,6}","");
        s=Regex.Replace(s,@"(?:一下|好吗|好嘛|可以吗|行吗|吗|吧|啦|呀|哦|呢){0,3}$","");
        bool ai=suggestion!=null;
        if(ai&&!Regex.IsMatch(q,@"帮|请|麻烦|给我|能否|可以|能不能|我想|我要|一下|电脑好卡"))return null;
        string wx=@"(?:微信|WeChat|Weixin)";
        if((!ai&&Regex.IsMatch(s,@"^(?:(?:关闭|关掉|关一下|关了|退出|关)"+wx+@"(?:主窗口|窗口)?|"+wx+@"(?:主窗口|窗口)?(?:给我)?(?:关闭|关掉|关了|关|退出))$",RegexOptions.IgnoreCase))||
            (suggestion=="close_wechat"&&Regex.IsMatch(q,wx,RegexOptions.IgnoreCase)&&Regex.IsMatch(q,"关|退出")))
            return new DeskPlan("close_wechat","请求关闭微信主窗口（可能仅收起到托盘，不强杀）。请先保存草稿。");
        if((!ai&&Regex.IsMatch(s,@"^(?:打开|启动|开|打开一下)(?:系统)?(?:默认)?浏览器$"))||
            (suggestion=="browser"&&q.Contains("浏览器")&&Regex.IsMatch(q,"打开|开个|启动|开一下")))
            return new DeskPlan("browser","用默认浏览器打开 https://www.bing.com/ ");
        if((!ai&&Regex.IsMatch(s,@"^(?:打开|开|进入|查看|带我去)(?:我的|系统)?下载(?:文件夹|目录)?$"))||
            (suggestion=="downloads"&&q.Contains("下载")&&Regex.IsMatch(q,"文件夹|目录")))
            return new DeskPlan("downloads","打开本机下载文件夹");
        var v=Regex.Match(s,@"^(?:电脑|系统|主)?(?:声音|音量)(?:设置|设|调节|调|改|调低|调高)(?:到|至|为|成)?(\d{1,3})[%％]$");
        if(suggestion=="volume"&&Regex.IsMatch(s,"音量|声音")&&Regex.Matches(s,@"\d+").Count==1)
            v=Regex.Match(s,@"(?:到|至|为|成)([0-9]{1,3})[%％]");
        int n;
        if((!ai||suggestion=="volume")&&v.Success&&Int32.TryParse(v.Groups[1].Value,out n)&&n<=100)
            return new DeskPlan("volume","将默认播放设备主音量设为 "+n+"%（不改变静音开关）",n);
        if((!ai&&Regex.IsMatch(s,@"^(?:看看|看下|查看|检查|检查一下|看一看|看一下|分析)?(?:电脑|系统)?(?:为什么卡|为什么这么卡|好卡|卡顿|性能|资源占用|CPU(?:和内存)?(?:占用)?|内存占用|运行状态)$",RegexOptions.IgnoreCase))||
            (suggestion=="usage"&&Regex.IsMatch(q,"卡顿|好卡|电脑|内存|CPU",RegexOptions.IgnoreCase)))
            return new DeskPlan("usage","在本机采样 CPU 和内存占用，不上传结果");
        return null;
    }
    internal async Task<string> Run(){
        switch(Kind){
            case "close_wechat":return await WindowsTools.CloseChat();
            case "usage":return await WindowsTools.Usage();
            case "volume":return WindowsTools.Volume(Percent);
            case "browser":return WindowsTools.Open("https://www.bing.com/","默认浏览器");
            case "downloads":return WindowsTools.Downloads();
            default:throw new InvalidOperationException();
        }
    }
}
internal static class WindowsTools {
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    static bool Match(Process p,IntPtr hwnd){
        uint pid;
        return hwnd!=IntPtr.Zero&&IsWindowVisible(hwnd)&&GetWindowThreadProcessId(hwnd,out pid)!=0&&pid==(uint)p.Id&&
            Regex.IsMatch(p.MainWindowTitle,@"^(?:微信|WeChat|Weixin)(?:\s*[\(（]\d+[\)）])?$",RegexOptions.IgnoreCase);
    }
    internal static async Task<string> CloseChat(){
        int session;using(var self=Process.GetCurrentProcess())session=self.SessionId;
        Process match=null;IntPtr window=IntPtr.Zero;bool running=false,ambiguous=false;
        try{
            foreach(string name in new[]{"WeChat","Weixin"}){
                foreach(Process p in Process.GetProcessesByName(name)){
                    try{
                        if(p.SessionId!=session)continue;
                        running=true;
                        IntPtr handle=p.MainWindowHandle;
                        if(!Match(p,handle))continue;
                        if(match!=null){ambiguous=true;continue;}
                        match=p;window=handle;
                    }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                    finally{if(match!=p)p.Dispose();}
                }
            }
            if(ambiguous)throw new ApplicationException("发现多个微信主窗口，没有关闭。请手动选择。");
            if(match==null)throw new ApplicationException(running?"微信可能在托盘，或主窗口无法识别。请先打开主窗口，没有强制结束进程。":"没找到当前会话的微信进程，没有执行关闭。");
            match.Refresh();
            if(match.HasExited||match.MainWindowHandle!=window||!Match(match,window)||!match.CloseMainWindow())
                throw new ApplicationException("主窗口已变化或没有接受关闭请求，请手动检查。");
            for(int i=0;i<12;i++){
                await Task.Delay(150);
                if(match.HasExited)return "刚才的微信主窗口进程已退出。";
                uint pid;
                if(!IsWindowVisible(window)||GetWindowThreadProcessId(window,out pid)==0||pid!=(uint)match.Id)
                    return "微信主窗口已经不显示了，进程仍在，可能已收进托盘。";
            }
            throw new ApplicationException("已发送关闭请求，但窗口仍在。请看看微信是否在等待你的确认。");
        }finally{if(match!=null)match.Dispose();}
    }
    internal static string Open(string fixedTarget,string label){
        if(fixedTarget!="https://www.bing.com/"&&!Directory.Exists(fixedTarget))throw new InvalidOperationException();
        using(Process p=Process.Start(new ProcessStartInfo(fixedTarget){UseShellExecute=true})){
            return "已向 Windows 提交打开"+label+"的请求。";
        }
    }
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
    internal static string Downloads(){
        var id=new Guid("374DE290-123F-4565-9164-39C4925E467B");IntPtr raw;
        Marshal.ThrowExceptionForHR(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out raw));
        try{
            string path=Marshal.PtrToStringUni(raw);
            if(!Regex.IsMatch(path,@"^[a-zA-Z]:\\")||!Directory.Exists(path))throw new ApplicationException("没有找到本机下载文件夹。");
            return Open(path,"下载文件夹");
        }finally{Marshal.FreeCoTaskMem(raw);}
    }
    [StructLayout(LayoutKind.Sequential)] struct Memory {
        public uint Size,Load;
        public ulong Total,Free,Page,PageFree,Virtual,VirtualFree,Extended;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory state);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    internal static async Task<string> Usage(){
        long i,k,u,i2,k2,u2;
        var mem=new Memory{Size=(uint)Marshal.SizeOf(typeof(Memory))};
        if(!GetSystemTimes(out i,out k,out u))throw new ApplicationException("暂时读不到 CPU 数据。");
        await Task.Delay(800);
        if(!GetSystemTimes(out i2,out k2,out u2)||!GlobalMemoryStatusEx(ref mem))throw new ApplicationException("本次采样不完整。");
        long total=k2-k+u2-u;
        if(total<=0||i2<i||i2-i>total)throw new ApplicationException("CPU 采样不稳定，请稍后再试。");
        double cpu=100.0*(total-(i2-i))/total;
        return String.Format("这次短时采样：CPU {0:F0}%，内存 {1}%（可用 {2:F1} GiB）。{3}",cpu,mem.Load,mem.Free/1073741824.0,
            mem.Load>=85?"内存比较紧张，先保存工作，再关闭不用的应用吧。":cpu>=85?"CPU 瞬时占用偏高，建议在任务管理器按 CPU 排序看看。":"暂时没看到明显的资源压力；短时采样不能排除偶发卡顿。");
    }
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class MMEnumerator{}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Devices {
        void EnumAudioEndpoints(int flow,uint state,out IntPtr list);
        void GetDefaultAudioEndpoint(int flow,int role,out Device device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device {
        void Activate(ref Guid iid,uint context,IntPtr options,[MarshalAs(UnmanagedType.IUnknown)]out object endpoint);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Endpoint {
        void RegisterControlChangeNotify(IntPtr value);
        void UnregisterControlChangeNotify(IntPtr value);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float level,ref Guid context);
        void SetMasterVolumeLevelScalar(float level,ref Guid context);
        void GetMasterVolumeLevel(out float level);
        void GetMasterVolumeLevelScalar(out float level);
    }
    internal static string Volume(int percent){
        if(percent<0||percent>100)throw new ArgumentOutOfRangeException("percent");
        Devices devices=null;Device output=null;object raw=null;
        try{
            devices=(Devices)new MMEnumerator();
            devices.GetDefaultAudioEndpoint(0,1,out output);
            var iid=typeof(Endpoint).GUID;
            output.Activate(ref iid,23,IntPtr.Zero,out raw);
            var endpoint=(Endpoint)raw;
            float before,after;var id=Guid.Empty;
            endpoint.GetMasterVolumeLevelScalar(out before);
            endpoint.SetMasterVolumeLevelScalar(percent/100f,ref id);
            endpoint.GetMasterVolumeLevelScalar(out after);
            if(Math.Abs(after*100-percent)>1)throw new ApplicationException("音量读回为 "+Math.Round(after*100)+"%，和请求不一致。");
            return "音量从 "+Math.Round(before*100)+"% 调到了 "+Math.Round(after*100)+"% 。静音开关不变。";
        }finally{
            if(raw!=null)Marshal.ReleaseComObject(raw);
            if(output!=null)Marshal.ReleaseComObject(output);
            if(devices!=null)Marshal.ReleaseComObject(devices);
        }
    }
}
internal sealed partial class Chat {
    DeskPlan plan;
    int issued;
    readonly System.Windows.Threading.DispatcherTimer expiry=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(45)};
    bool operating;
    void DeskControls(){
        expiry.Tick+=delegate{DropPlan();};
        Click("DoPlan",ApplyPlan);
        Click("NoPlan",()=>{DropPlan();Reply("已取消，没有执行。");});
        Click("DeskHelp",()=>Reply("可以说：关闭微信、打开浏览器、打开下载文件夹、把音量调到30%、帮我看看电脑为什么卡。确认卡只保留45秒。\n还可以说「截个图看看这个报错」「半小时后提醒我喝水」。DSH 只接收另行确认的单次任务。"));
    }
    void DropPlan(){
        expiry.Stop();plan=null;Visible("DeskCard",false);Get<TextBlock>("DeskText").Text="";
    }
    void Present(DeskPlan next){
        DropPlan();DropOffer();plan=next;issued=Environment.TickCount;
        Get<TextBlock>("DeskText").Text=next.Label;
        Visible("DeskCard",true);expiry.Start();
        pet.Act(Pose.Think,3);
    }
    async void ApplyPlan(){
        if(plan==null||Busy||writing||taking||pet.Quitting)return;
        if(unchecked((uint)(Environment.TickCount-issued))>=45000){DropPlan();return;}
        var next=plan;DropPlan();operating=true;
        send.IsEnabled=false;pet.Act(Pose.Think,3);
        try{
            string result=await next.Run();
            if(!pet.Quitting){pet.Act(Pose.Love,3);Reply(result);}
        }catch(Exception ex){
            if(!pet.Quitting){
                pet.Act(Pose.Think,4);
                Reply(ex is ApplicationException?ex.Message:"没能确认操作结果，请检查当前窗口、设备或权限。不会自动重试。");
            }
        }finally{operating=false;send.IsEnabled=true;}
    }
    bool PlanInput(string q){
        DropPlan();
        if(q=="电脑助手"){input.Clear();Get<Button>("DeskHelp").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return true;}
        var next=DeskPlan.Parse(q);
        if(next!=null){input.Clear();Add(q,true);Present(next);return true;}
        if(Regex.IsMatch(q,@"^(?:请|帮我|请帮我)?截(?:个|一张)?图(?:看一下|看看|分析一下|分析|帮我看)(.{1,100})$")){
            Add(q,true);input.Text=q;Capture();return true;
        }
        return false;
    }
}
}
