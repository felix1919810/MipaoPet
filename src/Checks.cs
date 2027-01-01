using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Mipao {
internal static class Checks {
    static void Expect(bool ok,string check){if(!ok)throw new InvalidOperationException(check);}
    static void Png(Visual visual,string path,int w,int h){
        var bm=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bm.Render(visual);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bm));
        using(var f=File.Create(path))enc.Save(f);
    }
    static byte[] Pixels(BitmapSource frame){
        var data=new byte[512*512*4];frame.CopyPixels(data,512*4,0);return data;
    }
    static int Delta(byte[] a,byte[] b,int x0,int y0,int w,int h,int threshold){
        int hits=0;
        for(int y=y0;y<y0+h;y++)for(int x=x0;x<x0+w;x++){
            int k=(y*512+x)*4;
            if(Math.Abs(a[k]-b[k])>threshold||Math.Abs(a[k+1]-b[k+1])>threshold||
                Math.Abs(a[k+2]-b[k+2])>threshold||Math.Abs(a[k+3]-b[k+3])>threshold)hits++;
        }
        return hits;
    }
    static void Motion(){
        var rig=new Rig();
        Expect(Rig.Blink(1.36)==1&&Rig.Blink(1.58)==0&&Rig.Blink(4.25)==0&&Rig.Blink(5.72)==1,"single blinks");
        var quiet=new Rig{Still=true};
        byte[] resting=Pixels(quiet.Render(Pose.Float,.01,0,0));
        foreach(double t in new[]{.32,.98,2.73,4.2,7.35,10.1,13.4}){
            Expect(Delta(resting,Pixels(quiet.Render(Pose.Float,t,0,0)),0,0,512,512,0)==0,"quiet frame "+t);
            Expect(Delta(resting,Pixels(quiet.Render(Pose.Float,t,1,1)),0,249,512,263,0)==0,"no body tracking");
        }
        Expect(Delta(resting,Pixels(quiet.Render(Pose.Float,.3,0,0,1,0)),0,0,512,512,0)==0,"no snap when speech ends");
        byte[] a=Pixels(rig.Render(Pose.Float,.05,0,0)), b=Pixels(rig.Render(Pose.Float,.8,0,0));
        Expect(Delta(a,b,210,419,94,35,0)==0,"fixed shoes");
        Expect(Delta(a,b,370,275,111,148,24)>120,"tail");
        Expect(Delta(a,b,85,301,88,93,24)>90,"hair");
        byte[] left=Pixels(rig.Render(Pose.Float,.35,-1,0)),right=Pixels(rig.Render(Pose.Float,.35,1,0));
        Expect(Delta(left,right,182,156,140,78,28)>200,"follow eyes");
        Expect(Delta(left,right,370,279,120,145,0)==0,"tail independent from gaze");
        var closed=Pixels(rig.Render(Pose.Float,1.36,0,0));
        Expect(Delta(a,closed,197,187,45,39,65)>90,"eyelid");
        var shut=Pixels(rig.Render(Pose.Float,.4,0,0,1,0));
        var open=Pixels(rig.Render(Pose.Float,.4,0,0,1,1));
        Expect(Delta(shut,open,233,195,60,60,6)>12&&Delta(shut,open,0,270,512,240,0)==0,"speech confined to mouth");
        Expect(Pet.MouthAt("喵，",.19)>.5&&Pet.MouthAt("喵，",.46)==0&&Pet.MouthAt("喵，",1)<0,"syllable and pause");
        double lastOpen=0;
        for(int i=0;i<160;i++){
            double amount=Math.Max(0,Pet.MouthAt("你好，好久不见啦！今天也要好好吃饭，认真休息，明天再一起出发。",i*.033));
            Expect(amount<.74&&Math.Abs(lastOpen-amount)<.16,"smooth lips");lastOpen=amount;
        }
        var neutral=Pixels(rig.Render(Pose.Float,.4,0,0));
        var blush=Pixels(rig.Render(Pose.Float,.4,0,0,1,-1,"blush"));
        var wink=Pixels(rig.Render(Pose.Float,.4,0,0,1,-1,"wink"));
        Expect(Delta(neutral,blush,184,196,150,56,6)>50,"cheeks");
        Expect(Delta(neutral,wink,253,148,82,78,30)>80&&Delta(neutral,wink,177,165,63,73,0)==0,"one eye wink");
        var actions=new[]{Pose.Love,Pose.Lunch,Pose.Hide,Pose.Sleep,Pose.Think};
        var joints=new[]{new Int32Rect(211,253,69,42),new Int32Rect(149,229,95,29),new Int32Rect(91,273,72,105),
                         new Int32Rect(129,165,150,109),new Int32Rect(221,217,40,52)};
        for(int i=0;i<actions.Length;i++){
            a=Pixels(rig.Render(actions[i],.03,0,0));b=Pixels(rig.Render(actions[i],.83,0,0));
            var r=joints[i];
            Expect(Delta(a,b,r.X,r.Y,r.Width,r.Height,20)>60,"local motion "+actions[i]);
            if(actions[i]!=Pose.Sleep)Expect(Delta(a,b,205,420,95,33,0)==0,"foot anchor "+actions[i]);
        }
    }
    static void TimelineTests(){
        var screen=new Rect(-1600,-100,1600,900);
        var actor=new Rect(-150,0,150,218);
        var size=new Size(218,82);
        var right=SpeechCard.Locate(screen,actor,Rect.Empty,size);
        Expect(right.Right==0&&right.Bottom==0&&screen.Contains(right),"bubble right edge");
        actor.X=-1600;actor.Y=-100;
        var below=SpeechCard.Locate(screen,actor,Rect.Empty,size);
        Expect(below.Y==actor.Bottom&&below.Left==screen.Left,"bubble under top-left pet");
        actor.X=-1030;actor.Y=238;
        var panel=new Rect(-1400,0,398,564);
        var shift=SpeechCard.Locate(screen,actor,panel,size);
        Expect(shift.X>panel.Right&&shift.Bottom==actor.Y&&screen.Contains(shift),"avoid chat");
        Expect(SpeechCard.Locate(screen,actor,screen,size).IsEmpty,"suppress obstructed bubble");
        string prefix=new string('鲸',46)+"🐳";
        Expect(SpeechCard.Shorten(prefix+"你好")==prefix+"…"&&SpeechCard.Shorten(" 你好\n呀 ")=="你好 呀","safe bubble ellipsis");
        var defaults=new JavaScriptSerializer().Deserialize<Diary>("{\"Meals\":true}");
        Expect(defaults.Balloons&&!defaults.CloudBubble,"old config keeps online previews private");
        var player=new Reels.Player();
        var seen=new HashSet<string>();
        using(var digest=SHA256.Create()){
            foreach(var mode in new[]{Pose.Lunch,Pose.Hug,Pose.Hide}){
                var buffer=new byte[512*512*4];
                for(int i=0;i<12;i++){
                    var pixels=player.Get(mode,i);
                    Expect(pixels!=null&&pixels.Length==512*512,"decoded cell "+mode+" "+i);
                    Buffer.BlockCopy(pixels,0,buffer,0,buffer.Length);
                    int solid=0;
                    for(int k=0;k<pixels.Length;k++)if(pixels[k]>>24>160)solid++;
                    Expect(solid>17000&&solid<221000,"alpha coverage "+mode+" "+i);
                    Expect(seen.Add(Convert.ToBase64String(digest.ComputeHash(buffer))),"duplicate cell");
                }
            }
        }
        Expect(seen.Count==36&&player.Get(Pose.Float,-1)==null,"all drawings and old rig");
        var wave=new Whale();
        wave.Advance(Pose.Hug,52.11,52,55,0);Expect(wave.Cel==1,"relative launch");
        wave.Advance(Pose.Hug,52.7,52,55,0);Expect(wave.Cel==5,"open arms");
        wave.Advance(Pose.Hug,54.97,52,55,0);Expect(wave.Cel==0,"hands down");
        wave.Advance(Pose.Love,55.9,55,58,0);Expect(wave.Cel==9,"heart");
        wave.Advance(Pose.Lift,55.95,55,58,30);Expect(wave.Cel==-1,"interrupt on drag");
        wave.Advance(Pose.Hide,56,55,58,45);Expect(wave.Cel==0,"dock entry");
        wave.Advance(Pose.Hide,56.8,55,58,45);Expect(wave.Cel==5,"peek");
        wave.PeekTap(57);wave.Advance(Pose.Hide,57.7,57,59,45);Expect(wave.Cel==11,"duck on tap");
        wave.Advance(Pose.Float,58,57,59,45);Expect(wave.Cel==-1,"detach");
        foreach(int length in new[]{2,12,20}){
            int start=Reels.Index(Pose.Lunch,0,length,100);
            int end=Reels.Index(Pose.Lunch,length-.025,.025,100);
            Expect(start==0&&end==11,"complete meal "+length);
        }
        Expect(Reels.Index(Pose.Cheer,0,3.6,100)==0&&Reels.Index(Pose.Cheer,1,2.6,100)==6&&
               Reels.Index(Pose.Cheer,3.55,.05,100)==0,"cheer raise and release");
        var fists=player.Get(Pose.Cheer,6);
        var body=new Rig();
        var leftBeat=Pixels(body.RenderCel(fists,Pose.Cheer,1,1,0,.70,2,-1));
        var rightBeat=Pixels(body.RenderCel(fists,Pose.Cheer,1,1,0,1.38,2,-1));
        var wall=player.Get(Pose.Hide,6);
        var still=new Rig{Still=true};
        var wallA=Pixels(still.RenderCel(wall,Pose.Hide,2,1,1,2,100,0));
        var wallB=Pixels(still.RenderCel(wall,Pose.Hide,8,1,-1,8,100,1));
        Expect(Delta(wallA,wallB,0,0,512,512,0)==0,"docked quiet");
        for(int j=15;j<=100;j++){
            Expect(Reels.Index(Pose.Hide,j*.1,100,100)==6&&Reels.Index(Pose.Hug,j*.1,100,100)==5&&Reels.Index(Pose.Love,j*.1,100,100)==9,"stable holds");
        }
        Expect(Delta(leftBeat,rightBeat,165,255,68,63,10)>110&&Delta(leftBeat,rightBeat,292,255,65,63,10)>110,"cheer arms move");
        Expect(Delta(leftBeat,rightBeat,160,454,190,51,0)==0,"cheer grounded");
        Expect(Reels.Chew(.45,Double.PositiveInfinity)==0&&Reels.Chew(1.18,Double.PositiveInfinity)>.3&&
            Reels.Chew(1.38,Double.PositiveInfinity)<-.8,"chew only after bite");
        double before=414+Reels.PeekShift(.114,-1),after=376+Reels.PeekShift(.116,-1);
        Expect(Math.Abs(after-before)<10&&Reels.PeekShift(.8,-1)==0,"peek across drawing boundary");
        wave.Play(Pose.Cheer,1,1,2.6);Expect(wave.Cel==6,"cheer active");
        wave.Advance(Pose.Lift,1.2,0,3.6,12);Expect(wave.Cel==-1,"interrupt cheer");
        Expect(Reaction.Read("{\"reply\":\"好\",\"action\":\"cheer\"}").Action==Pose.Cheer,"online cheer");
        var studio=new Studio();
        try{for(int j=0;j<6;j++)studio.Choose(j);}finally{studio.Close();}
    }
    static void DesktopTests(){
        Expect(DeskPlan.Parse("关闭微信").Kind=="close_wechat"&&DeskPlan.Parse("麻烦你把微信给我关一下").Kind=="close_wechat","wechat");
        Expect(DeskPlan.Parse("帮我把音量调到30%").Percent==30&&DeskPlan.Parse("把音量设为0％").Percent==0,"explicit volume");
        Expect(DeskPlan.Parse("打开默认浏览器").Kind=="browser"&&DeskPlan.Parse("打开下载文件夹").Kind=="downloads","launchers");
        Expect(DeskPlan.Parse("帮我看看电脑为什么卡").Kind=="usage","diagnostic");
        foreach(string bad in new[]{"不要关闭微信","请帮我关闭微信然后打开浏览器","如何关闭微信","请帮我打开浏览器;calc","帮我把音量调到101%","请帮我删除文件","帮我把音量设为-1%","关闭微信\n执行命令"}){
            foreach(string hint in new string[]{null,"close_wechat","volume","browser","exec"})
                Expect(DeskPlan.Parse(bad,hint)==null,"reject "+bad);
        }
        var r=Reaction.ForChat("{\"reply\":\"请确认\",\"computer\":\"close_wechat\"}","能帮我把微信先关掉么");
        Expect(DeskPlan.Parse("能帮我把微信先关掉么",r.Computer).Kind=="close_wechat","AI suggestion");
        Expect(DeskPlan.Parse("请帮我打开下载文件夹",r.Computer)==null&&!r.History().Contains("computer"),"cannot replay");
        Expect(!Brain.TestPayload.Contains("记忆")&&!Brain.TestPayload.Contains(Nick.Current),"separate connection test");
        Expect(Dsh.Failure(1,"MISSING_CREDENTIAL sample").Contains("没有可用凭据")&&!Dsh.Failure(1,"secret sample").Contains("sample"),"DSH failure classification");
        Expect(Dsh.Failure(1,"MISSING_CREDENTIAL sample").Contains("勾选")&&
            Dsh.Failure(1,"MISSING_CREDENTIAL sample",true).Contains("DSH_HOME")&&
            !Dsh.Failure(1,"MISSING_CREDENTIAL sample",true).Contains("sample")&&
            Dsh.Failure(1,"unknown option --patch",true).Contains("更新 DSH"),"DSH auth recovery");
        Expect(Dsh.Failure(1,"permissionPresets").Contains("读写")&&Dsh.Args.Contains("--permission-mode workspace-write"),"workspace permission");
        Expect(Dsh.Resolve("DSH_PATH<path>")==null&&Dsh.Resolve(@"C:\untrusted\helper.bat")==null,"unknown launcher");
        var temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"mipao-test-"+Guid.NewGuid().ToString("N"))).FullName;
        var exe=Path.Combine(temp,"dsh.exe");var shim=Path.Combine(temp,"dsh.cmd");
        try{
            File.WriteAllText(exe,"not an executable");File.WriteAllText(shim,"exit 1");
            Expect(Dsh.Resolve(exe).Exe==exe&&Dsh.Resolve(shim)==null,"resolve without executing");
        }finally{File.Delete(exe);File.Delete(shim);Directory.Delete(temp);}
    }
    static void CheckHarness(){
        string root=Path.Combine(Path.GetTempPath(),"mipao Harness "+Guid.NewGuid().ToString("N"));
        string dir=Path.Combine(root,"deepseek"),exe=Path.Combine(dir,"DeepSeek Harness.exe");
        string res=Path.Combine(dir,"resources"),runtime=Path.Combine(res,"runtime");
        string archive=Path.Combine(res,"app.asar"),profile=Path.Combine(root,"choice.txt");
        string bin=Path.Combine(runtime,@"cli\bin"),shim=Path.Combine(bin,"dsh.cmd");
        string uninstaller=Path.Combine(dir,"Uninstall DeepSeek Harness.exe");
        string script=Path.Combine(archive,@"dsh\node_modules\@deepseek-ai\dsh-desktop-host\lib\cli.js");
        var dirs=new List<string>();
        try{
            foreach(var d in new[]{root,dir,res,runtime,Path.Combine(runtime,"cli"),bin})
                dirs.Add(Directory.CreateDirectory(d).FullName);
            // Layout fixtures only. Inspect launch parameters, never run these files.
            foreach(var fixture in new[]{exe,uninstaller,shim})using(File.Create(fixture)){}
            Dsh.SaveChoice("\""+exe+"\"",profile);
            var selected=Dsh.ReadChoice(profile);
            Expect(selected.Electron&&selected.Unavailable!=null&&File.ReadAllText(profile)==exe,"save desktop without false ready");
            Expect(Dsh.Resolve(uninstaller)==null,"never select uninstaller");
            File.WriteAllText(archive,"archive fixture");
            foreach(string p in new[]{dir,exe,res,runtime,bin,shim,"\""+exe+"\""}){
                var d=Dsh.Resolve(p);
                Expect(d!=null&&d.Electron&&d.Unavailable==null&&d.Exe==exe&&d.Script==script,"Electron resolution");
                var info=d.StartInfo(dir,false);
                Expect(info.FileName==exe&&!info.UseShellExecute&&info.RedirectStandardInput&&info.CreateNoWindow,"direct process");
                Expect(info.Arguments=="--expose-internals \""+script+"\" --profile headless --permission-mode workspace-write -","official Electron syntax");
                Expect(info.EnvironmentVariables["ELECTRON_RUN_AS_NODE"]=="1"&&info.EnvironmentVariables["DSH_PERMISSION_MODE"]=="workspace-write","child mode");
                var probe=d.StartInfo(dir,true);
                Expect(probe.Arguments.EndsWith(" --profile headless --help")&&probe.EnvironmentVariables["DEEPSEEK_API_KEY"]==null,"offline probe");
            }
            var fromDisk=Dsh.ReadChoice(profile);
            Expect(fromDisk.Unavailable==null&&fromDisk.Electron,"reopen saved EXE");
            var write=fromDisk.StartInfo(dir,false);
            Expect(write.WorkingDirectory==dir&&write.Arguments.EndsWith(" --permission-mode workspace-write -")&&write.EnvironmentVariables["DSH_PERMISSION_MODE"]=="workspace-write","opt in workspace write");
            bool refusedRoot=false;
            try{fromDisk.StartInfo(Path.GetPathRoot(dir),false);}catch(ApplicationException){refusedRoot=true;}
            bool refusedMissing=false;
            try{fromDisk.StartInfo(null,false);}catch(ApplicationException){refusedMissing=true;}
            Expect(refusedRoot&&refusedMissing,"no root or implicit workspace");
            var testFile=Path.Combine(dir,"probe.txt");
            File.WriteAllText(testFile,"receipt-OK\n");
            Expect(Dsh.MatchesProbe(testFile,"receipt-OK")&&!Dsh.MatchesProbe(testFile,"receipt"),"verify actual file");
            File.Delete(testFile);
            string overlay=null;
            try{
                using(var login=new Dsh.LoginPatch(dir)){
                    overlay=login.FileName;
                    using(var stream=new FileStream(overlay,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                    using(var read=new StreamReader(stream)){
                        Expect(read.ReadToEnd()=="- id: credentials\n  disabled: false\n- id: authorization\n  disabled: false\n- id: deepseek-account\n  disabled: false\n","only auth flags");
                    }
                    var enabled=fromDisk.StartInfo(dir,false,login);
                    Expect(enabled.Arguments=="--expose-internals \""+script+"\" --profile headless --patch \""+overlay+"\" --permission-mode workspace-write -","scoped DSH auth");
                    Expect(!fromDisk.StartInfo(dir,true,login).Arguments.Contains("--patch"),"probe never opts in");
                    Expect(!fromDisk.StartInfo(dir,false).Arguments.Contains("--patch"),"no implicit opt in");
                    throw new OperationCanceledException();
                }
            }catch(OperationCanceledException){}
            Expect(overlay!=null&&!File.Exists(overlay),"clean overlay on cancellation");
            File.Delete(archive);
            bool stopped=false;
            try{fromDisk.StartInfo(dir,false);}catch(ApplicationException){stopped=true;}
            Expect(stopped,"recheck missing ASAR before launch");
        }finally{
            foreach(string p in new[]{exe,uninstaller,archive,profile,shim})File.Delete(p);
            dirs.Reverse();foreach(string d in dirs)Directory.Delete(d);
        }
    }
    static void CheckDshPicker(){
        CheckHarness();
        var dialog=Chat.DshFiles();
        Expect(dialog.FilterIndex==1&&dialog.Filter.Split('|')[1]=="*.*"&&dialog.CheckFileExists&&!dialog.Multiselect,"show all files by default");
        var root=Path.Combine(Path.GetTempPath(),"鲸鱼 DSH "+Guid.NewGuid().ToString("N"));
        string bundle=Path.Combine(root,"dsh-desktop"),node=Path.Combine(bundle,@"vendor\node\node.exe");
        string module=Path.Combine(bundle,@"node_modules\@deepseek-ai\dsh\lib\bin.js");
        string gui=Path.Combine(root,"DSH Desktop.exe"),saved=Path.Combine(root,"saved.txt");
        var dirs=new List<string>();
        try{
            foreach(string part in new[]{"","dsh-desktop",@"dsh-desktop\vendor",@"dsh-desktop\vendor\node",
                @"dsh-desktop\node_modules",@"dsh-desktop\node_modules\@deepseek-ai",
                @"dsh-desktop\node_modules\@deepseek-ai\dsh",@"dsh-desktop\node_modules\@deepseek-ai\dsh\lib"}){
                dirs.Add(Directory.CreateDirectory(Path.Combine(root,part)).FullName);
            }
            File.WriteAllText(gui,"not a CLI");
            Expect(Dsh.Resolve(gui)==null&&Dsh.Resolve(root)==null,"never run GUI exe as CLI");
            File.WriteAllText(node,"test");File.WriteAllText(module,"test");
            foreach(string p in new[]{root,gui,bundle,node,"  \""+gui+"\"  ",root.Replace('\\','/')}){
                var c=Dsh.Resolve(p);
                Expect(c!=null&&c.Exe==node&&c.Script==module,"resolve Desktop launcher");
            }
            Dsh.SaveChoice("\""+root+"\"",saved);
            Expect(Dsh.ReadChoice(saved).Script==module,"restore folder choice");
            Dsh.SaveChoice(gui,saved);
            bool refused=false;
            try{Dsh.SaveChoice(Path.Combine(root,"missing.exe"),saved);}catch(ApplicationException){refused=true;}
            Expect(refused&&File.ReadAllText(saved)==gui&&Dsh.ReadChoice(saved).Exe==node,"bad edits preserve old choice");
            File.Delete(module);
            Expect(Dsh.ReadChoice(saved)==null,"lost CLI must not start GUI");
        }finally{
            foreach(string file in new[]{node,module,gui,saved})File.Delete(file);
            dirs.Reverse();foreach(string dir in dirs)Directory.Delete(dir);
        }
    }
    static void Walls(){
        foreach(int size in new[]{158,218,282}){
            var free=new Rect(-1280,60,1280,768);
            var w=new Whale{Mode=Pose.Hide};
            var x=w.Dock(-1,size,free,-1280);
            Expect(Math.Abs(x+w.Clip.Bounds.Left-free.Left)<.01,"left dock");
            x=w.Dock(1,size,free,-size);
            Expect(Math.Abs(x+w.Clip.Bounds.Right-free.Right)<.01,"right dock");
            w.Undock();Expect(w.Clip==null,"release clip");
        }
        // The canvas bounds are the work area. Inspect the clipped result, not just a flip flag.
        const int width=620,height=320;
        var area=new Rect(0,0,width,height);
        var scene=new Canvas{Width=width,Height=height,ClipToBounds=true};
        foreach(int side in new[]{-1,1}){
            var w=new Whale{Width=320,Height=320,Mode=Pose.Hide,Time=.65};
            Canvas.SetLeft(w,w.Dock(side,320,area,0));scene.Children.Add(w);
        }
        scene.Measure(area.Size);scene.Arrange(area);scene.UpdateLayout();
        var pic=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        pic.Render(scene);
        var pixels=new byte[width*height*4];pic.CopyPixels(pixels,width*4,0);
        foreach(int side in new[]{-1,1}){
            int fingers=0,tail=0;
            for(int d=0;d<200;d++)for(int y=140;y<271;y++){
                int x=side<0?d:width-1-d;
                int a=(width*y+x)*4;
                if(pixels[a+3]<150)continue;
                if(d<15&&y>=150&&y<=189&&pixels[a+2]>211&&pixels[a+1]>156&&pixels[a+2]>pixels[a]+8)fingers++;
                if(d>=119&&y>=182&&pixels[a]>pixels[a+2]+18)tail++;
            }
            Expect(fingers>18,"hand at wall "+side);
            Expect(tail>90,"tail inside "+side);
        }
        scene.Background=new LinearGradientBrush(Color.FromRgb(222,239,255),Color.FromRgb(240,235,255),0);
        scene.UpdateLayout();Png(scene,"walls.png",width,height);
    }
    static async Task UpdateTests(){
        Expect(Updater.ProxyPort("")==0&&Updater.ProxyPort("7890")==7890,"system or loopback proxy");
        foreach(var bad in new[]{"0","localhost","-1","65536","user:pass"}){
            bool blocked=false;try{Updater.ProxyPort(bad);}catch(ApplicationException){blocked=true;}
            Expect(blocked,"reject malformed proxy port");
        }
        const string url="https://github.com/felix1919810/MipaoPet/releases/";
        Expect(Updater.Url(1,"v1.5.1",Updater.Package)==url+"download/v1.5.1/Mipao-Setup.exe","direct package");
        Expect(Updater.Url(2,null,"Mipao-update.txt")=="https://gh-proxy.com/"+url+"latest/download/Mipao-update.txt","mirror discovery");
        var origin=new Uri(Updater.Url(3,"v1.5.1",Updater.Package));
        Expect(origin.Host=="ghproxy.net","second mirror");
        Expect(Updater.Redirect(3,origin,new Uri("https://release-assets.githubusercontent.com/a")).Host=="ghproxy.net","keep mirror");
        foreach(string s in new[]{"http://github.com/x","https://ghproxy.net.bad.invalid/file","https://unrelated.invalid/x","https://ghproxy.net/https://other.invalid/"}){
            bool denied=false;try{Updater.Redirect(3,origin,new Uri(s));}catch(InvalidDataException){denied=true;}
            Expect(denied,"redirect rejection");
        }
        Expect(Updater.Url(2,null,Updater.Archive)=="https://gh-proxy.com/"+url+"latest/download/Mipao-Windows.zip","selected browser route");
        Expect(Updater.Reason(new TaskCanceledException()).Contains("超时"),"timeout diagnostic");
        Expect(Updater.Reason(new System.Net.WebException("DNS",System.Net.WebExceptionStatus.NameResolutionFailure)).Contains("DNS"),"DNS diagnostic");
        string tried="";
        var winner=await Updater.TryRoutes(0,i=>{
            tried+=i;
            if(i==1)throw new TaskCanceledException();
            if(i==2)throw new System.Net.Http.HttpRequestException();
            return Task.FromResult(new Updater.Candidate{Route=i});
        });
        Expect(tried=="123"&&winner.Route==3,"fallback order");
        tried="";bool failed=false;
        try{await Updater.TryRoutes(2,i=>{tried+=i;throw new IOException();});}
        catch(ApplicationException){failed=true;}
        Expect(failed&&tried=="2","manual route stays pinned");
        tried="";failed=false;
        try{await Updater.TryRoutes(0,i=>{tried+=i;throw new CryptographicException();});}
        catch(CryptographicException){failed=true;}
        Expect(failed&&tried=="1","signature failure is terminal");
        failed=false;
        try{Updater.Descriptor(Encoding.ASCII.GetBytes("v1.5.1|"+new string('0',64)+"|"+new string('A',512)));}
        catch(CryptographicException){failed=true;}
        Expect(failed,"reject forged release metadata");
    }
    static async Task BillingTests(){
        var day=new DateTime(2027,1,4);
        foreach(int min in new[]{539,540,719,720,839,840,1079,1080}){
            bool high=min==540||min==719||min==840||min==1079;
            var rate=new Tariff(day.AddMinutes(min));
            Expect(rate.Peak==high&&rate.Charge(100,900,50)==(high?.002204m:.001102m),"flash tariff "+min);
        }
        Expect(!new Tariff(new DateTime(2027,1,1,10,0,0)).Peak&&!new Tariff(day.AddDays(5).AddHours(11)).Peak,"holiday/weekend");
        var time=new DateTimeOffset(2027,1,4,1,0,0,TimeSpan.Zero);
        Expect(Tariff.Beijing(time).Hour==9,"China clock");
        var path=Path.Combine(Path.GetTempPath(),"mipao-usage-"+Guid.NewGuid().ToString("N")+".bin");
        try{
            var book=new UsageBook(path);
            var id=UsageBook.Group("first");
            int responses=0;
            var envelope=new JavaScriptSerializer().Serialize(new {model="deepseek-flash",created=time.ToUnixTimeSeconds(),
                usage=new {prompt_tokens=1000,prompt_cache_hit_tokens=100,prompt_cache_miss_tokens=900,completion_tokens=50,total_tokens=1050},
                choices=new[]{new {finish_reason="stop",message=new {content="ok"}}}});
            var text=await Brain.Complete(Brain.Payload(new Round[0],"check",null),true,CancellationToken.None,
                (s,t)=>book.Meter(id,()=>Task.FromResult(++responses==1?envelope.Replace("\"ok\"","\" \""):envelope)));
            Expect(text=="ok"&&responses==2&&!book.Unsaved,"meter retry");
            book.Record(id,envelope.Replace("\"prompt_cache_miss_tokens\":900","\"prompt_cache_miss_tokens\":800"),time);
            book.Record(id,"{}",time);
            book=new UsageBook(path);
            var summary=book.Get(id);
            Expect(!book.Unreadable&&summary.Total==.004408m&&summary.Calls==2&&summary.Missing==2&&summary.Tokens==2100,"persist and ignore malformed usage");
            Expect(book.Get(UsageBook.Group("second")).Total==0,"key isolation");
            summary.Add(day.AddDays(1),1,.01m,"test");
            Expect(summary.Today==.01m&&summary.Month==.014408m,"day rollover");
            summary.Add(day.AddMonths(1),1,.02m,"test");
            Expect(summary.Total==.034408m&&summary.Month==.02m,"month rollover");
            File.WriteAllText(path,"damaged");
            book=new UsageBook(path);book.Record(id,envelope,time);
            Expect(book.Unreadable&&File.ReadAllText(path)=="damaged","do not overwrite unreadable usage");
        }finally{File.Delete(path);}
        var balance=AccountBalance.Read("{\"is_available\":true,\"balance_infos\":[{\"currency\":\"CNY\",\"total_balance\":\"12.30\",\"granted_balance\":\"2.30\",\"topped_up_balance\":\"10.00\"},{\"currency\":\"USD\",\"total_balance\":\"0.01\",\"granted_balance\":\"0\",\"topped_up_balance\":\"0.01\"}]}");
        Expect(balance.Contains("CNY  12.30")&&balance.Contains("USD  0.01")&&balance.Contains("赠送 2.30"),"balance currencies");
    }
    static async Task Dialog(){
        await BillingTests();
        await UpdateTests();
        var serializer=new JavaScriptSerializer();
        const string spoken="泡泡说：\"星贝湾\"\n第 2 行";
        string request=Brain.Payload(new[]{new Round{Q="哪里",A=spoken}},"再说一次",null);
        var payload=serializer.Deserialize<Dictionary<string,object>>(request);
        var messages=(object[])serializer.DeserializeObject(serializer.Serialize(payload["messages"]));
        var history=(Dictionary<string,object>)messages[3];
        var line=serializer.Deserialize<Dictionary<string,object>>((string)history["content"]);
        Expect((string)history["role"]=="assistant"&&line.Count==7&&(string)line["reply"]==spoken&&(string)line["memory"]=="","JSON history escaping");
        string minimal="{\"reply\":\"咕噜\"}";
        Expect(Reaction.ForChat(minimal,"可以脸红一下吗？").Face=="blush","explicit expression");
        Expect(Reaction.ForChat(minimal,"请不要眨眼").Face=="normal","negative cue");
        var proposal=Reaction.ForChat(minimal,"请把这条加入小本子：纸船叫月亮。先问我。");
        Expect(proposal.Note=="纸船叫月亮"&&!proposal.History().Contains("纸船"),"proposal not copied into history");
        var token=CancellationToken.None;
        const string blank="{\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"content\":\"  \"}}]}";
        const string success="{\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"content\":\"ok\"}}]}";
        int n=0;
        string answer=await Brain.Complete(request,true,token,(s,t)=>{
            n++;Expect(n==1?s==request:s.Contains("上一条结果为空")&&s.Contains("再说一次")&&s.Contains("星贝湾"),"retry context");
            return Task.FromResult(n==1?blank:success);
        });
        Expect(answer=="ok"&&n==2,"blank recovery");
        string emptyLine=blank.Replace("\"  \"","\"{\\\"reply\\\":\\\" \\\"}\"");
        foreach(var sample in new[]{blank,emptyLine,blank.Replace("\"stop\"","null"),"{}",blank.Replace("stop","length"),"HTTP","cancel","no retry"}){
            n=0;bool failed=false;
            try{
                await Brain.Complete(request,sample!="no retry",sample=="cancel"?new CancellationToken(true):token,(s,t)=>{
                    n++;if(sample=="HTTP")throw new ApplicationException("HTTP");
                    return Task.FromResult(sample=="no retry"?blank:sample);
                });
            }catch(OperationCanceledException){failed=sample=="cancel";}
            catch(ApplicationException){failed=sample!="cancel";}
            Expect(failed&&n==(sample==blank||sample==emptyLine?2:sample=="cancel"?0:1),"attempt bound: "+sample);
        }
    }
    internal static int Run(){
        Task.Run((Func<Task>)Dialog).GetAwaiter().GetResult();
        DesktopTests();Motion();TimelineTests();
        var reaction=Reaction.Read("{\"reply\":\"来抱抱\",\"emotion\":\"warm\",\"action\":\"hug\",\"duration\":100,\"tail_speed\":3}");
        Expect(reaction.Action==Pose.Hug&&reaction.Seconds==12&&reaction.Tail==1.8,"bounded gesture");
        Expect(Reaction.Read("{\"reply\":\"x\",\"action\":\"exec\",\"memory\":\"密码123\"}").Action==Pose.Float,"reject non gesture");
        Expect(Reaction.Read("{\"reply\":\"x\",\"expression\":\"blush\"}").Face=="blush","shy without rice");
        Expect(Pet.Dance(.4)==Pose.SpinLeft&&Pet.Dance(.55)==Pose.SpinBack&&Pet.Dance(.7)==Pose.SpinRight,"dance");
        var date=new DateTime(2026,3,3,12,0,0);
        string record=Path.Combine(Path.GetTempPath(),"mipao-"+Guid.NewGuid().ToString("N")+".bin");
        try{
            Diary.Load(record);var life=Diary.Current;
            Expect(!life.Allowed(date),"no automatic requests by default");
            life.Cloud=true;life.Remember("明天考试",date);
            life.Charge(date);Expect(!life.Allowed(date.AddMinutes(55))&&life.Allowed(date.AddHours(1)),"throttle");
            life.Charge(date.AddHours(1));life.Charge(date.AddHours(2));
            Expect(!life.Allowed(date.AddHours(4))&&!life.Allowed(date.AddDays(1).AddHours(-9)),"daily and night limits");
            Expect(life.Save()&&!File.ReadAllText(record).Contains("明天考试"),"protected notes");
            Diary.Load(record);
            Expect(Diary.Current.Next=="2026-03-04"&&Diary.Current.Notes.Contains("考试"),"saved memory");
        }finally{File.Delete(record);Diary.Current=new Diary();}
        Expect(Updater.Tag("v1.10.0")>Updater.Tag("v1.9.4"),"version ordering");
        bool rejected=false;try{Updater.Tag("v1.3.2/other");}catch(InvalidDataException){rejected=true;}
        Expect(rejected,"bad update tag");
        Expect(Updater.PublicTag(new Uri("https://github.com/felix1919810/MipaoPet/releases/tag/v1.3.1"))=="v1.3.1","release via public redirect");
        rejected=false;
        try{Updater.PublicTag(new Uri("https://github.com/other/MipaoPet/releases/tag/v1.4.0"));}catch(InvalidDataException){rejected=true;}
        Expect(rejected,"reject unrelated releases");
        rejected=false;try{Updater.Verify(new MemoryStream(new byte[5000]),"v9.0.0",new byte[384]);}catch(CryptographicException){rejected=true;}
        Expect(rejected,"unsigned update");
        var extraRig=new Rig();
        for(int i=7;i<=12;i++){
            var posePixels=Pixels(extraRig.Render((Pose)i,1,0,0));
            Expect(posePixels[3]==0&&posePixels[(256*512+256)*4+3]>120,"expression "+i);
        }
        Expect(!Home.Valid("TOKEN<secret>")&&Home.Valid("sk-example-only-12345"),"key validation");
        int minutes;string task;
        Expect(Brain.Reminder("25分钟后提醒我喝水",out minutes,out task)&&minutes==25&&task=="喝水","reminder");
        Expect(Brain.Reminder("半小时后提醒我睡觉",out minutes,out task)&&minutes==30&&task=="睡觉","half hour");
        Expect(!Brain.Reminder("0分钟后提醒我喝水",out minutes,out task),"zero");
        Expect(!Brain.Reminder("1441分钟后提醒我喝水",out minutes,out task),"range");
        Expect(Brain.Meal(new DateTime(2026,1,1,12,9,0))&&!Brain.Meal(new DateTime(2026,1,1,12,10,0)),"meal");
        Expect(Brain.State(false,false,true,Pose.Love,false,false)==Pose.Hide,"peek");
        Expect(Brain.State(false,false,true,Pose.Float,false,true)==Pose.Sleep,"sleep");
        Expect(Brain.State(true,true,false,Pose.Lunch,true,false)==Pose.Lift,"drag");
        var rect=new Rect(-1920,0,1920,1080);
        Expect(Pet.Side(-1910,218,rect)==-1&&Pet.Side(-226,218,rect)==1&&Pet.Side(-800,218,rect)==0,"monitors");
        var data=Brain.Payload(new[]{new Round{Q="test1",A="reply1"}},"test2",new byte[]{1,2,3});
        Expect(data.Contains("reply1")&&data.Contains("AQID")&&data.Contains("deepseek-flash"),"chat");
        Expect(Brain.Parse("{\"choices\":[{\"message\":{\"content\":\"hello\"}}]}")=="hello","answer");
        bool failed=false;try{Brain.Parse("{}");}catch{failed=true;}Expect(failed,"malformed reply");
        Expect(Brain.Offline("你好").Contains("咕噜"),"offline");
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        CheckDshPicker();Walls();
        var pet=new Pet();
        var chat=pet.Chat;
        var root=(Border)chat.Content;
        Expect(root.FindName("PickDsh") is Button&&root.FindName("PickDshFolder") is Button&&
               root.FindName("DshPath") is TextBox&&root.FindName("ApplyDsh") is Button&&root.FindName("TestDsh") is Button,"DSH controls");
        var feed=(StackPanel)root.FindName("Feed");
        Expect(((CheckBox)root.FindName("Balloons")).IsChecked==true&&
               ((CheckBox)root.FindName("CloudBubble")).IsChecked==false&&
               root.FindName("TrySpeech") is Button&&root.FindName("Cuddle") is Button,"speech controls");
        var input=(TextBox)root.FindName("Input");
        input.Text="贴贴";
        ((Button)root.FindName("Send")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Expect(feed.Children.Count==3&&input.Text=="","send");
        ((Button)root.FindName("Clean")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Expect(feed.Children.Count==0,"cache");
        Action<string> press=id=>((Button)root.FindName(id)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var desk=(Border)root.FindName("DeskCard");
        var auth=(CheckBox)root.FindName("DshLogin");
        Expect(root.FindName("ImportZip") is Button&&root.FindName("CheckAccount") is Button,"update and dsh tests");
        press("GoUpdate");Expect(((FrameworkElement)root.FindName("PageUpdate")).Visibility==Visibility.Visible&&((FrameworkElement)root.FindName("PageConnect")).Visibility==Visibility.Collapsed,"update tab");
        press("GoConnect");Expect(((FrameworkElement)root.FindName("PageConnect")).Visibility==Visibility.Visible,"connect tab");
        press("GoUsage");Expect(((FrameworkElement)root.FindName("PageUsage")).Visibility==Visibility.Visible&&root.FindName("RefreshBalance") is Button&&((FrameworkElement)root.FindName("PageConnect")).Visibility==Visibility.Collapsed,"usage tab");
        press("GoHome");
        var a1=new byte[180];var b1=new byte[180];b1[0]=255;
        Expect(ViewSession.Changed(null,a1)&&!ViewSession.Changed(a1,b1),"ignore tiny changes");
        for(int j=0;j<10;j++)b1[j]=125;
        Expect(ViewSession.Changed(a1,b1),"notice screen change");
        string vision=ViewSession.Request(new byte[]{1,2,3});
        Expect(vision.Contains("data:image/jpeg;base64,AQID")&&!vision.Contains("computer_action")&&!vision.Contains("仅作为偏好资料"),"isolated viewing context");
        Expect(Pet.Region(.45,.2,false)==0&&Pet.Region(.5,.44,false)==1&&Pet.Region(.82,.65,false)==2&&Pet.Region(.18,.65,true)==2&&Pet.Region(.52,.7,false)==3,"touch zones");
        Expect(Rig.Impulse(-1)==0&&Rig.Impulse(.1)>.25&&Rig.Impulse(1.3)==0,"touch recovery");
        Expect(Brain.Offline("到家了").Contains("尾巴"),"offline home");
        press("Online");Expect(((Button)root.FindName("Watch")).Visibility==Visibility.Visible,"online watch control");
        Expect(auth.Visibility==Visibility.Collapsed&&auth.IsChecked==true,"saved credentials hidden outside dsh");
        press("Agent");Expect(auth.Visibility==Visibility.Visible&&auth.IsChecked==true,"saved credentials default");
        auth.IsChecked=false;
        press("Online");press("Agent");Expect(auth.IsChecked==false,"retain cli override");
        var openFolder=(Button)root.FindName("OpenWorkspace");
        Expect(root.FindName("AllowWrite")==null&&!openFolder.IsEnabled&&((Button)root.FindName("Watch")).Visibility==Visibility.Collapsed,"no write before folder");
        chat.SelectWorkspace(Path.GetTempPath());
        Expect(openFolder.IsEnabled&&((TextBlock)root.FindName("Status")).Text.Contains("读写"),"select makes workspace writable");
        press("Offline");press("Agent");
        Expect(openFolder.IsEnabled&&((TextBlock)root.FindName("FolderName")).Text==Dsh.Workspace(Path.GetTempPath()),"keep workspace for this session");
        press("ClearFolder");Expect(!openFolder.IsEnabled,"clear workspace");
        auth.IsChecked=true;
        input.Text="关闭微信";press("Send");
        Expect(!chat.Busy&&desk.Visibility==Visibility.Visible&&((TextBlock)root.FindName("DeskText")).Text.Contains("主窗口"),"local first in DSH");
        press("NoPlan");Expect(desk.Visibility==Visibility.Collapsed,"cancel without side effect");
        input.Text="打开浏览器";press("Send");press("Offline");
        Expect(desk.Visibility==Visibility.Collapsed,"switch drops plan");
        Expect(auth.Visibility==Visibility.Collapsed&&auth.IsChecked==true,"retain saved credentials after switch");
        input.Text="把音量调到30%";press("Send");input.Text="不要";
        Expect(desk.Visibility==Visibility.Collapsed,"editing drops old plan");
        input.Clear();press("Clean");
        string prefs=Path.Combine(Path.GetTempPath(),"Mipao-"+Guid.NewGuid().ToString("N")+".txt");
        try{
            Nick.Load(prefs);
            var name=(TextBox)root.FindName("NameInput");
            var save=(Button)root.FindName("SaveName");
            name.Text="小鲸蓝";
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(((TextBlock)root.FindName("Nickname")).Text=="小鲸蓝" && pet.Title.StartsWith("小鲸蓝"),"rename UI");
            Expect(File.ReadAllText(prefs)=="小鲸蓝","name stored");
            Nick.Current=Nick.Default;Nick.Load(prefs);
            Expect(Nick.Current=="小鲸蓝"&&Brain.Offline("你叫什么").Contains("小鲸蓝"),"reload name");
            Expect(Brain.Payload(new Round[0],"test",null).Contains("小鲸蓝")&&Brain.Persona.Contains("小鲸蓝"),"online nickname");
            name.Text="  ";save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(File.ReadAllText(prefs)=="小鲸蓝"&&!Nick.Valid("1234567890123")&&!Nick.Valid("X<>"),"reject bad nickname");
            ((Button)root.FindName("ResetName")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Nick.Load(prefs);
            Expect(Nick.Current==Nick.Default&&File.ReadAllText(prefs)==Nick.Default,"default name");
        }finally{File.Delete(prefs);}
        try{
            Diary.Load(record);
            Expect(root.FindName("CheckRoute") is Button&&root.FindName("WebUpdate") is Button,"update diagnostics UI");
            var routes=(ComboBox)root.FindName("UpdateRoute");
            Expect(routes.Items.Count==4&&routes.SelectedIndex==0,"auto mode default");
            routes.SelectedIndex=3;
            Diary.Load(record);Expect(Diary.Current.UpdateRoute==3,"saved mirror");
            routes.SelectedIndex=0;
            press("GoPersona");
            Expect(((FrameworkElement)root.FindName("PagePersona")).Visibility==Visibility.Visible,"style page");
            var draft=(TextBox)root.FindName("StyleDraft");
            press("ToneCalm");Expect(draft.Text==Brain.CalmStyle&&Diary.Current.Tone==Brain.DefaultStyle,"style draft isolated");
            press("StyleSave");Diary.Load(record);
            Expect(Brain.Offline("你好")=="我在。"&&Brain.Offline("累").StartsWith("辛苦了"),"local preset");
            Diary.Current.Notes="测试记忆甲";
            draft.Text="用海盐味的比喻，少反问。";press("StyleSave");Diary.Load(record);
            string prompt=Brain.Payload(new Round[0],"好",null);
            Expect(prompt.Contains("海盐味")&&prompt.Contains("测试记忆甲")&&!Brain.Persona.Contains("海盐味"),"custom voice in profile only");
            string trial=Brain.Preview("短句和蓝莓");
            Expect(trial.Contains("短句和蓝莓")&&!trial.Contains("测试记忆甲")&&!trial.Contains("海盐味")&&!trial.Contains("close_wechat"),"preview isolation");
            Expect(!ViewSession.Request(new byte[]{1}).Contains("海盐味"),"no personality leak to watch");
            press("StyleReset");Diary.Load(record);
            Expect(Diary.Current.Tone==Brain.DefaultStyle&&Diary.Current.Notes=="测试记忆甲","restore without erasing diary");
            var lips=(CheckBox)root.FindName("Lips");
            Expect(lips.IsChecked==true&&((CheckBox)root.FindName("Still")).IsChecked==true,"quiet default");
            lips.IsChecked=false;lips.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Diary.Load(record);
            Expect(!Diary.Current.Lips,"saved lips");lips.IsChecked=true;
            press("GoHome");
            File.Delete(record);Diary.Load(record);
            Action<string> click=id=>((Button)root.FindName(id)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var card=(Border)root.FindName("Proposal");
            input.Text="脸红";click("Send");
            Expect(feed.Children.Count>0,"blush command");
            input.Text="记住 明天有面试";click("Send");
            Expect(card.Visibility==Visibility.Visible&&Diary.Current.Notes==""&&!File.Exists(record),"no silent save");
            click("DeclineNote");click("ConfirmNote");
            Expect(card.Visibility==Visibility.Collapsed&&Diary.Current.Notes=="","reject note");
            input.Text="记住 明天有面试";click("Send");click("ConfirmNote");
            Diary.Load(record);
            var d=Diary.Current;
            Expect(d.Notes.Contains("明天有面试")&&d.Follow=="明天有面试","confirm and restart");
            var when=DateTime.Today.AddDays(1).AddHours(11);
            int before=feed.Children.Count;
            d.Nudge=false;chat.CheckIn(120,when).GetAwaiter().GetResult();
            d.Nudge=true;chat.CheckIn(20,when).GetAwaiter().GetResult();
            Expect(feed.Children.Count==before&&d.Follow!="","hold follow-up");
            chat.CheckIn(120,when).GetAwaiter().GetResult();
            Diary.Load(record);chat.CheckIn(220,when).GetAwaiter().GetResult();
            Expect(Diary.Current.Follow==""&&Diary.Current.Next==""&&feed.Children.Count==before+1,"one follow-up only");
            Diary.Current.Remember("面试结束了",when);
            Expect(Diary.Current.Next=="","past event");
        }finally{File.Delete(record);Diary.Current=new Diary();}
        var grid=new System.Windows.Controls.Canvas{Width=1090,Height=614,Background=new LinearGradientBrush(Color.FromRgb(223,239,255),Color.FromRgb(230,224,255),30)};
        for(int i=0;i<6;i++){
            var pose=(Pose)i;
            var bitmap=Whale.Frame(pose);
            var pixels=new byte[4];
            bitmap.CopyPixels(new Int32Rect(0,0,1,1),pixels,4,0);
            Expect(pixels[3]<15,"transparent sprite "+pose);
            bitmap.CopyPixels(new Int32Rect(256,256,1,1),pixels,4,0);
            Expect(pixels[3]>160,"solid sprite "+pose);
            var sprite=new Whale{Width=205,Height=205,Mode=pose,Time=1.1};
            Canvas.SetLeft(sprite,20+i%3*214);Canvas.SetTop(sprite,45+i/3*270);grid.Children.Add(sprite);
            var label=new TextBlock{Text=new[]{"陪伴","贴贴","探头","午睡","吃白饭","思考"}[i],FontSize=16,FontFamily=new FontFamily("Microsoft YaHei UI"),Foreground=Brushes.MidnightBlue,Width=205,TextAlignment=TextAlignment.Center};
            Canvas.SetLeft(label,20+i%3*214);Canvas.SetTop(label,254+i/3*270);grid.Children.Add(label);
        }
        var moods=new Canvas{Width=720,Height=276,Background=new LinearGradientBrush(Color.FromRgb(225,241,255),Color.FromRgb(243,231,255),30)};
        for(int i=0;i<3;i++){
            var pose=new[]{Pose.Shy,Pose.Hug,Pose.Spin}[i];
            var sprite=new Whale{Width=230,Height=230,Mode=pose,Time=.54};
            Canvas.SetLeft(sprite,5+240*i);Canvas.SetTop(sprite,3);moods.Children.Add(sprite);
            var label=new TextBlock{Text=new[]{"害羞藏饭碗","张手抱抱","转圈前的眨眼"}[i],Width=240,FontSize=16,FontFamily=new FontFamily("Microsoft YaHei UI"),Foreground=Brushes.MidnightBlue,TextAlignment=TextAlignment.Center};
            Canvas.SetLeft(label,i*240);Canvas.SetTop(label,238);moods.Children.Add(label);
        }
        moods.Measure(new Size(720,276));moods.Arrange(new Rect(0,0,720,276));moods.UpdateLayout();
        Png(moods,"moods.png",720,276);
        chat.Content=null;feed.Children.Clear();
        chat.Add("我是米泡，今天也想黏在你旁边～\n摸摸头、喂口饭，或者让我提醒你喝水吧。",false);
        chat.Add("25分钟后提醒我休息",true);
        chat.Add("好呀，等你忙完，我们一起伸个懒腰！",false);
        root.Width=398;root.Height=564;Canvas.SetLeft(root,665);Canvas.SetTop(root,25);grid.Children.Add(root);
        grid.Measure(new Size(1090,614));grid.Arrange(new Rect(0,0,1090,614));grid.UpdateLayout();
        Png(grid,"preview.png",1090,614);
        pet.Quitting=true;chat.Close();app.Shutdown();
        return 0;
    }
}
}


