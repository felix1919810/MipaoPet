using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mipao {
// Times are absolute milliseconds on the action clock, never counts of UI ticks.
internal static class Reels {
    internal sealed class Track {
        readonly int[] cells,ends;
        internal readonly int Length;
        internal Track(params int[] pairs){
            if(pairs.Length==0||pairs.Length%2!=0)throw new InvalidDataException();
            cells=new int[pairs.Length/2];ends=new int[cells.Length];
            for(int j=0;j<cells.Length;j++){
                cells[j]=pairs[2*j];int ms=pairs[2*j+1];
                if(cells[j]<0||cells[j]>=12||ms<1)throw new InvalidDataException();
                Length=checked(Length+ms);
                ends[j]=Length;
            }
        }
        internal int At(long ms){
            if(ms<=0)return cells[0];
            for(int j=0;j<ends.Length;j++)if(ms<ends[j])return cells[j];
            return cells[cells.Length-1];
        }
    }
    // Raised arms, open palms and the clasp are separate drawings, not a dissolve.
    static readonly Track Embrace=new Track(0,100,1,130,2,100,3,105,4,160,5,420,4,125,5,320,4,150);
    static readonly Track Heart=new Track(0,90,1,140,2,120,6,120,7,115,8,180,9,420,10,195,9,220,8,160);
    static readonly Track ArmsDown=new Track(4,75,3,85,2,95,1,105,0,100);
    static readonly Track HeartDown=new Track(8,90,7,85,6,95,11,145,0,95);
    static readonly Track CheerUp=new Track(0,135,1,145,6,120);
    static readonly Track CheerDown=new Track(6,95,1,125,11,105,0,130);
    static readonly Track Bite=new Track(0,190,1,165,2,250,3,135,4,125,5,120,6,155,7,140,8,175,7,105,8,165,9,200,10,270,11,225);
    static readonly Track Arrive=new Track(0,115,1,110,2,120,3,145,4,210,5,180,6,350);
    static readonly Track Watch=new Track(6,1300,7,145,6,640,4,370,3,520,4,310,6,1250,9,420,6,650);
    static readonly Track Duck=new Track(7,130,8,210,9,130,10,105,11,355,1,105,2,110,3,130,4,110,6,200);
    // Relative forehead registration in the 512px peek cells. Anticipate the
    // next drawing by 48ms and finish the motion after its cut, without fading.
    static readonly int[] Forehead={414,376,338,306,304,301,301,301,301,311,356,412};
    internal static double PeekShift(double seconds,double sinceTap){
        int current=Index(Pose.Hide,seconds,0,sinceTap);
        double center=0;
        for(int j=-4;j<=4;j++){
            double offset=.012*j;
            int cel=Index(Pose.Hide,Math.Max(0,seconds+offset),0,sinceTap<0?-1:sinceTap+offset);
            center+=Forehead[cel]*(5-Math.Abs(j));
        }
        return center/25-Forehead[current];
    }
    static long MealTime(double seconds,double remaining){
        if(Double.IsInfinity(remaining))return (long)(Math.Max(0,seconds)*1000)%Bite.Length;
        if(remaining<=.001)return Bite.Length-1;
        double total=Math.Max(.01,seconds+remaining);
        int bites=Math.Max(1,(int)Math.Round(total*1000/Bite.Length));
        return (long)(seconds/total*bites*Bite.Length)%Bite.Length;
    }
    internal static double Chew(double seconds,double remaining){
        double u=(MealTime(seconds,remaining)-1080)/800.0;
        if(u<=0||u>=1)return 0;
        return Math.Sin(Math.PI*u)*Math.Sin(Math.PI*4*u);
    }
    internal static int Index(Pose pose,double seconds,double remaining,double sinceTap){
        long t=(long)(Math.Max(0,seconds)*1000+.001);
        if(pose==Pose.Hide){
            if(sinceTap>=0&&sinceTap*1000<Duck.Length)return Duck.At((long)(sinceTap*1000));
            return t<Arrive.Length?Arrive.At(t):Watch.At((t-Arrive.Length)%Watch.Length);
        }
        if(pose==Pose.Lunch)return Bite.At(MealTime(seconds,remaining));
        if(pose==Pose.Cheer)return remaining*1000<=CheerDown.Length?
            CheerDown.At(CheerDown.Length-(long)(Math.Max(0,remaining)*1000)):CheerUp.At(t);
        if(pose!=Pose.Love&&pose!=Pose.Hug)return -1;
        Track start=pose==Pose.Hug?Embrace:Heart,exit=pose==Pose.Hug?ArmsDown:HeartDown;
        if(remaining*1000<=exit.Length)return exit.At(exit.Length-(long)(Math.Max(0,remaining)*1000));
        if(t<start.Length)return start.At(t);
        long hold=(t-start.Length)%1720;
        return pose==Pose.Hug?(hold<420?4:5):(hold<220?8:hold<1260?9:10);
    }
    sealed class Sheet {
        readonly string name;
        BitmapSource sheet;
        bool broken;
        internal Sheet(string file){name=file;}
        // Each instance retains only its current cell. The source pages are shared.
        internal uint[] Decode(int index,uint[] data){
            if(broken)return null;
            try{
                if(sheet==null){
                    using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
                        if(input==null)throw new InvalidDataException(name);
                        var page=BitmapFrame.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                        if(page.PixelWidth!=1448||page.PixelHeight!=1086)throw new InvalidDataException(name);
                        sheet=page;sheet.Freeze();
                    }
                }
                var cell=new CroppedBitmap(sheet,new Int32Rect(index%4*362,index/4*362,362,362));
                var scaled=new TransformedBitmap(cell,new ScaleTransform(512.0/362,512.0/362));
                var bitmap=new FormatConvertedBitmap(scaled,PixelFormats.Pbgra32,null,0);
                if(data==null)data=new uint[512*512];
                bitmap.CopyPixels(new Int32Rect(0,0,512,512),data,2048,0);
                for(int k=0;k<data.Length;k++)if((data[k]>>24)<38)data[k]=0;
                return data;
            }catch(Exception e){
                if(!(e is IOException||e is InvalidDataException||e is FormatException||e is ArgumentException||e is NotSupportedException))throw;
                broken=true;sheet=null;return null;
            }
        }
    }
    static readonly Sheet Affection=new Sheet("affection.png"),Meal=new Sheet("meal.png"),Peek=new Sheet("peek.png");
    internal sealed class Player {
        Sheet prior;int cell=-1;
        uint[] texels;
        internal uint[] Get(Pose pose,int index){
            if((uint)index>=12)return null;
            var page=pose==Pose.Lunch?Meal:pose==Pose.Hide?Peek:Affection;
            if(prior!=page||cell!=index){
                texels=page.Decode(index,texels);prior=page;cell=index;
            }
            return texels;
        }
    }
    internal static Rect Placement(Pose p,int i){
        // Align shoes to y=229, and the inner finger line to x=176 before mirroring.
        double x=p==Pose.Hide?299:p==Pose.Lunch?181:180;
        double y=p==Pose.Hide?(i>=4&&i<=9?350:349):p==Pose.Lunch?(i<4?342:343):345;
        const double scale=.632;
        return new Rect((p==Pose.Hide?176:128)-x*scale,229-y*scale,362*scale,362*scale);
    }
}
}
