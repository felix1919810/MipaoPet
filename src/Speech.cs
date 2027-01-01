using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mipao {
// One renderer for the floating window, studio and exported animation.
internal sealed class SpeechCard : Decorator {
    readonly TextBlock who=new TextBlock{FontSize=11,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis};
    readonly TextBlock line=new TextBlock{FontSize=14,LineHeight=21,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
        MaxHeight=63,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis};
    bool above=true;
    double anchor=.5;
    static SolidColorBrush Ink(byte r,byte g,byte b){
        var brush=new SolidColorBrush(Color.FromRgb(r,g,b));brush.Freeze();return brush;
    }
    static readonly Brush Rim=Ink(181,206,248),Blue=Ink(64,100,183),Rose=Ink(178,64,110),Mint=Ink(26,125,124);
    internal SpeechCard(){
        var stack=new StackPanel{Margin=new Thickness(22,18,22,18),VerticalAlignment=VerticalAlignment.Center};
        who.FontFamily=line.FontFamily=new FontFamily("Microsoft YaHei UI");
        who.Margin=new Thickness(0,0,22,0);
        line.Foreground=Ink(31,53,91);line.Margin=new Thickness(0,3,0,0);
        stack.Children.Add(who);stack.Children.Add(line);Child=stack;
        MinWidth=144;
    }
    internal static string Shorten(string text){
        var s=(text??"").Replace('\n',' ').Replace('\r',' ').Trim();
        if(s.Length<=48)return s;
        var indices=StringInfo.ParseCombiningCharacters(s);
        return indices.Length<=48?s:s.Substring(0,indices[47])+"…";
    }
    internal static double Beat(Pose p){return p==Pose.Lunch?1.9:p==Pose.Hug?1.4:p==Pose.Love?1.3:1.85;}
    internal static string Cue(Pose p,double t){
        bool first=t<Beat(p);
        switch(p){
            case Pose.Lunch:return first?"啊呜，给你留一口！":"唔，米饭甜甜的～";
            case Pose.Hug:return first?"手张好啦，快来！":"接住你啦。";
            case Pose.Cheer:return first?"一、二，给你打气！":"慢慢来，我陪着你。";
            case Pose.Love:return first?"猜猜我藏了什么？":"一颗心，送给你！";
            default:return first?"嘘，我藏好啦。":"呀，被你发现啦！";
        }
    }
    internal void Set(string name,string words,Pose pose){
        who.Text="●  "+name;
        who.Foreground=pose==Pose.Hug||pose==Pose.Love||pose==Pose.Shy?Rose:pose==Pose.Lunch?Mint:Blue;
        line.Text=Shorten(words);
    }
    internal void Aim(bool onTop,double fraction){
        above=onTop;anchor=fraction;InvalidateVisual();
    }
    internal static Rect Locate(Rect screen,Rect pet,Rect chat,Size size){
        double w=size.Width,h=size.Height,cx=pet.Left+pet.Width/2;
        if(w>screen.Width||h>screen.Height)return Rect.Empty;
        double x=Math.Max(screen.Left,Math.Min(screen.Right-w,cx-w/2));
        foreach(double y in new[]{pet.Top-h,pet.Bottom}){
            var box=new Rect(x,y,w,h);
            if(!screen.Contains(box))continue;
            if(chat.IsEmpty||!box.IntersectsWith(chat))return box;
            foreach(double shift in new[]{chat.Right+1,chat.Left-w-1}){
                box.X=shift;
                if(screen.Contains(box)&&cx>=box.Left&&cx<=box.Right)return box;
            }
        }
        return Rect.Empty;
    }
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;
        if(w<64||h<42)return;
        var r=new Rect(6,11,w-12,h-22);
        var pen=new Pen(Rim,1.2);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(23,51,91,160)),null,new Rect(5,14,w-10,h-21),18,18);
        dc.DrawRoundedRectangle(Brushes.White,pen,r,17,17);
        double x=Math.Max(33,Math.Min(w-33,anchor*w)),y=above?r.Bottom:r.Top,d=above?1:-1;
        var tail=new StreamGeometry();
        using(var g=tail.Open()){
            g.BeginFigure(new Point(x-10,y-d*.4),true,false);
            g.QuadraticBezierTo(new Point(x-4,y+d*9),new Point(x+3,y+d*9),true,true);
            g.LineTo(new Point(x+9,y-d*.4),true,true);
        }
        dc.DrawGeometry(Brushes.White,pen,tail);
        dc.DrawEllipse(Ink(211,235,255),null,new Point(w-25,28),4,4);
        dc.DrawEllipse(Ink(198,243,235),null,new Point(w-36,25),2.5,2.5);
    }
}
}
