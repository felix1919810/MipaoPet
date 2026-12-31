using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mipao {
class Animate {
    // Reuse the desktop renderer. Encode one WIC frame at a time to bound memory usage.
    const int W=612,H=430,Count=60;
    static void Frame(BinaryWriter output,BitmapSource bitmap){
        var pal=new BitmapPalette(bitmap,256);
        var indexed=new FormatConvertedBitmap(bitmap,PixelFormats.Indexed8,pal,0);
        var enc=new GifBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(indexed));
        using(var stream=new MemoryStream()){
            enc.Save(stream);byte[] data=stream.ToArray();
            int pos=13;
            int table=pos,size=data[10]&7;
            if((data[10]&128)!=0)pos+=3*(2<<size);else table=-1;
            while(data[pos]==0x21){
                pos+=2;
                while(data[pos]!=0)pos+=1+data[pos];
                pos++;
            }
            if(data[pos]!=0x2C)throw new InvalidDataException("Missing image descriptor");
            int desc=pos;pos+=10;
            byte flags=data[desc+9];
            if((flags&128)!=0){table=pos;size=flags&7;pos+=3*(2<<size);}
            if(table<0)throw new InvalidDataException("No palette");
            output.Write(new byte[]{0x21,0xF9,4,4,5,0,0,0});
            output.Write(data,desc,9);
            output.Write((byte)(128|(flags&64)|size));
            output.Write(data,table,3*(2<<size));
            int start=pos++;
            while(data[pos]!=0)pos+=1+data[pos];
            output.Write(data,start,pos+1-start);
        }
    }
    static void CloseUps(){
        var tests=new Canvas{Width=1120,Height=840,Background=Brushes.AliceBlue};
        for(int i=0;i<12;i++){
            int j=i%4;
            var pose=new[]{Pose.Float,Pose.Hide,Pose.Lunch}[i/4];
            var part=new Whale{Width=278,Height=278,Mode=pose,Time=new[]{.05,.8,1.36,1.97}[j]};
            if(pose!=Pose.Lunch)part.Look(j==0?-1.6:j==3?1.6:0,j==0?-.8:.3,.2);
            Canvas.SetLeft(part,j*280);Canvas.SetTop(part,i/4*280);tests.Children.Add(part);
        }
        tests.Measure(new Size(1120,840));tests.Arrange(new Rect(0,0,1120,840));tests.UpdateLayout();
        var bmp=new RenderTargetBitmap(1120,840,96,96,PixelFormats.Pbgra32);bmp.Render(tests);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create("build/motion-check.png"))enc.Save(f);
    }
    static void Duo(){
        const int side=320,frames=98;
        var canvas=new Canvas{Width=side*2,Height=side,Background=new SolidColorBrush(Color.FromRgb(231,239,255))};
        var girl=new Whale{Mode=Pose.Float,Width=side,Height=side};
        var meal=new Whale{Mode=Pose.Lunch,Width=side,Height=side};
        Canvas.SetLeft(meal,side);
        canvas.Children.Add(girl);canvas.Children.Add(meal);
        canvas.Measure(new Size(2*side,side));canvas.Arrange(new Rect(0,0,2*side,side));
        using(var b=new BinaryWriter(File.Create("release/Mipao-Motion-v1.2.gif"))){
            b.Write(Encoding.ASCII.GetBytes("GIF89a"));b.Write((ushort)(side*2));b.Write((ushort)side);
            b.Write(new byte[]{112,0,0,33,255,11});b.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            b.Write(new byte[]{3,1,0,0,0});
            for(int i=0;i<frames;i++){
                girl.Time=meal.Time=i*.05;
                girl.Look(1.9*Math.Sin(2*i*Math.PI/frames),-.9*Math.Sin(4*i*Math.PI/frames),.05);
                girl.InvalidateVisual();meal.InvalidateVisual();canvas.UpdateLayout();
                var bmp=new RenderTargetBitmap(side*2,side,96,96,PixelFormats.Pbgra32);
                bmp.Render(canvas);Frame(b,bmp);
            }
            b.Write((byte)59);
        }
    }
    static void ReelsPreview(){
        const int width=720,height=378,frames=100;
        string dir="build/preview-bubbles";
        Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,"Mipao-Motion.gif");
        var scene=new Canvas{Width=width,Height=height,ClipToBounds=true,
            Background=new LinearGradientBrush(Color.FromRgb(223,240,255),Color.FromRgb(249,234,250),35)};
        var actors=new Whale[3];
        var speech=new SpeechCard[3];
        var words=new[]{"吃白饭","抱抱  ·  比心","贴边探头"};
        for(int j=0;j<3;j++){
            double left=10+234*j;
            var panel=new Border{Width=226,Height=352,CornerRadius=new CornerRadius(21),
                Background=new SolidColorBrush(Color.FromArgb(170,255,255,255))};
            Canvas.SetLeft(panel,left);Canvas.SetTop(panel,13);scene.Children.Add(panel);
            var stage=new Canvas{Width=226,Height=223,ClipToBounds=true};
            Canvas.SetLeft(stage,left);Canvas.SetTop(stage,98);scene.Children.Add(stage);
            var card=speech[j]=new SpeechCard{Width=216,Height=82};
            card.Aim(true,j==2?.68:.5);
            Canvas.SetLeft(card,left+5);Canvas.SetTop(card,16);scene.Children.Add(card);
            var a=actors[j]=new Whale{Width=222,Height=222};
            Canvas.SetLeft(a,j==2?a.Dock(1,222,new Rect(0,0,226,223),0):2);
            if(j==2)a.PeekTap(2.1);
            stage.Children.Add(a);
            var caption=new TextBlock{Width=226,Text=words[j],TextAlignment=TextAlignment.Center,FontSize=16,
                FontWeight=FontWeights.SemiBold,FontFamily=new FontFamily("Microsoft YaHei UI"),
                Foreground=new SolidColorBrush(Color.FromRgb(46,70,123))};
            Canvas.SetLeft(caption,left);Canvas.SetTop(caption,323);scene.Children.Add(caption);
        }
        scene.Measure(new Size(width,height));scene.Arrange(new Rect(0,0,width,height));
        using(var b=new BinaryWriter(File.Create(path))){
            b.Write(Encoding.ASCII.GetBytes("GIF89a"));b.Write((ushort)width);b.Write((ushort)height);
            b.Write(new byte[]{112,0,0,33,255,11});b.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            b.Write(new byte[]{3,1,0,0,0});
            for(int i=0;i<frames;i++){
                double t=i*.05,part=t%2.5;
                actors[0].Play(Pose.Lunch,t,t,5-t);
                actors[1].Play(t<2.5?Pose.Hug:Pose.Love,t,part,2.5-part);
                actors[2].Play(Pose.Hide,t,t,5-t);
                for(int j=0;j<3;j++){
                    var mode=actors[j].Mode;
                    speech[j].Set("米泡",SpeechCard.Cue(mode,j==1?part:t),mode);
                }
                scene.UpdateLayout();
                var pic=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                pic.Render(scene);Frame(b,pic);
                if(i==14){
                    var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(pic));
                    using(var f=File.Create(Path.Combine(dir,"motion.png")))enc.Save(f);
                }
            }
            b.Write((byte)59);
        }
        using(var stream=File.OpenRead(path)){
            var movie=new GifBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            if(movie.Frames.Count!=frames)throw new InvalidDataException("Motion frame count");
            var first=new byte[width*height*4];var z=new byte[first.Length];
            new FormatConvertedBitmap(movie.Frames[0],PixelFormats.Bgra32,null,0).CopyPixels(first,width*4,0);
            new FormatConvertedBitmap(movie.Frames[24],PixelFormats.Bgra32,null,0).CopyPixels(z,width*4,0);
            for(int slot=0;slot<3;slot++){
                int hits=0;
                for(int y=40;y<220;y++)for(int x=20+234*slot;x<230+234*slot;x++){
                    int pos=(y*width+x)*4;
                    if(Math.Abs(first[pos+2]-z[pos+2])>40)hits++;
                }
                if(hits<500)throw new InvalidDataException("Frozen clip "+slot);
                Console.WriteLine("Motion {0}: {1} changed pixels",slot,hits);
            }
        }
    }
    [STAThread]static int Main(string[] args){
        if(args.Length==1&&args[0]=="--reels"){ReelsPreview();return 0;}
        Duo();
        CloseUps();
        var canvas=new Canvas{Width=W,Height=H,Background=new SolidColorBrush(Color.FromRgb(231,239,255))};
        var girls=new Whale[6];
        for(int i=0;i<6;i++){
            var sprite=girls[i]=new Whale{Width=180,Height=180,Mode=(Pose)i};
            Canvas.SetLeft(sprite,12+204*(i%3));Canvas.SetTop(sprite,6+213*(i/3));
            canvas.Children.Add(sprite);
            var label=new TextBlock{Text=new[]{"陪伴","贴贴","探头","午睡","吃白饭","思考"}[i],FontSize=15,FontFamily=new FontFamily("Microsoft YaHei UI"),Foreground=new SolidColorBrush(Color.FromRgb(41,63,113)),Width=204,TextAlignment=TextAlignment.Center};
            Canvas.SetLeft(label,204*(i%3));Canvas.SetTop(label,185+213*(i/3));canvas.Children.Add(label);
        }
        canvas.Measure(new Size(W,H));canvas.Arrange(new Rect(0,0,W,H));
        using(var b=new BinaryWriter(File.Create("release/鲸鱼娘动画.gif"))){
            b.Write(Encoding.ASCII.GetBytes("GIF89a"));b.Write((ushort)W);b.Write((ushort)H);
            b.Write(new byte[]{112,0,0,33,255,11});b.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0"));
            b.Write(new byte[]{3,1,0,0,0});
            for(int i=0;i<Count;i++){
                foreach(var sprite in girls){
                    sprite.Time=i/20.0;
                    if(sprite.Mode==Pose.Float||sprite.Mode==Pose.Think||sprite.Mode==Pose.Hide)
                        sprite.Look(1.8*Math.Sin(i*Math.PI/30),-.75*Math.Sin(i*Math.PI/15),.05);
                    sprite.InvalidateVisual();
                }
                canvas.UpdateLayout();
                var bmp=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);bmp.Render(canvas);
                Frame(b,bmp);
            }
            b.Write((byte)59);
        }
        var gif=new GifBitmapDecoder(new Uri(Path.GetFullPath("release/鲸鱼娘动画.gif")),BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
        if(gif.Frames.Count!=Count)throw new InvalidDataException("count");
        byte[] a=new byte[W*H*4],z=new byte[a.Length];
        new FormatConvertedBitmap(gif.Frames[0],PixelFormats.Bgra32,null,0).CopyPixels(a,W*4,0);
        new FormatConvertedBitmap(gif.Frames[5],PixelFormats.Bgra32,null,0).CopyPixels(z,W*4,0);
        for(int j=0;j<6;j++){
            int changed=0;
            for(int y=j/3*213+6;y<j/3*213+180;y++)for(int x=j%3*204+12;x<j%3*204+192;x++){
                int p=(y*W+x)*4;
                if(Math.Abs(a[p+2]-z[p+2])>35)changed++;
            }
            if(changed<30)throw new InvalidDataException("No movement: "+j);
            Console.WriteLine("Pose {0}: {1} changed pixels",j,changed);
        }
        return 0;
    }
}
}


