using System;
using System.Net.Http;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Reflection;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace Mipao {
internal static class Updater {
    internal const string Repo="felix1919810/MipaoPet", Package="Mipao-Setup.exe";
    internal static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
    static readonly HttpClient http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
        Timeout=TimeSpan.FromSeconds(65),MaxResponseContentBufferSize=32*1024*1024
    };
    internal static Version Tag(string tag){
        if(tag==null||!Regex.IsMatch(tag,@"\Av(0|[1-9]\d{0,4})\.(0|[1-9]\d{0,4})\.(0|[1-9]\d{0,4})\z"))throw new InvalidDataException();
        Version v=new Version(tag.Substring(1)+".0");
        if(tag!="v"+v.ToString(3))throw new InvalidDataException();
        return v;
    }
    internal static readonly string[] Names={"自动切换（推荐）","GitHub 直连","加速一 · gh-proxy.com","加速二 · ghproxy.net"};
    const string Root="https://github.com/"+Repo+"/releases/";
    static readonly string[] Prefix={"","","https://gh-proxy.com/","https://ghproxy.net/"};
    internal static int[] Order(int selected){
        if(selected<0||selected>=Names.Length)throw new ArgumentOutOfRangeException("selected");
        return selected==0?new[]{1,2,3}:new[]{selected};
    }
    internal static string Url(int route,string tag,string asset){
        if(route<1||route>=Prefix.Length)throw new InvalidDataException();
        if(asset!=Package&&asset!=Package+".sig"&&asset!="Mipao-update.txt")throw new InvalidDataException();
        if(tag!=null)Tag(tag);
        return Prefix[route]+Root+(tag==null?"latest/download/":"download/"+tag+"/")+asset;
    }
    internal static Uri Redirect(int route,Uri current,Uri next){
        if(next==null||route<1||route>=Prefix.Length)throw new InvalidDataException();
        var u=next.IsAbsoluteUri?next:new Uri(current,next);
        if(u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo!=""||u.Fragment!="")throw new InvalidDataException();
        bool asset=u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com";
        bool repo=u.AbsoluteUri.StartsWith(Root,StringComparison.Ordinal);
        if(route==1&&(repo||asset))return u;
        if(route>1){
            string prefix=Prefix[route];
            // A mirror may return an upstream Location. Keep even that hop on the selected route.
            if(repo||asset)return new Uri(prefix+u.AbsoluteUri);
            if(u.AbsoluteUri.StartsWith(prefix+Root,StringComparison.Ordinal)||
               u.AbsoluteUri.StartsWith(prefix+"https://release-assets.githubusercontent.com/",StringComparison.Ordinal)||
               u.AbsoluteUri.StartsWith(prefix+"https://objects.githubusercontent.com/",StringComparison.Ordinal))return u;
        }
        throw new InvalidDataException();
    }
    static async Task<byte[]> Get(int route,string url,int max){
        Uri uri=new Uri(url);
        using(var limit=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(max>1500000?60:15))){
            for(int i=0;i<5;i++){
                using(var req=new HttpRequestMessage(HttpMethod.Get,uri)){
                    req.Headers.UserAgent.ParseAdd("MipaoPet/"+Current.ToString(3));
                    req.Headers.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue{NoCache=true};
                    using(var r=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,limit.Token).ConfigureAwait(false)){
                        int code=(int)r.StatusCode;
                        if(code==301||code==302||code==303||code==307||code==308){
                            uri=Redirect(route,uri,r.Headers.Location);continue;
                        }
                        if(code!=200)throw new HttpRequestException("HTTP "+code);
                        if(r.Content.Headers.ContentLength>max)throw new InvalidDataException();
                        using(var input=await r.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using(var cancel=limit.Token.Register(()=>input.Dispose()))
                        using(var output=new MemoryStream()){
                            var buf=new byte[32768];int n;
                            while((n=await input.ReadAsync(buf,0,buf.Length,limit.Token).ConfigureAwait(false))>0){
                                if(output.Length+n>max)throw new InvalidDataException();
                                output.Write(buf,0,n);
                            }
                            limit.Token.ThrowIfCancellationRequested();
                            if(output.Length==0||r.Content.Headers.ContentLength.HasValue&&output.Length!=r.Content.Headers.ContentLength.Value)
                                throw new InvalidDataException();
                            return output.ToArray();
                        }
                    }
                }
            }
        }
        throw new InvalidDataException();
    }
    internal static string ReadRelease(string json){
        var data=new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;
        if(data==null||!(data["draft"] is bool)||!(data["prerelease"] is bool)||
           (bool)data["draft"]||(bool)data["prerelease"]||!(data["assets"] is object[]))throw new InvalidDataException();
        string tag=(string)data["tag_name"];Tag(tag);
        var assets=((object[])data["assets"]).Cast<Dictionary<string,object>>().ToList();
        if(assets.Any(x=>x==null))throw new InvalidDataException();
        foreach(var asset in new[]{Package,Package+".sig"}){
            if(assets.Count(a=>(string)a["name"]==asset&&(string)a["state"]=="uploaded")!=1)
                throw new ApplicationException("安装包或签名还没有发布完成。");
        }
        return tag;
    }
    internal static string PublicTag(Uri target){
        const string prefix="https://github.com/"+Repo+"/releases/tag/";
        if(target==null||!target.IsAbsoluteUri||!target.AbsoluteUri.StartsWith(prefix,StringComparison.Ordinal))
            throw new InvalidDataException("版本链接不属于此仓库");
        string tag=target.AbsoluteUri.Substring(prefix.Length);Tag(tag);return tag;
    }
    internal static async Task<string> Latest(){
        // Use GitHub's public latest-release location even on shared networks
        // where the anonymous REST quota has been exhausted.
        try{
            using(var request=new HttpRequestMessage(HttpMethod.Get,"https://github.com/"+Repo+"/releases/latest")){
                request.Headers.UserAgent.ParseAdd("MipaoPet/"+Current.ToString(3));
                request.Headers.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue{NoCache=true};
                using(var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(7)))
                using(var r=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false)){
                    int status=(int)r.StatusCode;
                    if(status==301||status==302||status==303||status==307||status==308)
                        return PublicTag(r.Headers.Location);
                }
            }
        }catch(HttpRequestException){}
        catch(TaskCanceledException){}

        return ReadRelease(Encoding.UTF8.GetString(await Get(1,"https://api.github.com/repos/"+Repo+"/releases/latest",1500000).ConfigureAwait(false)));
    }
    internal static void Verify(Stream content,string tag,byte[] sig){
        Tag(tag);
        if(sig.Length!=384||content.Length<1024||content.Length>32*1024*1024)throw new InvalidDataException();
        string hash;
        using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(content)).Replace("-","").ToLowerInvariant();
        VerifyDigest(tag,hash,sig);
    }
    static void VerifyDigest(string tag,string hash,byte[] sig){
        Tag(tag);
        if(sig.Length!=384||!Regex.IsMatch(hash,@"\A[a-f0-9]{64}\z"))throw new InvalidDataException();
        byte[] msg=Encoding.ASCII.GetBytes(Repo+"|"+tag+"|"+Package+"|"+hash);
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("release-public.xml"))
        using(var reader=new StreamReader(s))
        using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
            rsa.PersistKeyInCsp=false;rsa.FromXmlString(reader.ReadToEnd());
            if(!rsa.VerifyData(msg,"SHA256",sig))throw new CryptographicException("发布签名不一致");
        }
    }
    internal static void CheckFile(string file,string tag,byte[] signature){
        if((File.GetAttributes(file)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)throw new IOException();
        using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
            Verify(locked,tag,signature);
            if(new Version(FileVersionInfo.GetVersionInfo(file).FileVersion)!=Tag(tag))throw new InvalidDataException();
        }
    }
    internal sealed class Candidate {
        internal int Route;
        internal string Tag;
        internal byte[] Signature,Bytes;
    }
    internal static Candidate Descriptor(byte[] bytes){
        if(bytes==null||bytes.Length>1024)throw new InvalidDataException();
        var parts=Encoding.ASCII.GetString(bytes).Split('|');
        if(parts.Length!=3||parts[2].Length!=512)throw new InvalidDataException();
        byte[] sig;
        try{sig=Convert.FromBase64String(parts[2]);}catch(FormatException){throw new InvalidDataException();}
        VerifyDigest(parts[0],parts[1],sig);
        return new Candidate{Tag=parts[0],Signature=sig};
    }
    internal static async Task<Candidate> TryRoutes(int selected,Func<int,Task<Candidate>> fetch){
        var failed=new List<string>();
        foreach(int route in Order(selected)){
            try{return await fetch(route).ConfigureAwait(false);}
            catch(CryptographicException){throw;}
            catch(Exception e){
                if(!(e is HttpRequestException||e is OperationCanceledException||e is IOException||
                     e is ObjectDisposedException||e is InvalidDataException||e is ApplicationException||
                     e is System.Net.WebException||e is ArgumentException||e is FormatException||
                     e is InvalidCastException||e is KeyNotFoundException))throw;
                failed.Add(Names[route]);
            }
        }
        throw new ApplicationException(String.Join("、",failed)+" 未能取得完整更新。请换线路或稍后重试。");
    }
    internal static Task<Candidate> Obtain(int selected,bool probe,Action<string> progress){
        string pinned=null;
        return TryRoutes(selected,async route=>{
            string name=Names[route];
            progress(name+" · 正在检查版本…");
            Candidate item;
            if(route==1){
                var tag=await Latest().ConfigureAwait(false);
                item=new Candidate{Tag=tag};
            }else{
                // A signed tag/hash/signature tuple lets a client with no GitHub connectivity check releases.
                byte[] raw=await Get(route,Url(route,pinned,"Mipao-update.txt"),1024).ConfigureAwait(false);
                item=Descriptor(raw);
            }
            item.Route=route;
            Version version=Tag(item.Tag);
            if(pinned!=null&&pinned!=item.Tag)throw new InvalidDataException();
            if(version<Current||probe&&version!=Current)throw new InvalidDataException();
            if(!probe&&version==Current)return item;
            pinned=item.Tag;
            progress(name+" · 正在下载并验证 "+pinned+"…");
            if(item.Signature==null)item.Signature=await Get(route,Url(route,pinned,Package+".sig"),384).ConfigureAwait(false);
            byte[] bytes=await Get(route,Url(route,pinned,Package),32*1024*1024).ConfigureAwait(false);
            using(var data=new MemoryStream(bytes))Verify(data,pinned,item.Signature);
            item.Bytes=bytes;
            return item;
        });
    }
    // Installation is never retried by the network fallback loop.
    internal static void Install(Candidate item){
        string tag=item.Tag;
        byte[] bytes=item.Bytes,sig=item.Signature;
        if(bytes==null||Tag(tag)<=Current)throw new InvalidDataException();
        using(var data=new MemoryStream(bytes))Verify(data,tag,sig);
        string current=Home.FileAt("Mipao.exe");
        if(!String.Equals(Assembly.GetExecutingAssembly().Location,current,StringComparison.OrdinalIgnoreCase))
            throw new ApplicationException("请先安装桌宠，再从桌面快捷方式打开。");
        Home.Ensure();
        string staged=Home.FileAt("next-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var f=File.Open(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
            CheckFile(staged,tag,sig);
            Swap(staged,current,tag,sig);
        }finally{if(File.Exists(staged))File.Delete(staged);}
    }
    // Never run a downloaded setup. Keep the running image and its settings alive.
    internal static void Swap(string staged,string current,string tag,byte[] sig){
        var previous=Path.Combine(Path.GetDirectoryName(current),"Mipao.previous");
        if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        if(Tag(tag)<=new Version(FileVersionInfo.GetVersionInfo(current).FileVersion))throw new InvalidDataException();
        CheckFile(staged,tag,sig);
        if(File.Exists(previous))File.Delete(previous);
        File.Move(current,previous);
        try{
            File.Move(staged,current);
            CheckFile(current,tag,sig);
        }catch{
            if(File.Exists(current))File.Move(current,staged);
            File.Move(previous,current);throw;
        }
    }
    internal static async Task Probe(int route){
        var item=await Obtain(route,true,s=>{}).ConfigureAwait(false);
        if(item.Bytes==null||Current!=Tag(item.Tag))throw new InvalidDataException();
    }
}
internal sealed partial class Chat {
    void UpdateChoices(){
        var box=Get<ComboBox>("UpdateRoute");
        var label=Get<TextBlock>("UpdateInfo");
        box.ItemsSource=Updater.Names;
        box.SelectedIndex=Life.UpdateRoute;
        if(box.SelectedIndex>0)label.Text="仅使用已选线路，安装前校验签名。";
        box.SelectionChanged+=delegate{
            int selected=box.SelectedIndex;
            if(selected<0||selected>=Updater.Names.Length)return;
            Life.UpdateRoute=selected;
            string tip=selected==0?"先直连，网络失败时按顺序换线。":selected==1?"仅使用 GitHub 直连。":"仅使用所选第三方代理检查版本和下载。";
            label.Text=tip+(Life.Save()?" 安装前校验签名。":" 线路仅本次生效。");
        };
        Click("Update",UpdateClick);
    }
    async void UpdateClick(){
        if(writing||Busy||taking)return;
        var label=Get<TextBlock>("UpdateInfo");var button=Get<Button>("Update");
        var box=Get<ComboBox>("UpdateRoute");
        bool done=false;
        writing=true;box.IsEnabled=button.IsEnabled=false;CancelPrompt();
        try{
            var item=await Updater.Obtain(box.SelectedIndex,false,s=>{
                Dispatcher.BeginInvoke(new Action(()=>{if(writing&&!pet.Quitting)label.Text=s;}));
            });
            if(pet.Quitting)return;
            string via=Updater.Names[item.Route];
            if(item.Bytes==null){label.Text=via+" · 当前已是该线路最新版本。";return;}
            Updater.Install(item);
            done=true;label.Text=via+" · "+item.Tag+" 已安装。托盘退出再打开生效。";
        }catch(ApplicationException e){label.Text=e.Message;}
        catch(CryptographicException){label.Text="签名验证失败，已停止更新，不会跳过校验。";}
        catch(Exception){label.Text="更新未完成，请检查安装目录或手动更新。";}
        finally{writing=false;box.IsEnabled=button.IsEnabled=!done;}
    }
}
}
