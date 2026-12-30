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
    static async Task<byte[]> Get(string url,int max){
        Uri uri=new Uri(url);
        for(int i=0;i<4;i++){
            using(var req=new HttpRequestMessage(HttpMethod.Get,uri)){
                req.Headers.UserAgent.ParseAdd("MipaoPet/"+Current.ToString(3));
                using(var r=await http.SendAsync(req).ConfigureAwait(false)){
                    int code=(int)r.StatusCode;
                    if(code==301||code==302||code==307||code==308){
                        var u=r.Headers.Location;
                        if(u==null||!u.IsAbsoluteUri||u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo!=""||
                           !(u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com"||u.Host=="github.com"))throw new InvalidDataException();
                        uri=u;continue;
                    }
                    if(code!=200)throw new ApplicationException("GitHub 返回 "+code+"，请稍后重试。");
                    byte[] b=await r.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    if(b.Length==0||b.Length>max)throw new InvalidDataException();
                    return b;
                }
            }
        }
        throw new InvalidDataException();
    }
    internal static string ReadRelease(string json){
        var data=new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;
        if(data==null||(bool)data["draft"]||(bool)data["prerelease"])throw new InvalidDataException();
        string tag=(string)data["tag_name"];Tag(tag);
        var assets=((object[])data["assets"]).Cast<Dictionary<string,object>>().ToList();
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
                using(var r=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false)){
                    int status=(int)r.StatusCode;
                    if(status==301||status==302||status==303||status==307||status==308)
                        return PublicTag(r.Headers.Location);
                }
            }
        }catch(HttpRequestException){}
        catch(TaskCanceledException){}

        return ReadRelease(Encoding.UTF8.GetString(await Get("https://api.github.com/repos/"+Repo+"/releases/latest",1500000).ConfigureAwait(false)));
    }
    internal static void Verify(Stream content,string tag,byte[] sig){
        Tag(tag);
        if(sig.Length!=384||content.Length<1024||content.Length>32*1024*1024)throw new InvalidDataException();
        string hash;
        using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(content)).Replace("-","").ToLowerInvariant();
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
    internal static async Task Fetch(string tag,bool install){
        string url="https://github.com/"+Repo+"/releases/download/"+tag+"/"+Package;
        var sig=await Get(url+".sig",384).ConfigureAwait(false);
        byte[] bytes=await Get(url,32*1024*1024).ConfigureAwait(false);
        using(var data=new MemoryStream(bytes))Verify(data,tag,sig);
        if(!install)return;
        if(Tag(tag)<=Current)throw new InvalidDataException();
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
    internal static async Task Probe(){
        string tag=await Latest().ConfigureAwait(false);
        if(Current!=Tag(tag))throw new InvalidDataException("release version");
        await Fetch(tag,false).ConfigureAwait(false);
    }
}
internal sealed partial class Chat {
    async void UpdateClick(){
        if(writing||Busy||taking)return;
        var label=Get<TextBlock>("UpdateInfo");var button=Get<Button>("Update");
        bool done=false;
        writing=true;button.IsEnabled=false;CancelPrompt();
        try{
            label.Text="正在检查 GitHub 正式版本…";
            string tag=await Updater.Latest();
            if(Updater.Tag(tag)<=Updater.Current){label.Text="已经是最新版本了。";return;}
            if(pet.Quitting)return;
            label.Text="正在下载并验证 "+tag+"…";
            await Updater.Fetch(tag,true);
            done=true;label.Text=tag+" 更新完成。下次打开时生效，当前会话可以继续。";
        }catch(ApplicationException e){label.Text=e.Message;}
        catch(CryptographicException){label.Text="签名验证失败，已拒绝安装。";}
        catch(Exception){label.Text="更新未完成。请检查网络、安装目录或到 GitHub 手动更新。";}
        finally{writing=false;button.IsEnabled=!done;}
    }
}
}
