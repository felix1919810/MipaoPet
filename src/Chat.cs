using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mipao {
internal sealed partial class Chat : Window {
    Border root;
    Pet pet;
    StackPanel feed;
    TextBox input;
    PasswordBox secret;
    Button send;
    int mode;
    byte[] image;
    List<Round> memory=new List<Round>();
    CancellationTokenSource cancel;
    bool taking;
    internal bool Capturing{get{return taking||viewing!=null;}}
    internal bool InPreferences{get{return IsVisible&&Get<FrameworkElement>("Preferences").IsVisible;}}
    internal bool Busy {get{return cancel!=null||operating;}}
    internal bool Meals {get{return Get<CheckBox>("Meals").IsChecked==true;}}
    T Get<T>(string name) where T:class{return (T)root.FindName(name);}
    void Click(string name,Action action){Get<Button>(name).Click+=delegate{action();};}
    void Visible(string name,bool on){Get<UIElement>(name).Visibility=on?Visibility.Visible:Visibility.Collapsed;}
    static Brush ColorOf(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    internal Chat(Pet owner){
        pet=owner;
        Title=Nick.Current+" · 聊天";WindowStyle=WindowStyle.None;AllowsTransparency=true;
        ResizeMode=ResizeMode.NoResize;Background=Brushes.Transparent;ShowInTaskbar=false;Topmost=true;
        Width=398;Height=564;WindowStartupLocation=WindowStartupLocation.Manual;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Chat.xaml"))root=(Border)XamlReader.Load(stream);
        Content=root;Get<ImageBrush>("Face").ImageSource=Whale.Frame(Pose.Float);
        feed=Get<StackPanel>("Feed");input=Get<TextBox>("Input");secret=Get<PasswordBox>("Secret");send=Get<Button>("Send");
        Get<Border>("Bar").MouseLeftButtonDown+=delegate{if(Mouse.LeftButton==MouseButtonState.Pressed)DragMove();};
        PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){Fold();e.Handled=true;}};
        Closing+=(s,e)=>{if(!pet.Quitting){e.Cancel=true;Fold();}};
        Click("Close",Fold);Click("Gear",()=>Settings(!Get<UIElement>("Preferences").IsVisible));Click("Back",()=>Settings(false));
        Click("Offline",()=>Switch(0));Click("Online",()=>Switch(1));Click("Agent",()=>Switch(2));
        Click("Save",SaveKey);
        secret.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;if(!e.IsRepeat)SaveKey();}};
        secret.PasswordChanged+=delegate{Visible("KeyPlaceholder",secret.Password.Length==0&&keyConfigured);};
        Click("TryKey",TryKey);
        Click("TestDsh",TestDsh);
        Click("PickDsh",()=>ChooseDsh("file"));Click("AutoDsh",()=>ChooseDsh("auto"));
        Click("PickDshFolder",()=>ChooseDsh("directory"));Click("ApplyDsh",()=>ChooseDsh("text"));
        Get<TextBox>("DshPath").PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Enter){e.Handled=true;if(!e.IsRepeat)ChooseDsh("text");}
        };
        Click("Forget",()=>{if(Busy)return;try{File.Delete(Home.FileAt("key.bin"));secret.Clear();KeyState();}catch{Note("删除失败，请检查本机权限。");}});
        Get<CheckBox>("Top").Click+=delegate{Topmost=pet.Topmost=Get<CheckBox>("Top").IsChecked==true;};
        Click("Clean",Clean);Click("Capture",Capture);Click("Discard",()=>Attach(null));
        Click("Rice",()=>Command("吃饭"));Click("Hug",()=>Command("贴贴"));Click("Focus",()=>Command("25分钟后提醒我起来活动一下"));
        Click("Cuddle",()=>Command("抱抱"));
        Click("Send",Submit);
        input.TextChanged+=delegate{if(input.Text.Length!=0){DropPlan();pet.Wake();}Visible("Hint",input.Text.Length==0);};
        input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;if(!e.IsRepeat)Submit();}};
        Get<Image>("Photo").MouseLeftButtonDown+=delegate{
            var pic=Get<Image>("Photo").Source;
            if(pic==null)return;
            new Window{Title="截图预览 · 尚未发送",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterScreen,
                Width=Math.Min(SystemParameters.WorkArea.Width*.82,pic.Width+36),Height=Math.Min(SystemParameters.WorkArea.Height*.82,pic.Height+60),
                MinWidth=270,MinHeight=180,Content=new Image{Source=pic,Stretch=Stretch.Uniform}}.ShowDialog();
        };
        Click("SaveName",()=>Rename(Get<TextBox>("NameInput").Text.Trim()));
        Click("ResetName",()=>Rename(Nick.Default));
        Get<TextBox>("NameInput").PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Enter){e.Handled=true;Rename(Get<TextBox>("NameInput").Text.Trim());}
        };
        DeskControls();CompanionControls();FeatureControls();BillingControls();RefreshName();Switch(0);Welcome();
    }
    void RefreshName(){
        Title=Nick.Current+" · 聊天";
        Get<TextBlock>("Nickname").Text=Nick.Current;
        Get<TextBlock>("Nickname").ToolTip=Nick.Current;
        if(mode==0)Get<TextBlock>("Hint").Text="想和"+Nick.Current+"说点什么？";
        pet.RefreshName();
    }
    void Rename(string value){
        var status=Get<TextBlock>("NameNotice");
        if(Busy){status.Text="等当前回复结束再改名吧。";return;}
        if(!Nick.Valid(value)){status.Text="请输入 1–12 个字符，以文字或数字开头，可含空格、·、-、_。";return;}
        try{Nick.Change(value);}
        catch(Exception){status.Text="没有保存成功，请检查本机目录权限。";return;}
        Get<TextBox>("NameInput").Text=Nick.Current;
        DropOffer();memory.Clear();RefreshName();pet.Act(Pose.Love,2.6);
        status.Text="已保存！以后就叫我「"+Nick.Current+"」吧。";
        Add("记住啦！以后叫我"+Nick.Current+"，我就游过来～",false);
    }
    void Welcome(){
        Add("我是"+Nick.Current+"，今天也想黏在你旁边～\n摸摸头、喂口饭，或者让我提醒你喝水吧。",false);
        Add("试试说「10分钟后提醒我休息」。\n双击我可以聊天，拖到屏幕边上我就藏好啦。",false);
    }
    internal void Fold(){EndWatch();DropPlan();secret.Clear();Hide();}
    internal void Open(bool settings=false){
        CancelPrompt();pet.Silence();pet.Wake();
        if(!IsVisible){pet.Place(this);Show();}
        Activate();Settings(settings);
    }
    void Settings(bool on){
        Visible("Preferences",on);Visible("Main",!on);
        if(on){
            pet.Silence();EndWatch();Page("Home");
            DropPlan();Get<TextBox>("NameInput").Text=Nick.Current;
            Get<TextBlock>("NameNotice").Text="1–12 个字符，在线和 DSH 对话会使用这个名字。";
            DiaryFields();KeyState();
            CliState();
            Get<TextBlock>("Keys").Text=pet.Hotkeys+"\n拖动换位置，双击聊天，右键打开菜单。\n3 分钟没互动就睡觉。提醒仅在运行时有效。";
        }else{secret.Clear();input.Focus();}
    }
    int scanId;
    async void CliState(){
        var id=++scanId;
        var label=Get<TextBlock>("Cli");
        label.Foreground=ColorOf("#516588");label.Text="正在检查 DSH 入口…";
        try{
            var cli=await Task.Run(()=>Dsh.Find());
            if(id!=scanId||pet.Quitting)return;
            label.Foreground=ColorOf(cli==null||cli.Unavailable!=null?"#95542E":"#197364");
            label.Text=cli==null?
                (Dsh.Manual?"上次选择的路径已不可用，请重新选择或恢复自动识别。":"没找到可用的 DSH 入口。可直接选安装目录，或粘贴完整路径。"):
                cli.Status(Dsh.Manual);
        }catch{if(id==scanId)label.Text="自动查找失败，请手动选择安装目录。";}
    }
    async void TestDsh(){
        if(Busy||writing||taking)return;
        var cli=Dsh.Find();
        if(cli==null){CliState();return;}
        if(cli.Unavailable!=null){Note(cli.Unavailable);return;}
        if(MessageBox.Show(this,"只检查下方程序的 headless 命令帮助，不提交聊天、截图或模型请求。\n\n"+cli.Label+
           "\n\n请只运行你信任的程序。","测试 DSH 入口",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        int id=++scanId;
        var label=Get<TextBlock>("Cli");var button=Get<Button>("TestDsh");
        button.IsEnabled=false;label.Text="正在检查 headless 入口…";
        cancel=new CancellationTokenSource();
        string error=null;
        try{await cli.Probe(cancel.Token);}
        catch(OperationCanceledException){error="入口测试已停止或超时。";}
        catch(ApplicationException e){error=e.Message;}
        catch(Exception){error="无法启动 DSH，请检查安装文件及运行权限。";}
        finally{cancel.Dispose();cancel=null;button.IsEnabled=true;}
        if(pet.Quitting||id!=scanId)return;
        label.Foreground=ColorOf(error==null?"#197364":"#95542E");
        label.Text=(error??"✓ 命令行入口正常 · 未测试账号或余额。")+"\n"+cli.Label;
    }
    internal static Microsoft.Win32.OpenFileDialog DshFiles(){
        return new Microsoft.Win32.OpenFileDialog{
            Title="选择已安装的 DSH 程序或命令行入口",
            Filter="所有文件 (*.*)|*.*|程序和启动脚本|*.exe;*.cmd;*.ps1;*.lnk",
            FilterIndex=1,CheckFileExists=true,CheckPathExists=true,Multiselect=false,AddExtension=false
        };
    }
    sealed class DialogOwner:System.Windows.Forms.IWin32Window{
        public IntPtr Handle{get;private set;}
        internal DialogOwner(Window w){Handle=new System.Windows.Interop.WindowInteropHelper(w).Handle;}
    }
    void ChooseDsh(string source){
        if(Busy)return;
        var box=Get<TextBox>("DshPath");
        try{
            string path=null;
            if(source=="file"){
                var picker=DshFiles();
                if(picker.ShowDialog(this)!=true)return;
                path=picker.FileName;
            }else if(source=="directory"){
                using(var picker=new System.Windows.Forms.FolderBrowserDialog{
                    Description="选择 DSH 安装目录（此窗口只显示文件夹）",ShowNewFolderButton=false}){
                    if(picker.ShowDialog(new DialogOwner(this))!=System.Windows.Forms.DialogResult.OK)return;
                    path=picker.SelectedPath;
                }
            }else if(source=="text")path=box.Text;
            else if(source!="auto")return;
            if(path!=null)box.Text=path;
            Dsh.SelectPath(path);Get<CheckBox>("DshLogin").IsChecked=false;box.Clear();CliState();
        }catch(ApplicationException e){Note(e.Message);}
        catch{Note("未能更新 DSH 设置，请检查路径和目录权限。");}
    }
    bool keyConfigured;
    void KeyState(){
        keyConfigured=Home.Valid(Home.Key());
        Visible("KeyPlaceholder",keyConfigured&&secret.Password.Length==0);
        var label=Get<TextBlock>("KeyStatus");
        label.Foreground=ColorOf(keyConfigured?"#197364":"#516588");
        label.Text=keyConfigured?(File.Exists(Home.FileAt("key.bin"))?"✓ 已配置本机密钥":"✓ 使用 DEEPSEEK_API_KEY")+" · 可测试连接，在线和 DSH 各自配置。":"输入后按回车或点「加密保存」，仅用于在线模式。";
    }
    void SaveKey(){
        if(Busy)return;
        string key=secret.Password.Trim();
        if(!Home.Valid(key)){Note("请输入完整的 DeepSeek API Key，不需要 Bearer 前缀。");return;}
        try{
            Home.Save(key);
            if(Home.Key()!=key)throw new IOException();
            secret.Clear();KeyState();
            Get<TextBlock>("KeyStatus").Text="✓ 已加密保存 · 输入框隐藏了密钥。可点击「测试连接」。";
            if(mode!=1&&MessageBox.Show(this,"密钥已加密保存。现在切到「在线」聊天吗？","保存成功",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
                Switch(1);Settings(false);
            }
        }catch{Note("未能确认保存成功，请检查本机目录权限。");}
    }
    async void TryKey(){
        if(Busy)return;
        if(secret.Password.Length!=0){Note("先保存新密钥，或清空输入框再测试已保存的密钥。");return;}
        var key=Home.Key();
        if(!Home.Valid(key)){Note("还没有配置可用密钥。");return;}
        if(MessageBox.Show(this,"发送一次固定的简短测试，可能计费。不会附带聊天、记忆、昵称或截图。","测试 DeepSeek",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var status=Get<TextBlock>("KeyStatus");
        status.Text="正在测试…";
        cancel=new CancellationTokenSource();
        try{
            await Brain.Ask(key,Brain.TestPayload,cancel.Token);
            status.Foreground=ColorOf("#197364");status.Text="✓ DeepSeek 已返回回答，连接正常。";
        }catch(Exception e){
            status.Foreground=ColorOf("#A44242");
            status.Text=e is ApplicationException?e.Message:"测试未完成，请检查网络后重试。";
        }finally{cancel.Dispose();cancel=null;}
    }
    void Note(string s){MessageBox.Show(this,s,Nick.Current,MessageBoxButton.OK,MessageBoxImage.Information);}
    void Switch(int m){
        if(Busy)return;
        if(mode!=m)EndWatch();
        Visible("Watch",m==1);Visible("WorkspaceCard",m==2);Visible("Shortcuts",m!=2);
        if(mode!=m){DropPlan();CancelPrompt();DropOffer();memory.Clear();if(m!=1)Attach(null);}
        mode=m;
        Visible("DshLogin",m==2);
        if(m!=2)Get<CheckBox>("DshLogin").IsChecked=false;
        string[] names={"Offline","Online","Agent"};
        for(int i=0;i<3;i++){
            var b=Get<Button>(names[i]);b.Background=ColorOf(i==m?"#345FD2":"#00FFFFFF");b.Foreground=i==m?Brushes.White:ColorOf("#345798");
        }
        Get<TextBlock>("Status").Text=new[]{"离线陪伴","在线 · DeepSeek","DSH · 读写"}[m];
        Visible("UsageQuick",m==1);if(m==1)DrawUsage();
        Get<TextBlock>("Hint").Text=new[]{"想和"+Nick.Current+"说点什么？","发给 DeepSeek，Shift + Enter 换行","输入文件任务"}[m];
        Get<System.Windows.Shapes.Ellipse>("Lamp").Fill=ColorOf(m==0?"#859ABD":m==1?"#30BFA0":"#EBA445");
        if(m==1&&!Home.Valid(Home.Key()))Add("在线聊天需要 API Key，点右上角齿轮就能设置哦。",false);
        if(m==2){
            WorkspaceState();
            if(folder==null)Add("选好目录，我就能读文件、写文档和改代码啦。目录会保留到退出米泡，每次发送前请核对。用桌面版登录的话，勾选下方的已保存凭据。",false);
        }
    }
    internal void Add(string text,bool mine){
        var box=new TextBox{Text=text,IsReadOnly=true,IsReadOnlyCaretVisible=false,BorderThickness=new Thickness(0),Background=Brushes.Transparent,
            Foreground=mine?Brushes.White:ColorOf("#253B64"),TextWrapping=TextWrapping.Wrap,FontSize=14,Padding=new Thickness(0),Cursor=Cursors.IBeam};
        TextBlock.SetLineHeight(box,22);
        var b=new Border{Child=box,Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,2,0,10),MaxWidth=289,
            BorderThickness=new Thickness(mine?0:1),BorderBrush=ColorOf("#DEE8FA"),
            CornerRadius=mine?new CornerRadius(17,5,17,17):new CornerRadius(5,17,17,17),
            Background=mine?(Brush)new LinearGradientBrush(Color.FromRgb(47,103,219),Color.FromRgb(90,83,204),25):Brushes.White,
            HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left};
        if(feed.Children.Count>=40)feed.Children.RemoveAt(0);
        feed.Children.Add(b);
        Get<ScrollViewer>("Scroll").ScrollToEnd();
    }
    internal void Reply(string s){Add(s,false);pet.Speak(s);if(Busy)pet.Silence();}
    void Scene(string s){Add(s,false);pet.Say(s);}
    internal void Stop(){billClock.Stop();CloseBalance();EndWatch();CancelPrompt();if(cancel!=null)cancel.Cancel();}
    void Clean(){
        if(Busy){Reply("请先停止当前请求再清理哦。");return;}
        EndWatch();
        DropPlan();CancelPrompt();DropOffer();memory.Clear();feed.Children.Clear();input.Clear();secret.Clear();Attach(null);pet.Silence();
        Dispatcher.BeginInvoke(new Action(()=>{GC.Collect();Reply("桌宠的对话和截图已清空，也请求回收了闲置内存。提醒和密钥都留着哦。");}),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }
    void Attach(byte[] bytes){
        image=bytes;Visible("Attachment",bytes!=null);
        var im=Get<Image>("Photo");im.Source=null;
        if(bytes==null)return;
        using(var data=new MemoryStream(bytes))im.Source=BitmapFrame.Create(data,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
    }
    internal async void Capture(){
        if(taking||Busy||pet.Quitting||writing)return;
        EndWatch();
        CancelPrompt();
        DropPlan();taking=true;
        bool was=IsVisible;bool prefs=Get<UIElement>("Preferences").IsVisible;
        try{
            Hide();pet.Silence();pet.Hide();await Task.Delay(230);
            if(pet.Quitting)return;
            var bytes=Snip.Take();
            if(bytes==null)return;
            was=true;prefs=false;
            // No change of provider without a deliberate user action.
            Attach(bytes);
            if(mode!=1)Add("截图只在本机预览。想让我看图，点「在线」再发送；不需要了就点移除。",false);
        }catch(Exception){was=true;prefs=false;Add("这次没截好，请试试更小的区域，或者检查桌面权限。",false);}
        finally{taking=false;if(!pet.Quitting){pet.Show();if(was)Open(prefs);}}
    }
    bool Command(string q){
        int n;string item;
        if(q.StartsWith("记住")&&q.Length>2){
            var note=q.Substring(2).Trim(' ','：',':','，');
            if(note.Length==0||note.Length>60)Reply("请一次告诉我 1 到 60 个字。");
            else if(Life.Notes.Contains(note))Reply("已经记好啦。");else Offer(note);
            return true;
        }
        if(q=="脸红"||q=="害羞"){pet.Act(Pose.Float,5,1,"blush");Scene("你再这样看我，脸都要烫啦……");return true;}
        if(q=="眨眼"){pet.Act(Pose.Float,3,1,"wink");Scene("咕噜，给你一个小暗号！");return true;}
        if(q=="惊讶"){pet.Act(Pose.Float,3,1,"surprise");Scene("哇！真的吗？");return true;}
        if(q=="转圈"||q=="转个圈"){pet.Act(Pose.Spin,3);Scene("看好啦，鲸鱼娘的海上华尔兹！");return true;}
        if(q=="藏饭碗"){pet.Act(Pose.Shy,5);Scene("我才没有偷偷加餐呢……");return true;}
        if(q=="抱抱"){pet.Perform(Pose.Hug,5);Add("接住你啦，先靠一会儿。",false);return true;}
        if(q=="加油"||q=="给我加油"||q=="打气"||q=="给我打气"){
            pet.Perform(Pose.Cheer,3.6);Add("握紧小拳头，给你打气！慢慢来，我陪着你。",false);return true;
        }
        if(q=="清理缓存"||q=="释放内存"){Clean();return true;}
        if(q=="截图"||q=="截屏"){Capture();return true;}
        if(q=="吃饭"||q=="喂饭"||q=="吃白米饭"||q=="喂白饭"||q=="开饭啦"){pet.Perform(Pose.Lunch,12);Add("啊呜！白米饭香香的，你也要记得吃饭呀。",false);return true;}
        if(q=="睡觉"||q=="晚安"){pet.Sleep();Scene("那我抱着小鲸鱼睡啦，摸摸我就醒。");return true;}
        if(q=="贴贴"||q=="比心"||q=="摸摸"||q=="摸摸头"){pet.Perform(Pose.Love,3);Add("啵！今天的小心心全都给你。",false);return true;}
        if(q=="取消提醒"){pet.ClearTimers();Reply("已经取消所有待办提醒。");return true;}
        if(Brain.Reminder(q,out n,out item)){Reply(pet.Remind(n,item));return true;}
        return false;
    }
    async void Submit(){
        if(Busy){if(cancel!=null)cancel.Cancel();return;}
        if(taking||writing)return;
        string q=input.Text.Trim();
        if(q==""&&image==null)return;
        if(image!=null&&mode!=1){Note("截图仍在本机，请先切到「在线」或移除截图。");return;}
        if(q=="")q="请解释这张截图的重点，并给出下一步建议。";
        pet.Wake();
        bool fileTask=mode==2&&folder!=null;
        if(!fileTask&&image==null&&PlanInput(q))return;
        if(!fileTask&&image==null&&Command(q)){input.Clear();return;}
        if(mode==0){input.Clear();Add(q,true);
            if(System.Text.RegularExpressions.Regex.IsMatch(q,"累|难过|烦|伤心|焦虑|压力"))pet.Act(Pose.Hug,5);
            else if(System.Text.RegularExpressions.Regex.IsMatch(q,"开心|搞定|成功|好耶"))pet.Act(Pose.Spin,2.5);
            else if(System.Text.RegularExpressions.Regex.IsMatch(q,"想你|谢谢|回来啦|到家"))pet.Act(Pose.Love,3,1.3,"blush");
            Scene(Brain.Offline(q));return;}
        Dsh cli=null;string key=null;bool stored=false,writeTask=mode==2;
        string work=null;
        if(mode==1){
            key=Home.Key();
            if(!Home.Valid(key)){Settings(true);Page("Connect");secret.Focus();return;}
            if(image!=null&&MessageBox.Show(this,"将所选截图、问题和本轮对话上下文发送至 api.deepseek.com，可能产生费用。已确认没有隐私内容吗？","确认发送截图",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        }else{
            cli=Dsh.Find();
            if(cli==null){Reply("还没找到 DSH。点设置 → 连接，试试「恢复自动识别」，或粘贴主程序完整路径并应用。");return;}
            if(cli.Unavailable!=null){Reply(cli.Unavailable);return;}
            if(q.Length>500){Note("请把任务拆成 500 字内的步骤，方便逐项确认。");return;}
            if(folder==null&&!PickWorkspace())return;
            try{work=Dsh.Workspace(folder);}catch(Exception){ResetFolder();Note("目录已不可用，请重新选择。");return;}
            stored=Get<CheckBox>("DshLogin").IsChecked==true;
            string auth=stored?"本次允许 DSH 使用它已保存的凭据（优先于环境变量）。米泡不读取 DSH 的密钥。":"使用 DSH 原有命令行配置。";
            const string rights="申请 workspace-write，可读写文件、执行命令。这不是系统沙箱，请使用已备份的可信目录。";
            if(MessageBox.Show(this,"工作目录："+work+"\n\n任务："+q+"\n\n"+rights+"\n"+auth+"\n可能加载项目配置、联网、留存会话并计费。\n\n"+cli.Label,"确认本次读写任务",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            if(pet.Quitting||mode!=2||work!=folder||Busy||!IsVisible)return;
        }
        cancel=new CancellationTokenSource();
        var token=cancel.Token;
        byte[] pic=image;Attach(null);input.Clear();Add((pic!=null?"[选区截图] ":cli!=null?"[DSH] ":"")+q,true);
        bool answered=false;
        send.Content="停止";WorkspaceState();pet.Say(writeTask?"我去工作区看看，等我一下～":"咕噜，正在想啦…");
        try{
            string result=cli==null?await Brain.Ask(key,Brain.Payload(memory,q,pic),token,pic==null):await cli.Run(q,token,stored,work);
            token.ThrowIfCancellationRequested();
            if(cli==null){
                var r=Reaction.ForChat(result,q);
                var suggestion=pic==null?DeskPlan.Parse(q,r.Computer):null;
                if(suggestion!=null){
                    pet.Silence();
                    answered=true;
                    if(IsVisible&&Get<UIElement>("Main").IsVisible&&input.Text.Length==0)Present(suggestion);
                    else Reply("这项操作需要你当面确认，还没有执行。需要时请重新发送。");
                    return;
                }
                if(memory.Count>=6)memory.RemoveAt(0);
                memory.Add(new Round{Q=(pic==null?"":"[上轮截图已移除] ")+q,A=r.Reply,History=r.History()});
                answered=true;Respond(r,true,pic!=null);
            }else{answered=true;pet.Wake();Add("DSH 读写报告 · "+work+"\n"+result,false);pet.Say("报告放好啦，点「打开」核对文件吧。");}
        }catch(OperationCanceledException){Reply(token.IsCancellationRequested?"已停止等待。":"请求超时啦，稍后再试吧。");}
        catch(ApplicationException e){Reply(e.Message);}
        catch(System.Net.Http.HttpRequestException){Reply("连接 DeepSeek 失败，请检查网络后重试。");}
        catch(Exception){Reply(cli==null?"处理在线回答时遇到问题，请稍后再试。":"未能完成 DSH 任务，请检查本机配置。");}
        finally{
            cancel.Dispose();cancel=null;send.Content="发送  ↑";WorkspaceState();
            if(!answered&&writeTask&&!pet.Quitting)Reply("任务可能已部分写入，先看一下目录再决定是否重试。我没有自动重发。");
            if(!answered&&!writeTask&&!pet.Quitting&&input.Text.Length==0){input.Text=q;if(pic!=null)Attach(pic);}
        }
    }
}
}

