using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Reflection;
using System.Globalization;

namespace Mipao {
public enum Pose { Float, Love, Hide, Sleep, Lunch, Think, Lift, Shy, Hug, Spin, SpinLeft, SpinBack, SpinRight }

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
    public static BitmapSource Frame(Pose mode){return (int)mode>=7?extra[(int)mode-7]:poses[mode==Pose.Lift?0:(int)mode];}
    public Whale(){ RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality); }
    readonly Rig body=new Rig();
    internal void Touch(int zone,double now){body.TouchZone=zone;body.TouchAt=now;frame=null;}
    double gazeX,gazeY;
    public void Look(double x,double y,double dt){
        double strength=1-Math.Exp(-Math.Min(.2,Math.Max(0,dt))*10);
        gazeX+=(Math.Tanh(x)-gazeX)*strength;
        gazeY+=(Math.Tanh(y)-gazeY)*strength;
    }
    double renderedTime=double.NaN;
    Pose renderedMode;
    bool renderedFlip;
    BitmapSource frame;
    protected override void OnRender(DrawingContext c) {
        double n=ActualWidth,t=Time;
        bool sleep=Mode==Pose.Sleep,peek=Mode==Pose.Hide,eat=Mode==Pose.Lunch;
        if(frame==null||renderedTime!=t||renderedMode!=Mode||renderedFlip!=Flip){
            frame=body.Render(Mode,t,Flip?-gazeX:gazeX,gazeY,Tail,Mouth,Expression);
            renderedTime=t;renderedMode=Mode;renderedFlip=Flip;
        }
        c.PushTransform(new ScaleTransform(n/256,n/256));
        if(!peek)c.DrawEllipse(new SolidColorBrush(Color.FromArgb(38,22,39,89)),null,new Point(128,236),sleep?98:63,5.5);
        if(Flip)c.PushTransform(new ScaleTransform(-1,1,128,128));
        // Fixed sprite placement. Only the rig deforms the artwork.
        c.DrawImage(frame,(int)Mode>=7 ? new Rect(11,7,235,235):new Rect(Mode==Pose.Float||Mode==Pose.Lift?-7:3,10,248,248));
        if(Flip)c.Pop();
        if(sleep)for(int j=0;j<3;j++){
            double u=(t*.43+j/3.0)%1;
            c.PushOpacity(Math.Sin(Math.PI*u));
            var z=new FormattedText("z",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Arial Black"),15+u*14,Brushes.CornflowerBlue,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            c.DrawText(z,new Point(150+u*48,75-u*66));c.Pop();
        }
        if(Mode==Pose.Think||eat)for(int j=0;j<3;j++){
            double u=(t*(eat?.65:.9)+j/3.0)%1;
            c.PushOpacity(Math.Sin(Math.PI*u));
            c.DrawEllipse(Brushes.AliceBlue,new Pen(Brushes.LightSkyBlue,1.3),new Point(42+8*Math.Sin(6*u),104-u*66),3+u*4,3+u*4);
            c.Pop();
        }
        c.Pop();
    }
}
}



