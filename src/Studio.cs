using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Mipao {
internal sealed class Studio : Window {
    static readonly Pose[] Modes={Pose.Lunch,Pose.Hug,Pose.Love,Pose.Hide,Pose.Hide,Pose.Cheer};
    static readonly string[] Titles={"吃白饭","抱抱","比心","左探头","右探头","加油"};
    static readonly string[] Notes={"舀一口饭，嚼两下，再咽下去。","伸手，等你抱住，再慢慢放下。","手指合起来，再偷偷眨一下眼。","朝屏幕里看，躲一下，再探出头。","换到右边，手指始终搭在窗沿。","左手一下，右手一下，给你打气！"};
    static readonly double[] Times={5.2,3,3,4,4,3.6};
    readonly DispatcherTimer tick=new DispatcherTimer();
    readonly Stopwatch clock=new Stopwatch();
    readonly Whale actor=new Whale{Width=222,Height=222,VerticalAlignment=VerticalAlignment.Bottom};
    readonly SpeechCard card=new SpeechCard{Width=226,VerticalAlignment=VerticalAlignment.Top};
    readonly Slider seek=new Slider{Minimum=0,Margin=new Thickness(0,14,0,12)};
    readonly Button[] tabs=new Button[Modes.Length];
    readonly TextBlock note=new TextBlock{FontSize=14,TextAlignment=TextAlignment.Center};
    readonly TextBlock stamp=new TextBlock{FontSize=12,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
    readonly CheckBox cycle=new CheckBox{Content="轮播",IsChecked=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(14,0,0,0)};
    readonly Button play=Chip("暂停"),speed=Chip("1×");
    int selected;
    double pos,last,rate=1;
    bool playing=true,setting;
    static Brush ColorOf(string code){return (Brush)new BrushConverter().ConvertFromString(code);}
    static Button Chip(string text){
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(14));
        border.SetValue(Border.PaddingProperty,new Thickness(11,8,11,8));
        border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        var label=new FrameworkElementFactory(typeof(ContentPresenter));
        label.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
        border.AppendChild(label);
        var template=new ControlTemplate(typeof(Button)){VisualTree=border};
        var hover=new Trigger{Property=IsMouseOverProperty,Value=true};
        hover.Setters.Add(new Setter(OpacityProperty,.77));template.Triggers.Add(hover);
        return new Button{Template=template,Content=text,BorderThickness=new Thickness(0),
            Background=ColorOf("#E2EAFF"),Foreground=ColorOf("#314F91"),Margin=new Thickness(2),Cursor=System.Windows.Input.Cursors.Hand};
    }
    readonly string nickname;
    internal Studio():this("米泡"){}
    internal Studio(string name){
        nickname=name;
        Title=name+"  ·  动作放映室";Width=478;Height=604;ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;
        Background=ColorOf("#F5F7FF");Foreground=ColorOf("#273E69");
        var root=new StackPanel{Margin=new Thickness(20,16,20,12)};Content=root;
        var header=new DockPanel{Margin=new Thickness(2,0,2,12)};
        header.Children.Add(new TextBlock{Text="动作放映室",FontSize=21,FontWeight=FontWeights.Bold});
        header.Children.Add(stamp);root.Children.Add(header);
        var tabsRow=new UniformGrid{Rows=1};
        for(int i=0;i<tabs.Length;i++){
            int slot=i;var button=tabs[i]=Chip(Titles[i]);tabsRow.Children.Add(button);
            button.Click+=delegate{cycle.IsChecked=false;Choose(slot);playing=true;play.Content="暂停";};
        }
        root.Children.Add(tabsRow);
        var stage=new Grid{Height=305};
        stage.Children.Add(actor);
        stage.Children.Add(card);
        var panel=new Border{Child=stage,CornerRadius=new CornerRadius(20),Margin=new Thickness(0,12,0,10),
            Background=new LinearGradientBrush(Color.FromRgb(205,243,246),Color.FromRgb(233,226,255),53)};
        root.Children.Add(panel);root.Children.Add(note);root.Children.Add(seek);
        var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
        var again=Chip("重播");
        foreach(var control in new UIElement[]{again,play,speed,cycle})bar.Children.Add(control);
        root.Children.Add(bar);
        root.Children.Add(new TextBlock{Text="离线预览  ·  可拖动进度条逐段检查",Foreground=ColorOf("#637698"),FontSize=12,Margin=new Thickness(0,9,0,0),TextAlignment=TextAlignment.Center});
        again.Click+=delegate{Choose(selected);playing=true;play.Content="暂停";};
        play.Click+=delegate{playing=!playing;play.Content=playing?"暂停":"播放";};
        speed.Click+=delegate{rate=rate==1?.5:1;speed.Content=rate==1?"1×":"0.5×";};
        seek.ValueChanged+=delegate{if(!setting){pos=seek.Value;playing=false;play.Content="播放";Paint();}};
        tick.Interval=TimeSpan.FromMilliseconds(33);
        tick.Tick+=delegate{
            double t=clock.Elapsed.TotalSeconds,delta=t-last;last=t;
            if(!playing||WindowState==WindowState.Minimized)return;
            pos+=delta*rate;
            if(pos>=Times[selected])Choose(cycle.IsChecked==true?(selected+1)%Modes.Length:selected);
            else Paint();
        };
        Choose(0);
        Loaded+=delegate{clock.Start();tick.Start();};
        Closed+=delegate{tick.Stop();clock.Stop();};
    }
    internal void Choose(int n){
        selected=n;pos=0;
        for(int i=0;i<tabs.Length;i++){
            tabs[i].Background=ColorOf(i==n?"#4064D9":"#E2EAFF");
            tabs[i].Foreground=i==n?Brushes.White:ColorOf("#314F91");
        }
        note.Text=Notes[n];setting=true;seek.Maximum=Times[n];setting=false;
        int side=n==3?-1:n==4?1:0;
        actor.Dock(side,222,new Rect(0,0,222,222),0);
        card.HorizontalAlignment=side<0?HorizontalAlignment.Left:side>0?HorizontalAlignment.Right:HorizontalAlignment.Center;
        card.Aim(true,.5+side*.21);
        actor.HorizontalAlignment=side<0?HorizontalAlignment.Left:side>0?HorizontalAlignment.Right:HorizontalAlignment.Center;
        actor.Margin=new Thickness(side<0?-69.375:0,0,side>0?-69.375:0,0);
        actor.PeekTap(1.85);Paint();
    }
    void Paint(){
        setting=true;seek.Value=pos;setting=false;
        actor.Play(Modes[selected],pos,pos,Times[selected]-pos);
        card.Set(nickname,SpeechCard.Cue(Modes[selected],pos),Modes[selected]);
        stamp.Text="图格 "+(actor.Cel+1).ToString("00")+" / 12    ·    "+pos.ToString("0.00")+" s";
    }
}
}
