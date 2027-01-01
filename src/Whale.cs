using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Reflection;
using System.Globalization;

namespace Mipao {
public enum Pose { Float, Love, Hide, Sleep, Lunch, Think, Lift, Shy, Hug, Spin, SpinLeft, SpinBack, SpinRight, Cheer }

public sealed class Whale : FrameworkElement {
    public Pose Mode;
    // Atlas grip is on the right. Mirror only on the left wall.
    // The 357px grip in the 512px cell maps to x=176 in the 256px viewport.
    const double VisiblePart=176.0/256;
    int wall;
    bool Flip {get{return Mode==Pose.Hide ? wall<0 : wall>0;}}
    internal double Dock(int side,double size,Rect work,double freeX){
        wall=side;
        double shown=VisiblePart*size,hidden=size-shown;
        Clip=side==0?null:new RectangleGeometry(new Rect(side<0?hidden:0,0,shown,size));
        InvalidateVisual();
        if(side<0)return work.Left-hidden;
        if(side>0)return work.Right-shown;
        return Math.Max(work.Left,Math.Min(work.Right-size,freeX));
    }
    internal void Undock(){wall=0;Clip=null;InvalidateVisual();}
    public double Time;
    static readonly BitmapSource[] poses = Load("poses.png"),extra=Load("feelings.png");
    internal double Tail=1,Mouth=-1;
    internal string Expression="normal";
    static BitmapSource[] Load(string file){
        var all=new BitmapSource[6];
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(file)){
            var sheet=BitmapFrame.Create(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            int n=sheet.PixelWidth/3;
            if(n*2!=sheet.PixelHeight)throw new InvalidOperationException("动作图尺寸不符");
            for(int i=0;i<6;i++){
                var frame=new CroppedBitmap(sheet,new Int32Rect(i%3*n,i/3*n,n,n));
                frame.Freeze();all[i]=frame;
            }
        }
        return all;
    }
    public static BitmapSource Frame(Pose mode){return mode==Pose.Cheer?extra[1]:(int)mode>=7?extra[(int)mode-7]:poses[mode==Pose.Lift?0:(int)mode];}
    internal void Express(string face,double now){Expression=face;body.ExpressionAt=now;frame=null;}
    public Whale(){ RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality); }
    readonly Rig body=new Rig();
    internal bool Still {get{return body.Still;}set{body.Still=value;}}
    readonly Reels.Player player=new Reels.Player();
    double age=Double.NaN,remaining=Double.PositiveInfinity,tap=-20;
    double lastX,lastStep=-10,entered;
    Pose prior;
    internal void PeekTap(double now){tap=now;frame=null;}
    internal void Advance(Pose next,double now,double start,double end,double x){
        if(prior!=next||now<lastStep){
            if(prior==Pose.Lift&&next==Pose.Float)body.LandAt=now;
            if(next!=Pose.Hide)tap=-20;
            entered=now;prior=next;
        }
        double dt=now-lastStep;
        double speed=next==Pose.Lift&&dt>0&&dt<.25?(x-lastX)/dt:0;
        body.Pull+=(Math.Tanh(speed/950)-body.Pull)*(1-Math.Exp(-Math.Max(0,dt)*14));
        lastStep=now;lastX=x;
        Play(next,now,next==Pose.Hide?now-entered:now-start,next==Pose.Hide?Double.PositiveInfinity:end-now);
    }
    internal void Play(Pose next,double now,double elapsed,double left){
        Time=now;Mode=next;age=Math.Max(0,elapsed);remaining=Math.Max(0,left);
        renderedTime=Double.NaN;InvalidateVisual();
    }
    internal int Cel {get{return Reels.Index(Mode,Double.IsNaN(age)?Time:age,remaining,Time-tap);}}
    internal void Touch(int zone,double now){body.TouchZone=zone;body.TouchAt=now;frame=null;}
    double gazeX,gazeY;
    public void Look(double x,double y,double dt){
        double strength=1-Math.Exp(-Math.Min(.2,Math.Max(0,dt))*6);
        double ax=Math.Tanh(x)-gazeX,ay=Math.Tanh(y)-gazeY;
        if(Math.Abs(ax)>.018)gazeX+=ax*strength;
        if(Math.Abs(ay)>.018)gazeY+=ay*strength;
    }
    double renderedTime=double.NaN;
    Pose renderedMode;
    bool renderedFlip;
    bool resting;
    double restX,restY;
    BitmapSource frame;
    bool drawn;
    protected override void OnRender(DrawingContext c) {
        double n=ActualWidth,t=Time;
        bool sleep=Mode==Pose.Sleep,peek=Mode==Pose.Hide,eat=Mode==Pose.Lunch;
        // Reuse the last neutral frame until a blink, glance or action begins.
        bool quiet=Still&&Mode==Pose.Float&&Expression=="normal"&&Mouth<=0&&
            t-body.TouchAt>1&&t-body.LandAt>1&&Rig.Blink(t)==0;
        bool reuse=resting&&quiet&&restX==gazeX&&restY==gazeY;
        if(frame==null||(!reuse&&renderedTime!=t)||renderedMode!=Mode||renderedFlip!=Flip){
            resting=quiet;restX=gazeX;restY=gazeY;
            var pixels=player.Get(Mode,Cel);
            drawn=pixels!=null;
            double elapsed=Double.IsNaN(age)?t:age;
            double lean=peek?Reels.PeekShift(elapsed,t-tap):0;
            frame=drawn?body.RenderCel(pixels,Mode,t,Tail,Flip?-gazeX:gazeX,elapsed,remaining,Mouth,lean):
                body.Render(Mode==Pose.Cheer?Pose.Hug:Mode,t,Flip?-gazeX:gazeX,gazeY,Tail,Mouth,Expression);
            renderedTime=t;renderedMode=Mode;renderedFlip=Flip;
        }
        c.PushTransform(new ScaleTransform(n/256,n/256));
        if(!peek)c.DrawEllipse(new SolidColorBrush(Color.FromArgb(38,22,39,89)),null,new Point(128,236),sleep?98:63,5.5);
        if(Flip)c.PushTransform(new ScaleTransform(-1,1,128,128));
        // Fixed sprite placement. Only the rig deforms the artwork.
        if(drawn&&peek)c.PushClip(new RectangleGeometry(new Rect(0,0,176,256)));
        c.DrawImage(frame,drawn?Reels.Placement(Mode,Cel):(int)Mode>=7 ? new Rect(11,7,235,235):new Rect(Mode==Pose.Float||Mode==Pose.Lift?-7:3,10,248,248));
        if(drawn&&peek)c.Pop();
        if(drawn&&Mode==Pose.Love&&Cel>=8&&Cel<=10){
            for(int i=0;i<2;i++){
                double u=(t*1.2+i*.47)%1;
                c.PushOpacity(.93*Math.Sin(Math.PI*u));
                c.PushTransform(new TranslateTransform(205+i*14,88-42*u+i*14));
                c.PushTransform(new ScaleTransform(.75+u*.45,.75+u*.45));
                c.DrawGeometry(Brushes.HotPink,new Pen(Brushes.White,1.2),Heart);
                c.Pop();c.Pop();c.Pop();
            }
        }
        if(drawn&&Mode==Pose.Cheer&&Cel==6){
            for(int j=0;j<2;j++){
                double u=((Double.IsNaN(age)?t:age)-.36-Rig.CheerPeriod*.5*j)/Rig.CheerPeriod;
                if(u<0)continue;
                u-=Math.Floor(u);
                double k=Math.Sin(Math.PI*u)*Math.Min(1,remaining*2);
                c.PushOpacity(k);
                c.PushTransform(new TranslateTransform(j==0?55-15*u:202+15*u,126-56*u));
                c.PushTransform(new ScaleTransform(1.38*k,1.38*k));
                c.DrawGeometry(j==0?Brushes.Gold:Brushes.DeepSkyBlue,new Pen(Brushes.White,1.5),Glint);
                c.Pop();c.Pop();c.Pop();
            }
        }
        if(drawn&&eat){
            for(int i=0;i<2;i++){
                double u=(t*.91+i*.5)%1;
                c.PushOpacity(.82*Math.Sin(Math.PI*u));
                c.PushTransform(new TranslateTransform(150+i*9+3*Math.Sin(7*u),162-26*u));
                c.DrawGeometry(null,new Pen(Brushes.White,2.5),Steam);
                c.Pop();c.Pop();
            }
        }
        double since=t-body.TouchAt;
        bool tapped=since>=0&&since<.85;
        if(tapped||(peek&&t>=tap&&t-tap<.85)){
            double u=(tapped?since:t-tap)/.85;
            double x=peek?46:body.TouchZone==2?221:body.TouchZone==0?75:54;
            double y=peek?100:body.TouchZone==2?167:body.TouchZone==0?54:122;
            for(int i=0;i<3;i++){
                double v=Math.Max(0,Math.Min(1,u*1.4-i*.19));
                if(v<=0||v>=1)continue;
                double k=Math.Sin(v*Math.PI);
                c.PushTransform(new TranslateTransform(x+(i-1)*(10+v*17),y-v*(30+12*(i%2))));
                c.PushTransform(new ScaleTransform(k,k));
                c.DrawGeometry(i==1?Brushes.Gold:Brushes.LightSkyBlue,new Pen(Brushes.White,1.5),Glint);
                c.Pop();c.Pop();
            }
        }
        if(Flip)c.Pop();
        if(sleep)for(int j=0;j<3;j++){
            double u=(t*.43+j/3.0)%1;
            c.PushOpacity(Math.Sin(Math.PI*u));
            var z=new FormattedText("z",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Arial Black"),15+u*14,Brushes.CornflowerBlue,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            c.DrawText(z,new Point(150+u*48,75-u*66));c.Pop();
        }
        if(Mode==Pose.Think)for(int j=0;j<3;j++){
            double u=(t*.9+j/3.0)%1;
            c.PushOpacity(Math.Sin(Math.PI*u));
            c.DrawEllipse(Brushes.AliceBlue,new Pen(Brushes.LightSkyBlue,1.3),new Point(42+8*Math.Sin(6*u),104-u*66),3+u*4,3+u*4);
            c.Pop();
        }
        c.Pop();
    }
    static readonly Geometry Steam=Geometry.Parse("M 0 0 C 7 -6 -6 -9 0 -16");
    static readonly Geometry Glint=Geometry.Parse("M 0,-9 Q 1,-1 7,0 Q 1,1 0,9 Q -1,1 -7,0 Q -1,-1 0,-9 Z");
    static readonly Geometry Heart=Geometry.Parse("M 0,8 C -17,-2 -6,-12 0,-5 C 6,-12 17,-2 0,8 Z");
}
}



