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
    internal bool Busy {get{return cancel!=null;}}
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
        Click("Save",()=>{try{Home.Save(secret.Password);secret.Clear();KeyState();}catch{Note("无法保存，请确认密钥和本地目录。");}});
        Click("Forget",()=>{try{File.Delete(Home.FileAt("key.bin"));secret.Clear();KeyState();}catch{Note("删除失败，请检查本机权限。");}});
        Get<CheckBox>("Top").Click+=delegate{Topmost=pet.Topmost=Get<CheckBox>("Top").IsChecked==true;};
        Click("Clean",Clean);Click("Capture",Capture);Click("Discard",()=>Attach(null));
        Click("Rice",()=>Command("吃饭"));Click("Hug",()=>Command("贴贴"));Click("Focus",()=>Command("25分钟后提醒我起来活动一下"));
        Click("Send",Submit);
        input.TextChanged+=delegate{if(input.Text.Length!=0)pet.Wake();Visible("Hint",input.Text.Length==0);};
        input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;Submit();}};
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
        CompanionControls();RefreshName();Switch(0);Welcome();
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
    internal void Fold(){secret.Clear();Hide();}
    internal void Open(bool settings=false){
        CancelPrompt();pet.Silence();pet.Wake();
        if(!IsVisible){pet.Place(this);Show();}
        Activate();Settings(settings);
    }
    void Settings(bool on){
        Visible("Preferences",on);Visible("Main",!on);
        if(on){
            Get<TextBox>("NameInput").Text=Nick.Current;
            Get<TextBlock>("NameNotice").Text="1–12 个字符，在线和 DSH 对话会使用这个名字。";
            DiaryFields();KeyState();
            Get<TextBlock>("Cli").Text=(Dsh.Find()==null?"没有找到支持的 dsh.exe 或 Desktop dsh.cmd。":"已发现 DSH，提交前会显示程序路径。")+"\nDSH 使用它自己的环境和凭据，不读取这里保存的密钥。";
            Get<TextBlock>("Keys").Text=pet.Hotkeys+"\n拖动换位置，双击聊天，右键打开菜单。\n3 分钟没互动就睡觉。提醒仅在运行时有效。";
        }else{secret.Clear();input.Focus();}
    }
    void KeyState(){
        Get<TextBlock>("KeyStatus").Text=(Home.Valid(Home.Key())?(File.Exists(Home.FileAt("key.bin"))?"已配置本机密钥":"将使用 DEEPSEEK_API_KEY"):"未配置有效密钥")+" · 仅用于 DeepSeek 在线对话。手动保存的密钥由当前 Windows 用户加密。";
    }
    void Note(string s){MessageBox.Show(this,s,Nick.Current,MessageBoxButton.OK,MessageBoxImage.Information);}
    void Switch(int m){
        if(Busy)return;
        if(mode!=m){CancelPrompt();DropOffer();memory.Clear();if(m!=1)Attach(null);}
        mode=m;
        string[] names={"Offline","Online","Agent"};
        for(int i=0;i<3;i++){
            var b=Get<Button>(names[i]);b.Background=ColorOf(i==m?"#4168E6":"#E6EEFF");b.Foreground=i==m?Brushes.White:ColorOf("#345798");
        }
        Get<TextBlock>("Status").Text=new[]{"离线陪伴","在线 · DeepSeek","DSH · 单次确认"}[m];
        Get<TextBlock>("Hint").Text=new[]{"想和"+Nick.Current+"说点什么？","发给 DeepSeek，Shift + Enter 换行","输入一次性的 DSH 任务"}[m];
        Get<System.Windows.Shapes.Ellipse>("Lamp").Fill=ColorOf(m==0?"#859ABD":m==1?"#30BFA0":"#EBA445");
        if(m==1&&!Home.Valid(Home.Key()))Add("在线聊天需要 API Key，点右上角齿轮就能设置哦。",false);
        if(m==2)Add("只把本次输入交给本机 DSH，不附带聊天记录或截图。请先确认运行程序是你信任的版本。",false);
    }
    internal void Add(string text,bool mine){
        var box=new TextBox{Text=text,IsReadOnly=true,IsReadOnlyCaretVisible=false,BorderThickness=new Thickness(0),Background=Brushes.Transparent,
            Foreground=mine?Brushes.White:ColorOf("#253B64"),TextWrapping=TextWrapping.Wrap,FontSize=14,Padding=new Thickness(0),Cursor=Cursors.IBeam};
        TextBlock.SetLineHeight(box,22);
        var b=new Border{Child=box,Padding=new Thickness(11,9,11,9),Margin=new Thickness(0,2,0,8),MaxWidth=289,
            CornerRadius=mine?new CornerRadius(15,4,15,15):new CornerRadius(4,15,15,15),Background=mine?ColorOf("#466EE5"):Brushes.White,
            HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left};
        if(feed.Children.Count>=40)feed.Children.RemoveAt(0);
        feed.Children.Add(b);
        Get<ScrollViewer>("Scroll").ScrollToEnd();
    }
    internal void Reply(string s){Add(s,false);pet.Speak(s);pet.Say(s);}
    internal void Stop(){CancelPrompt();if(cancel!=null)cancel.Cancel();}
    void Clean(){
        if(Busy){Reply("请先停止当前请求再清理哦。");return;}
        CancelPrompt();DropOffer();memory.Clear();feed.Children.Clear();input.Clear();secret.Clear();Attach(null);pet.Silence();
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
        CancelPrompt();
        taking=true;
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
        if(q=="脸红"||q=="害羞"){pet.Act(Pose.Float,5,1,"blush");Reply("你再这样看我，脸都要烫啦……");return true;}
        if(q=="眨眼"){pet.Act(Pose.Float,3,1,"wink");Reply("咕噜，给你一个小暗号！");return true;}
        if(q=="惊讶"){pet.Act(Pose.Float,3,1,"surprise");Reply("哇！真的吗？");return true;}
        if(q=="转圈"||q=="转个圈"){pet.Act(Pose.Spin,3);Reply("看好啦，鲸鱼娘的海上华尔兹！");return true;}
        if(q=="藏饭碗"){pet.Act(Pose.Shy,5);Reply("我才没有偷偷加餐呢……");return true;}
        if(q=="抱抱"){pet.Act(Pose.Hug,5);Reply("接住你啦，先靠一会儿。");return true;}
        if(q=="清理缓存"||q=="释放内存"){Clean();return true;}
        if(q=="截图"||q=="截屏"){Capture();return true;}
        if(q=="吃饭"||q=="喂饭"||q=="吃白米饭"||q=="喂白饭"||q=="开饭啦"){pet.Act(Pose.Lunch,12);Reply("啊呜！白米饭香香的，你也要记得吃饭呀。");return true;}
        if(q=="睡觉"||q=="晚安"){pet.Sleep();Reply("那我抱着小鲸鱼睡啦，摸摸我就醒。");return true;}
        if(q=="贴贴"||q=="摸摸"||q=="摸摸头"){pet.Act(Pose.Love,3);Reply("啵！今天的小心心全都给你。");return true;}
        if(q=="取消提醒"){pet.ClearTimers();Reply("已经取消所有待办提醒。");return true;}
        if(Brain.Reminder(q,out n,out item)){Reply(pet.Remind(n,item));return true;}
        return false;
    }
    async void Submit(){
        if(Busy){Stop();return;}
        if(taking||writing)return;
        string q=input.Text.Trim();
        if(q==""&&image==null)return;
        if(image!=null&&mode!=1){Note("截图仍在本机，请先切到「在线」或移除截图。");return;}
        if(q=="")q="请解释这张截图的重点，并给出下一步建议。";
        pet.Wake();
        if(image==null&&Command(q)){input.Clear();return;}
        if(mode==0){input.Clear();Add(q,true);
            if(System.Text.RegularExpressions.Regex.IsMatch(q,"累|难过|烦|伤心|焦虑|压力"))pet.Act(Pose.Hug,5);
            Reply(Brain.Offline(q));return;}
        Dsh cli=null;string key=null;
        if(mode==1){
            key=Home.Key();
            if(!Home.Valid(key)){Settings(true);secret.Focus();return;}
            if(image!=null&&MessageBox.Show(this,"将所选截图、问题和本轮对话上下文发送至 api.deepseek.com，可能产生费用。已确认没有隐私内容吗？","确认发送截图",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        }else{
            cli=Dsh.Find();
            if(cli==null){Reply("没有发现支持的 DSH，请检查 PATH 和版本。");return;}
            if(MessageBox.Show(this,"只向下方 DSH 提交本次任务。会请求只读权限，但它可能读取文件、联网、留存会话并计费。只运行信任的程序和任务。\n\n"+cli.Label+"\n\n"+q.Substring(0,Math.Min(160,q.Length)),"确认调用本机 DSH",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        }
        cancel=new CancellationTokenSource();
        var token=cancel.Token;
        byte[] pic=image;Attach(null);input.Clear();Add((pic!=null?"[选区截图] ":cli!=null?"[DSH] ":"")+q,true);
        bool answered=false;
        send.Content="停止";pet.Say("咕噜，正在想啦…");
        try{
            string result=cli==null?await Brain.Ask(key,Brain.Payload(memory,q,pic),token,pic==null):await cli.Run(q,token);
            token.ThrowIfCancellationRequested();
            if(cli==null){
                var r=Reaction.ForChat(result,q);
                if(memory.Count>=6)memory.RemoveAt(0);
                memory.Add(new Round{Q=(pic==null?"":"[上轮截图已移除] ")+q,A=r.Reply,History=r.History()});
                answered=true;Respond(r,true);
            }else{answered=true;pet.Wake();Reply(result);}
        }catch(OperationCanceledException){Reply(token.IsCancellationRequested?"已停止等待。":"请求超时啦，稍后再试吧。");}
        catch(ApplicationException e){Reply(e.Message);}
        catch(System.Net.Http.HttpRequestException){Reply("连接 DeepSeek 失败，请检查网络后重试。");}
        catch(Exception){Reply(cli==null?"处理在线回答时遇到问题，请稍后再试。":"未能完成 DSH 任务，请检查本机配置。");}
        finally{
            cancel.Dispose();cancel=null;send.Content="发送  ↑";
            if(!answered&&!pet.Quitting&&input.Text.Length==0&&cli==null){input.Text=q;if(pic!=null)Attach(pic);}
        }
    }
}
}

