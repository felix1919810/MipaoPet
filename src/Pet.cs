using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Point=System.Windows.Point;

namespace Mipao {
internal sealed class Pet : Window {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly DispatcherTimer tick=new DispatcherTimer();
    readonly Whale girl=new Whale();
    readonly Window bubble=new Window();
    readonly SpeechCard caption=new SpeechCard();
    bool waking;
    double secondLine;
    readonly List<KeyValuePair<DateTime,string>> timers=new List<KeyValuePair<DateTime,string>>();
    readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
    internal readonly Chat Chat;
    internal string Hotkeys="";
    internal bool Quitting;
    bool held,drag,sleep;
    int edge,hugs;
    double lastTouch=-10;
    int streak,zone=-1;
    internal static int Region(double x,double y,bool mirrored){
        if(mirrored)x=1-x;
        return y<.31?0:y>.5&&x>.7?2:y<.56?1:3;
    }
    Point start,origin;
    double last,until,quiet,previous,actionStart;
    internal bool HasTimers{get{return timers.Count!=0;}}
    DateTime meal=DateTime.MinValue;
    Pose action;
    IntPtr handle;
    double Now {get{return clock.Elapsed.TotalSeconds;}}
    internal Pet(){
        Title=Nick.Current+" · 鲸鱼娘";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;Topmost=true;ShowActivated=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Width=Height=Diary.Current.Side;
        Content=girl;
        var area=SystemParameters.WorkArea;Left=area.Right-Width-44;Top=area.Bottom-Height-22;
        Chat=new Chat(this);
        bubble.WindowStyle=WindowStyle.None;bubble.AllowsTransparency=true;bubble.Background=Brushes.Transparent;
        bubble.ResizeMode=ResizeMode.NoResize;bubble.ShowInTaskbar=false;
        bubble.ShowActivated=false;bubble.Topmost=true;bubble.WindowStartupLocation=WindowStartupLocation.Manual;
        bubble.Content=caption;caption.Cursor=Cursors.Hand;
        bubble.MouseRightButtonDown+=delegate{Silence();};
        Chat.LocationChanged+=delegate{if(bubble.IsVisible&&!Quitting)PositionSpeech();};
        bubble.MouseLeftButtonDown+=delegate{Silence();Chat.Open();};
        MouseLeftButtonDown+=Down;MouseMove+=Move;MouseLeftButtonUp+=Up;
        LostMouseCapture+=delegate{if(held){held=drag=false;Snap();}};
        MouseRightButtonUp+=delegate{Silence();Wake();Menu().IsOpen=true;};
        SourceInitialized+=delegate{
            handle=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle).AddHook(Message);
            Hotkeys=RegisterHotKey(handle,101,0x4003,0x4D)?"Ctrl + Alt + M  聊天":"聊天快捷键被占用，双击打开";
            Hotkeys+=RegisterHotKey(handle,102,0x4003,0x53)?"\nCtrl + Alt + S  选区截图":"\n截图快捷键被占用，请用菜单";
        };
        Loaded+=delegate{
            if(tray.Visible)return;
            tray.Icon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
            RefreshName();
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("聊一聊",null,(s,e)=>Chat.Open());
            menu.Items.Add("截图",null,(s,e)=>Chat.Capture());
            menu.Items.Add("叫回桌面",null,(s,e)=>Reset());
            menu.Items.Add("设置",null,(s,e)=>Chat.Open(true));
            menu.Items.Add("退出桌宠",null,(s,e)=>Close());
            tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{Chat.Open();};tray.Visible=true;
            tick.Interval=TimeSpan.FromMilliseconds(50);tick.Tick+=Tick;tick.Start();
            Say(Diary.Current.Nudge?(Diary.Current.Friend==""?"":Diary.Current.Friend+"，")+Diary.Greeting(DateTime.Now.Hour)+" 双击我聊天吧。":"双击聊天，右键打开菜单。");
        };
        Closed+=delegate{
            Quitting=true;tick.Stop();UnregisterHotKey(handle,101);UnregisterHotKey(handle,102);
            tray.Visible=false;tray.Dispose();Chat.Stop();Chat.Close();bubble.Close();
        };
    }
    IntPtr Message(IntPtr h,int msg,IntPtr id,IntPtr param,ref bool done){
        if(msg==0x312&&IsVisible){
            done=true;
            Dispatcher.BeginInvoke(new Action(delegate{
                if(Quitting)return;
                Wake();
                if(id.ToInt32()==101){if(Chat.IsVisible)Chat.Fold();else Chat.Open();}
                if(id.ToInt32()==102)Chat.Capture();
            }));
        }
        if(msg==0x007E)Dispatcher.BeginInvoke(new Action(Reset));
        return IntPtr.Zero;
    }
    internal void RefreshName(){
        Title=Nick.Current+" · 鲸鱼娘";
        tray.Text=Nick.Current+"  ·  双击聊天，右键菜单";
    }
    void ResizePet(){
        var area=Work();
        double center=Left+Width/2, bottom=Top+Height;
        double size=Width<180?218:Width<250?282:158;
        Width=Height=size;Diary.Current.Side=size;Diary.Current.Save();
        Left=edge<0?area.Left:edge>0?area.Right-size:center-size/2;
        Top=bottom-size;
        Silence();Snap();
    }
    void Reset(){Silence();edge=0;girl.Undock();Left=SystemParameters.WorkArea.Right-Width-28;Top=SystemParameters.WorkArea.Bottom-Height-12;Wake();Show();}
    ContextMenu Menu(){
        var m=new ContextMenu{PlacementTarget=this,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint,FontFamily=new FontFamily("Microsoft YaHei UI"),
            FontSize=13,Background=Brushes.White,BorderBrush=Brushes.LightSteelBlue,Padding=new Thickness(4)};
        Action<string,Action> item=(s,a)=>{
            var it=new MenuItem{Header=s,Foreground=new SolidColorBrush(Color.FromRgb(34,58,108)),Padding=new Thickness(9,6,12,6)};
            it.Click+=delegate{a();};m.Items.Add(it);
        };
        item("聊聊天",()=>Chat.Open());((MenuItem)m.Items[0]).InputGestureText="Ctrl+Alt+M";
        item("选区截图",Chat.Capture);((MenuItem)m.Items[1]).InputGestureText="Ctrl+Alt+S";
        m.Items.Add(new Separator());
        item("喂一碗白饭",()=>Perform(Pose.Lunch,12));
        item("抱一下",()=>Perform(Pose.Hug,4));
        item("给我加油",()=>Perform(Pose.Cheer,3.6));
        item("哄她睡觉",()=>{Sleep();Say("给我留一小块枕头就好……");});
        item("动作放映室",()=>new Studio(Nick.Current).Show());
        m.Items.Add(new Separator());
        item("切换大小 · 小 / 中 / 大",ResizePet);
        item("叫回桌面",Reset);
        item("设置",()=>Chat.Open(true));
        item("退出桌宠",Close);return m;
    }
    Point CursorPoint(){
        var p=Forms.Cursor.Position;
        return PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(new Point(p.X,p.Y));
    }
    Rect Work(){
        var p=PointToScreen(new Point(Width*.5,Height*.5));
        var r=Forms.Screen.FromPoint(new System.Drawing.Point((int)p.X,(int)p.Y)).WorkingArea;
        var trans=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
        return new Rect(trans.Transform(new Point(r.Left,r.Top)),trans.Transform(new Point(r.Right,r.Bottom)));
    }
    static double Bound(double v,double lo,double hi){return Math.Max(lo,Math.Min(hi,v));}
    internal static int Side(double left,double width,Rect area){
        return left<=area.Left+14?-1:left+width>=area.Right-14?1:0;
    }
    void Down(object s,MouseButtonEventArgs e){
        waking=girl.Mode==Pose.Sleep||sleep;
        Wake();
        if(e.ClickCount>=2){Silence();Chat.Open();return;}
        held=true;start=CursorPoint();origin=new Point(Left,Top);CaptureMouse();
    }
    void Move(object s,MouseEventArgs e){
        if(!held)return;
        Vector v=CursorPoint()-start;
        if(!drag&&v.Length<5)return;
        drag=true;edge=0;girl.Undock();Silence();Left=origin.X+v.X;Top=origin.Y+v.Y;
    }
    void Up(object s,MouseButtonEventArgs e){
        if(!held)return;
        held=false;ReleaseMouseCapture();
        if(drag){drag=false;Snap();return;}
        if(waking){
            Act(Pose.Float,2.2,1.1,"wink");
            Say("唔……是你呀。再靠一会儿嘛。");return;
        }
        var pt=e.GetPosition(girl);
        int touched=Region(pt.X/Width,pt.Y/Height,edge>0);
        streak=zone==touched&&Now-lastTouch<3?streak+1:1;
        lastTouch=Now;zone=touched;girl.Touch(zone,Now);
        string[] words;
        if(edge!=0){
            girl.PeekTap(Now);
            Act(Pose.Hide,2,1.2,"wink");
            words=new[]{"嘘，我只露了半张脸也能被你发现呀。","这边有点挤，拉我出来嘛。"};
        }else if(zone==0){
            if(streak>=3){Act(Pose.Shy,3,1.1,"blush");words=new[]{"再揉下去，我的刘海就要翘起来啦……","好啦好啦，换我摸摸你！"};}
            else{Act(Pose.Float,2,1.15,"blush");words=new[]{"嗯……这里，再摸一下。","你摸到我的呆毛啦！"};}
        }else if(zone==1){
            Act(Pose.Float,1.7,1.2,"wink");words=new[]{"眨一下眼，是我们的小暗号。","今天也想挨着你。"};
        }else if(zone==2){
            Act(Pose.Float,1.7,1.4,"surprise");words=new[]{"哎呀！尾巴尖最怕痒啦！","刚才那下水花可不算我泼的。"};
        }else{
            Act(Pose.Hug,2.6,1.1,"smile");words=new[]{"来，抱一小会儿。","今天的抱抱还没领完呢！"};
        }
        Say(words[hugs++%words.Length]);
    }
    void Snap(){
        var r=Work();edge=Side(Left,Width,r);Top=Bound(Top,r.Top,r.Bottom-Height);
        Left=girl.Dock(edge,Width,r,Left);
        girl.Mode=edge==0?Pose.Float:Pose.Hide;
        Wake();if(edge!=0)Say("我就偷偷看一眼。");
    }
    internal void Place(Window w){
        var r=Work();
        w.Height=Math.Min(564,r.Height);w.Width=Math.Min(398,r.Width);
        bool left=Left-w.Width+23>=r.Left;
        double x=left?Math.Min(Left+23,r.Right-178)-w.Width:Math.Max(Left+Width-23,r.Left+178);
        w.Left=Bound(x,r.Left,r.Right-w.Width);w.Top=Bound(Top+Height-w.Height,r.Top,r.Bottom-w.Height);
    }
    bool PositionSpeech(){
        Rect screen=Work(),box=Rect.Empty;
        Rect pet=Rect.Intersect(screen,new Rect(Left,Top,Width,Height));
        if(pet.IsEmpty){Silence();return false;}
        Rect panel=Chat.IsVisible?new Rect(Chat.Left,Chat.Top,Chat.ActualWidth,Chat.ActualHeight):Rect.Empty;
        foreach(double width in new[]{276.0,218,174,144}){
            caption.Measure(new Size(width,Double.PositiveInfinity));
            box=SpeechCard.Locate(screen,pet,panel,new Size(Math.Min(width,Math.Ceiling(caption.DesiredSize.Width)+2),Math.Ceiling(caption.DesiredSize.Height)+1));
            if(!box.IsEmpty)break;
        }
        if(box.IsEmpty){Silence();return false;}
        bubble.Width=box.Width;bubble.Height=box.Height;bubble.Left=box.X;bubble.Top=box.Y;
        caption.Aim(box.Y<pet.Top,(pet.Left+pet.Width/2-box.X)/box.Width);
        return true;
    }
    internal void Say(string s,bool force=false){
        if(!IsVisible||Quitting||drag||String.IsNullOrWhiteSpace(s))return;
        secondLine=0;
        if(!sleep)Speak(s);
        if(!Diary.Current.Balloons||Chat.Capturing||(!force&&Chat.InPreferences))return;
        caption.Set(Nick.Current,s,Now<until?action:girl.Mode);
        if(!PositionSpeech())return;
        quiet=Now+Math.Max(3.4,Math.Min(10,1.8+s.Length*.19));
        bubble.Topmost=Topmost;
        if(!bubble.IsVisible)bubble.Show();
        if(SystemParameters.ClientAreaAnimation){
            var lift=new TranslateTransform();caption.RenderTransform=lift;
            lift.BeginAnimation(TranslateTransform.YProperty,new System.Windows.Media.Animation.DoubleAnimation(
                bubble.Top<Top?5:-5,0,TimeSpan.FromMilliseconds(180)){DecelerationRatio=1});
            caption.BeginAnimation(OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.15,1,TimeSpan.FromMilliseconds(170)));
        }
    }
    internal void Silence(){secondLine=0;if(bubble.IsVisible)bubble.Hide();caption.Set("","",Pose.Float);quiet=0;}
    string speech="";
    double saidAt;
    internal void Speak(string line){
        speech=line==null?"":line.Substring(0,Math.Min(60,line.Length));saidAt=Now;
    }
    internal static double MouthAt(string line,double dt){
        // One eased articulation per short group, not a full jaw cycle per glyph.
        // Zero is the original drawing. Finish each group before the time limit.
        if(String.IsNullOrEmpty(line)||dt<0||dt>=4.6)return -1;
        double at=0;
        for(int i=0;i<line.Length;){
            if(!Char.IsLetterOrDigit(line[i])){
                bool stop=Char.IsPunctuation(line[i]);
                while(i<line.Length&&!Char.IsLetterOrDigit(line[i]))i++;
                if(at>0)at+=stop?.29:.13;
                if(dt<at)return 0;
                continue;
            }
            int start=i;
            while(i<line.Length&&Char.IsLetterOrDigit(line[i])&&i-start<3)i++;
            int count=i-start;
            double span=.32+.065*count;
            if(at+span>4.6)break;
            if(dt<at+span){
                double u=(dt-at)/span;
                double wave=Math.Sin(Math.PI*u);
                return wave*wave*(.44+.095*count);
            }
            at+=span;
        }
        return -1;
    }
    internal void Wake(){secondLine=0;sleep=false;last=Now;until=0;girl.Tail=1;girl.Expression="normal";speech="";}
    internal void Sleep(){Wake();sleep=true;}
    internal void Perform(Pose pose,double duration){
        Act(pose,duration);
        Say(SpeechCard.Cue(pose,0));
        if(bubble.IsVisible)secondLine=actionStart+SpeechCard.Beat(pose);
    }
    internal void Act(Pose pose,double duration,double speed=1,string face="normal"){Wake();action=pose;actionStart=Now;girl.Express(face,actionStart);until=actionStart+duration;girl.Tail=speed;}
    internal static Pose Dance(double elapsed){
        if(elapsed<.35||elapsed>=1.59)return Pose.Spin;
        return (Pose)((int)Pose.Spin+((int)((elapsed-.35)/.155)+1)%4);
    }
    internal string Remind(int minutes,string task){
        if(timers.Count>=12)return "提醒装满了，先说「取消提醒」清空吧。";
        var at=DateTime.Now.AddMinutes(minutes);
        timers.Add(new KeyValuePair<DateTime,string>(at,task));
        return "好呀，"+at.ToString("HH:mm")+" 叫你"+task+"。记得别退出桌宠哦。";
    }
    internal void ClearTimers(){timers.Clear();}
    void Tick(object sender,EventArgs e){
        if(!IsVisible||Quitting)return;
        double now=Now;
        if(now>=quiet&&bubble.IsVisible)Silence();
        if(secondLine>0&&now>=secondLine){
            secondLine=0;
            if(now<until&&bubble.IsVisible&&!Chat.Busy)Say(SpeechCard.Cue(action,now-actionStart));
        }
        
        if(now-previous>.65){
            previous=now;
            var dt=DateTime.Now;
            if(!held&&!sleep&&now>until&&now>quiet&&!Brain.Meal(dt))Chat.Nudge(now,dt);
            if(Chat.Meals&&Brain.Meal(dt)&&meal!=dt.Date.AddHours(dt.Hour)&&!held&&!Chat.Busy){
                meal=dt.Date.AddHours(dt.Hour);Act(Pose.Lunch,20);Say("开饭啦！今天也要好好吃饭哦。");
            }
            for(int i=timers.Count-1;i>=0;i--)if(dt>=timers[i].Key){
                string s="时间到啦！别忘了"+timers[i].Value+"～";timers.RemoveAt(i);Act(Pose.Love,4);Chat.Add(s,false);Say(s,true);
                tray.ShowBalloonTip(4500,Nick.Current+"提醒",s,Forms.ToolTipIcon.Info);
            }
        }
        var state=Brain.State(drag,Chat.Busy,edge!=0,action,now<until,sleep||now-last>180);
        if(state==Pose.Spin)state=Dance(now-actionStart);
        if(state==Pose.Sleep&&girl.Mode!=Pose.Sleep&&!sleep&&!bubble.IsVisible&&!Chat.IsVisible&&Diary.Current.Nudge)
            Say("我眯一小会儿……摸摸头就醒。");
        if(now>=until){girl.Tail=1;girl.Expression="normal";}
        girl.Still=Diary.Current.Still;
        girl.Mouth=Chat.Busy||!Diary.Current.Lips||state!=Pose.Float?-1:MouthAt(speech,now-saidAt);
        bool active=drag||now<until||girl.Mouth>=0||state==Pose.Hide||state==Pose.Think||now-last<1.2;
        var interval=TimeSpan.FromMilliseconds(state==Pose.Sleep?95:active?33:50);
        if(tick.Interval!=interval)tick.Interval=interval;
        if(state==Pose.Float||state==Pose.Hide||state==Pose.Think){
            var mouse=CursorPoint();
            girl.Look((mouse.X-Left-Width*.5)/285,(mouse.Y-Top-Height*.41)/236,now-girl.Time);
        }else girl.Look(0,0,now-girl.Time);
        girl.Advance(state,now,actionStart,until,Left);
    }
}
}



