using System;
using System.Net.Http;
using System.Linq;
using System.IO;
using System.IO.Compression;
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
    internal const string Archive="Mipao-Windows.zip",ZipInfo="Mipao-zip.txt",Info="Mipao-update.txt";
    const int MaxPackage=32*1024*1024;
    internal static int ProxyPort(string input){
        string value=(input??"").Trim();
        if(value.Length==0)return 0;
        int port;
        if(!Regex.IsMatch(value,@"^[0-9]{1,5}$")||!Int32.TryParse(value,out port)||port<1||port>65535)
            throw new ApplicationException("请只填本机 HTTP 或混合代理端口（1–65535），留空跟随系统。");
        return port;
    }
    static HttpClient NewClient(int port=0){
        // The user can enable the Windows proxy after launching the pet.
        return new HttpClient(new HttpClientHandler{
            AllowAutoRedirect=false,UseCookies=false,UseProxy=true,Proxy=port==0?System.Net.WebRequest.GetSystemWebProxy():new System.Net.WebProxy("http://127.0.0.1:"+port),
            AutomaticDecompression=System.Net.DecompressionMethods.GZip|System.Net.DecompressionMethods.Deflate
        }){Timeout=TimeSpan.FromSeconds(155),MaxResponseContentBufferSize=MaxPackage};
    }
    internal sealed class TransferError:IOException{
        internal TransferError(string message):base(message){}
    }
    static bool Transport(Exception e){
        return e is HttpRequestException||e is OperationCanceledException||e is IOException||
            e is ObjectDisposedException||e is InvalidDataException||e is System.Net.WebException||
            e is System.Net.Sockets.SocketException||e is System.Security.Authentication.AuthenticationException||
            e is UriFormatException;
    }
    internal static string Reason(Exception e){
        if(e is TransferError)return e.Message;
        for(Exception p=e;p!=null;p=p.InnerException){
            var w=p as System.Net.WebException;
            if(w!=null){
                switch(w.Status){
                    case System.Net.WebExceptionStatus.NameResolutionFailure:return "DNS 解析失败";
                    case System.Net.WebExceptionStatus.ProxyNameResolutionFailure:return "代理地址无法解析";
                    case System.Net.WebExceptionStatus.SecureChannelFailure:
                    case System.Net.WebExceptionStatus.TrustFailure:return "TLS 或证书验证失败";
                    case System.Net.WebExceptionStatus.Timeout:return "请求超时";
                }
            }
            if(p is OperationCanceledException)return "请求超时";
            if(p is System.Security.Authentication.AuthenticationException)return "TLS 或证书验证失败";
            var socket=p as System.Net.Sockets.SocketException;
            if(socket!=null)return "网络连接失败（"+socket.SocketErrorCode+"）";
        }
        if(e is InvalidDataException||e is UriFormatException)return "文件格式、长度或跳转地址不符合要求";
        if(e is UnauthorizedAccessException)return "无法写入安装目录，请检查权限";
        if(e is IOException)return "文件读写失败（系统代码 "+(e.HResult&65535)+"）";
        return "连接失败，请检查系统代理或网络";
    }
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
        if(asset!=Package&&asset!=Package+".sig"&&asset!=Info&&asset!=ZipInfo&&asset!=Archive)throw new InvalidDataException();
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
    internal static async Task<byte[]> Get(HttpClient client,int route,string url,int max,Action<string> progress){
        var uri=new Uri(url);int seconds=max>1500000?90:10;
        using(var limit=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(seconds))){
            try{
                for(int i=0;i<6;i++){
                    using(var req=new HttpRequestMessage(HttpMethod.Get,uri)){
                        req.Headers.UserAgent.ParseAdd("MipaoPet/"+Current.ToString(3));
                        req.Headers.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue{NoCache=true};
                        using(var r=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,limit.Token).ConfigureAwait(false)){
                            int code=(int)r.StatusCode;
                            if(code==301||code==302||code==303||code==307||code==308){
                                uri=Redirect(route,uri,r.Headers.Location);continue;
                            }
                            if(code!=200)throw new TransferError("HTTP "+code);
                            if(r.Content.Headers.ContentType!=null&&String.Equals(r.Content.Headers.ContentType.MediaType,"text/html",StringComparison.OrdinalIgnoreCase))
                                throw new TransferError("HTTP 200 返回网页而非更新文件");
                            long? size=r.Content.Headers.ContentLength;
                            if(size>max)throw new InvalidDataException();
                            using(var input=await r.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using(var cancel=limit.Token.Register(()=>{try{input.Dispose();}catch{}}))
                            using(var output=new MemoryStream()){
                                var buf=new byte[32768];int n;long next=0;
                                while((n=await input.ReadAsync(buf,0,buf.Length,limit.Token).ConfigureAwait(false))>0){
                                    if(output.Length+n>max)throw new InvalidDataException();
                                    output.Write(buf,0,n);
                                    if(max==MaxPackage&&output.Length>=next){
                                        progress(size>0?(output.Length*100/size.Value)+"%":(output.Length/1024)+" KiB");
                                        next=output.Length+256*1024;
                                    }
                                }
                                limit.Token.ThrowIfCancellationRequested();
                                if(output.Length==0||size.HasValue&&output.Length!=size.Value)throw new TransferError("文件下载不完整");
                                return output.ToArray();
                            }
                        }
                    }
                }
                throw new TransferError("跳转次数过多");
            }catch(Exception ex){
                if(!Transport(ex))throw;
                throw new TransferError(uri.Host+" · "+(limit.IsCancellationRequested?seconds+" 秒超时":Reason(ex)));
            }
        }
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
    static async Task<string> Latest(HttpClient http){
        // Use GitHub's public latest-release location even on shared networks
        // where the anonymous REST quota has been exhausted.
        try{
            using(var request=new HttpRequestMessage(HttpMethod.Get,"https://github.com/"+Repo+"/releases/latest")){
                request.Headers.UserAgent.ParseAdd("MipaoPet/"+Current.ToString(3));
                request.Headers.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue{NoCache=true};
                using(var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(15)))
                using(var r=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false)){
                    int status=(int)r.StatusCode;
                    if(status==301||status==302||status==303||status==307||status==308)
                        return PublicTag(r.Headers.Location);
                }
            }
        }catch(HttpRequestException){}
        catch(TaskCanceledException){}

        return ReadRelease(Encoding.UTF8.GetString(await Get(http,1,"https://api.github.com/repos/"+Repo+"/releases/latest",1500000,s=>{}).ConfigureAwait(false)));
    }
    internal static void Verify(Stream content,string tag,byte[] sig){
        Tag(tag);
        if(sig.Length!=384||content.Length<1024||content.Length>32*1024*1024)throw new InvalidDataException();
        string hash;
        using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(content)).Replace("-","").ToLowerInvariant();
        VerifyDigest(tag,hash,sig);
    }
    static void VerifyDigest(string tag,string hash,byte[] sig,string artifact=Package){
        Tag(tag);
        if(sig.Length!=384||!Regex.IsMatch(hash,@"\A[a-f0-9]{64}\z"))throw new InvalidDataException();
        byte[] msg=Encoding.ASCII.GetBytes(Repo+"|"+tag+"|"+artifact+"|"+hash);
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("release-public.xml"))
        using(var reader=new StreamReader(s))
        using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
            rsa.PersistKeyInCsp=false;rsa.FromXmlString(reader.ReadToEnd());
            if(!rsa.VerifyData(msg,"SHA256",sig))throw new CryptographicException("发布签名不一致");
        }
    }
    // FileVersionInfo can return the running image's version after a rename.
    // Inspect the manifest on disk without loading the assembly for execution.
    static Version DiskVersion(string file){
        try{return AssemblyName.GetAssemblyName(file).Version;}
        catch(BadImageFormatException){throw new ApplicationException("无法读取磁盘上的米泡版本。请退出后运行官方安装包覆盖安装。");}
    }
    internal static void CheckFile(string file,string tag,byte[] signature){
        if((File.GetAttributes(file)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)throw new IOException();
        using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
            Verify(locked,tag,signature);
            var disk=DiskVersion(file);
            if(disk!=Tag(tag))throw new ApplicationException("安装包版本 "+disk+" 与签名版本 "+tag+" 不一致，已停止更新。");
        }
    }
    internal sealed class Candidate {
        internal int Route;
        internal string Tag,ArchiveHash;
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
    // ASCII: tag | exe hash | exe signature | archive hash | archive signature.
    internal static Candidate ZipDescriptor(byte[] raw){
        if(raw==null||raw.Length>1536)throw new InvalidDataException();
        var parts=Encoding.ASCII.GetString(raw).Split('|');
        if(parts.Length!=5||parts[4].Length!=512)throw new InvalidDataException();
        var item=Descriptor(Encoding.ASCII.GetBytes(String.Join("|",parts,0,3)));
        byte[] sig;
        try{sig=Convert.FromBase64String(parts[4]);}catch(FormatException){throw new InvalidDataException();}
        VerifyDigest(item.Tag,parts[3],sig,Archive);
        item.ArchiveHash=parts[3];
        return item;
    }
    internal static byte[] Unpack(Candidate item,byte[] zip){
        if(zip==null||zip.Length>MaxPackage)throw new InvalidDataException();
        using(var sha=SHA256.Create()){
            string hash=BitConverter.ToString(sha.ComputeHash(zip)).Replace("-","").ToLowerInvariant();
            if(hash!=item.ArchiveHash)throw new CryptographicException("压缩包摘要不匹配");
        }
        return VerifiedExe(item,zip);
    }
    internal static Candidate LocalZip(string file){
        if(!String.Equals(Path.GetExtension(file),".zip",StringComparison.OrdinalIgnoreCase)||
           (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
        byte[] bytes;
        using(var input=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(input.Length<1024||input.Length>MaxPackage)throw new InvalidDataException();
            int expected=(int)input.Length;
            using(var reader=new BinaryReader(input))bytes=reader.ReadBytes(expected);
            if(bytes.Length!=expected)throw new InvalidDataException();
        }
        Candidate item;
        using(var archive=new ZipArchive(new MemoryStream(bytes,false),ZipArchiveMode.Read)){
            var list=archive.Entries.Where(e=>e.FullName==Info).ToList();
            if(list.Count!=1||list[0].Length>1024)throw new InvalidDataException();
            using(var reader=new BinaryReader(list[0].Open())){
                var descriptor=reader.ReadBytes(1025);
                if(descriptor.Length!=list[0].Length)throw new InvalidDataException();
                item=Descriptor(descriptor);
            }
        }
        item.Bytes=VerifiedExe(item,bytes);
        return item;
    }
    static byte[] VerifiedExe(Candidate item,byte[] zip){
        using(var archive=new ZipArchive(new MemoryStream(zip,false),ZipArchiveMode.Read)){
            // Never extract arbitrary entries or paths. Read just the exact root-level package.
            var entries=archive.Entries.Where(x=>x.FullName==Package).ToList();
            if(entries.Count!=1||entries[0].Length<1024||entries[0].Length>MaxPackage)throw new InvalidDataException();
            var exe=new byte[(int)entries[0].Length];
            using(var s=entries[0].Open()){
                int at=0;
                while(at<exe.Length){
                    int n=s.Read(exe,at,exe.Length-at);
                    if(n<=0)throw new InvalidDataException();
                    at+=n;
                }
                if(s.ReadByte()!=-1)throw new InvalidDataException();
            }
            using(var stream=new MemoryStream(exe,false))Verify(stream,item.Tag,item.Signature);
            return exe;
        }
    }
    internal static async Task<Candidate> TryRoutes(int selected,Func<int,Task<Candidate>> fetch){
        var failed=new List<string>();
        foreach(int route in Order(selected)){
            try{return await fetch(route).ConfigureAwait(false);}
            catch(CryptographicException){throw;}
            catch(Exception e){
                if(!Transport(e)&&!(e is ApplicationException))throw;
                failed.Add(Names[route]+"："+Reason(e));
            }
        }
        throw new ApplicationException(String.Join("\n",failed)+"\n可换线路或使用浏览器下载。");
    }
    internal static async Task<Candidate> Obtain(int selected,bool probe,Action<string> progress,int port=0){
        using(var client=NewClient(port)){
            return await Download(client,selected,probe,false,progress).ConfigureAwait(false);
        }
    }
    internal static Task<Candidate> Download(HttpClient client,int selected,bool probe,bool zipOnly,Action<string> progress){
        string pinned=null;
        return TryRoutes(selected,async route=>{
            string name=Names[route];
            var failed=new List<string>();
            // All fallback ends before Install. Never retry a signature failure or a disk mutation.
            foreach(int path in (zipOnly?new[]{1}:new[]{0,1})){
                bool zip=path==1;
                string stage=zip?"ZIP 清单":"版本清单";
                try{
                    progress(name+" · 检查"+stage+"…");
                    Candidate item=null;
                    if(!zip&&route==1){
                        // One signed endpoint, rather than an HTML redirect, API and separate signature.
                        try{
                            item=Descriptor(await Get(client,route,Url(route,pinned,Info),1024,s=>{}).ConfigureAwait(false));
                        }catch(TransferError ex){
                            if(ex.Message!="HTTP 404")throw;
                        }
                        if(item==null)item=new Candidate{Tag=await Latest(client).ConfigureAwait(false)};
                    }else{
                        string meta=Url(route,pinned,zip?ZipInfo:Info);
                        var raw=await Get(client,route,meta,zip?1536:1024,s=>{}).ConfigureAwait(false);
                        item=zip?ZipDescriptor(raw):Descriptor(raw);
                    }
                    item.Route=route;
                    Version version=Tag(item.Tag);
                    if(pinned!=null&&pinned!=item.Tag)throw new TransferError("线路版本不一致");
                    if(version<Current)throw new TransferError("返回旧版本 "+item.Tag);
                    if(!probe&&version==Current)return item;
                    pinned=item.Tag;
                    if(item.Signature==null){
                        stage="签名";progress(name+" · 读取 "+pinned+" 签名…");
                        item.Signature=await Get(client,route,Url(route,pinned,Package+".sig"),384,s=>{}).ConfigureAwait(false);
                        if(item.Signature.Length!=384)throw new InvalidDataException();
                    }
                    stage=zip?"ZIP 下载":"EXE 下载";
                    string title=name+" · "+pinned+" "+stage;
                    progress(title+"…");
                    var bytes=await Get(client,route,Url(route,pinned,zip?Archive:Package),MaxPackage,s=>progress(title+" "+s)).ConfigureAwait(false);
                    stage=zip?"ZIP 及安装包验签":"安装包验签";progress(name+" · "+stage+"…");
                    if(zip)item.Bytes=Unpack(item,bytes);
                    else{
                        using(var data=new MemoryStream(bytes,false))Verify(data,pinned,item.Signature);
                        item.Bytes=bytes;
                    }
                    return item;
                }catch(CryptographicException e){
                    throw new CryptographicException(name+" · "+stage+"失败",e);
                }catch(Exception e){
                    if(!Transport(e))throw;
                    failed.Add(stage+"："+Reason(e));
                }
            }
            throw new TransferError(String.Join("；",failed));
        });
    }
    // Installation is never retried by the network fallback loop.
    internal static string InstallIssue(){
        string current=Home.FileAt("Mipao.exe");
        if(!String.Equals(Assembly.GetExecutingAssembly().Location,current,StringComparison.OrdinalIgnoreCase))
            return "当前不是已安装的桌宠，请运行安装包后从桌面快捷方式打开。";
        if(File.Exists(current)&&DiskVersion(current)>Current)
            return "磁盘上已有新版，请从托盘退出米泡再重新打开。";
        return null;
    }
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
        if(Tag(tag)<=DiskVersion(current))throw new ApplicationException("磁盘上已有相同或更新的版本。请从托盘退出米泡再打开。");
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
    internal static async Task Probe(int route,bool zipOnly){
        Candidate item;
        using(var client=NewClient())item=await Download(client,route,true,zipOnly,s=>{}).ConfigureAwait(false);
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
        Click("Update",()=>UpdateClick(false));
        Click("CheckRoute",()=>UpdateClick(true));
        Click("ImportZip",ImportZip);
        Click("WebUpdate",()=>{
            if(writing)return;
            int route=box.SelectedIndex==0?1:box.SelectedIndex;
            try{
                string url=Updater.Url(route,null,Updater.Archive);
                using(var p=Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}
                label.Text="下载后点「导入 ZIP」，选原压缩包即可验签更新，无需解压或卸载。";
            }catch{label.Text="无法打开默认浏览器，请从项目发布页手动下载。";}
        });
    }
    async void ImportZip(){
        if(writing||Busy||taking)return;
        var label=Get<TextBlock>("UpdateInfo");
        var picker=new Microsoft.Win32.OpenFileDialog{Title="选择米泡官方更新包",Filter="米泡更新包 (*.zip)|*.zip",CheckFileExists=true};
        if(picker.ShowDialog(this)!=true)return;
        var file=picker.FileName;
        bool installing=false;writing=true;
        try{
            var issue=Updater.InstallIssue();
            if(issue!=null){label.Text=issue;return;}
            label.Text="离线核验安装包签名…";
            var item=await Task.Run(()=>Updater.LocalZip(file));
            if(pet.Quitting)return;
            if(Updater.Tag(item.Tag)<=Updater.Current){label.Text="所选版本 "+item.Tag+" 不比当前版本新，未安装。";return;}
            if(System.Windows.MessageBox.Show(this,"已验证米泡 "+item.Tag+" 安装包签名。更新并保留旧版备份？","离线更新",System.Windows.MessageBoxButton.YesNo)!=System.Windows.MessageBoxResult.Yes){label.Text="已取消，未安装。";return;}
            installing=true;Updater.Install(item);
            label.Text=item.Tag+" 已安装。请从托盘退出再打开。";
        }catch(CryptographicException){label.Text="签名不符，未使用此包。请从官方重新下载。";}
        catch(ApplicationException e){label.Text=e.Message;}
        catch(InvalidDataException){label.Text=installing?"安装包内容无效，请重新下载官方安装包。":"请选 v1.6.0 或更高版本的原始 ZIP，不能使用旧包或源码 ZIP。";}
        catch(Exception e){label.Text=(installing?"安装失败：":"导入失败：")+Updater.Reason(e);}
        finally{writing=false;}
    }
    async void UpdateClick(bool test){
        if(writing||Busy||taking)return;
        var label=Get<TextBlock>("UpdateInfo");var button=Get<Button>("Update");
        var box=Get<ComboBox>("UpdateRoute");
        int selected=box.SelectedIndex;
        var watch=Stopwatch.StartNew();
        bool done=false,installing=false;
        writing=true;box.IsEnabled=button.IsEnabled=false;CancelPrompt();
        Get<Button>("CheckRoute").IsEnabled=Get<Button>("WebUpdate").IsEnabled=false;
        try{
            var issue=Updater.InstallIssue();
            if(!test&&issue!=null){label.Text=issue;return;}
            int port=Updater.ProxyPort(Get<TextBox>("ProxyPort").Text);
            label.Text=port==0?"正在读取 Windows 系统代理设置…":"正在使用本机代理端口 "+port+"…";
            var item=await Task.Run(()=>Updater.Obtain(selected,test,s=>{
                Dispatcher.BeginInvoke(new Action(()=>{if(writing&&!pet.Quitting&&watch.IsRunning)label.Text=s;}));
            },port));
            watch.Stop();
            if(pet.Quitting)return;
            string via=Updater.Names[item.Route];
            if(test){
                label.Text=via+" · "+item.Tag+(item.ArchiveHash==null?" EXE":" ZIP")+" 下载及验签通过（"+
                    watch.Elapsed.TotalSeconds.ToString("F1")+" 秒），未安装。"+issue;return;
            }
            if(item.Bytes==null){label.Text=via+" · 当前已是该线路最新版本。";return;}
            installing=true;
            label.Text="下载及验签通过，正在安装…";
            Updater.Install(item);
            done=true;label.Text=via+" · "+item.Tag+" 已安装。托盘退出再打开生效。";
        }catch(ApplicationException e){label.Text=e.Message+(installing?"":"\n也可在另一台设备下载官方 ZIP，传到此电脑后点击「导入 ZIP」。");}
        catch(CryptographicException e){label.Text=(installing?"安装文件签名不匹配":e.Message)+"。已停止更新，请勿运行可疑文件。";}
        catch(Exception e){label.Text=(installing?"安装阶段：":"检查阶段：")+Updater.Reason(e)+(installing?"。请退出米泡后手动覆盖安装。":"");}
        finally{
            watch.Stop();writing=false;box.IsEnabled=button.IsEnabled=!done;
            Get<Button>("CheckRoute").IsEnabled=Get<Button>("WebUpdate").IsEnabled=true;
        }
    }
}
}
