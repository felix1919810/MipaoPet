using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Reflection;
using System.Security.Cryptography;
using System.Collections.Generic;

// Only replace HTTP. All signature checks and archive handling run in the signed app.
public sealed class UpdateTestTransport : HttpMessageHandler {
    public string Root,Case;
    public List<string> Requests=new List<string>();
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
        string name=Path.GetFileName(request.RequestUri.AbsolutePath);
        if(request.RequestUri.Host!="gh-proxy.com"||request.Method!=HttpMethod.Get)throw new Exception("Wrong route");
        Requests.Add(name);
        var r=new HttpResponseMessage(HttpStatusCode.OK);
        if(Case=="error"||name=="Mipao-Setup.exe"&&(Case=="deny"||Case=="badZip")){
            r.StatusCode=HttpStatusCode.Forbidden;
        }else if(Case=="html"&&name=="Mipao-update.txt"){
            r.Content=new StringContent("<html>error</html>");
            r.Content.Headers.ContentType=new MediaTypeHeaderValue("text/html");
        }else if(Case=="timeout"&&name=="Mipao-Setup.exe"){
            throw new TaskCanceledException();
        }else{
            if(!new[]{"Mipao-update.txt","Mipao-zip.txt","Mipao-Setup.exe","Mipao-Windows.zip"}.Contains(name))throw new Exception("Unexpected URL");
            var data=File.ReadAllBytes(Path.Combine(Root,name));
            if(Case=="badExe"&&name=="Mipao-Setup.exe"||Case=="badZip"&&name=="Mipao-Windows.zip")data[512]^=1;
            if(Case=="badMeta"&&name=="Mipao-update.txt")data[data.Length-1]=(byte)(data[data.Length-1]==65?66:65);
            r.Content=new ByteArrayContent(data);
        }
        return Task.FromResult(r);
    }
    public static void Check(Assembly asm,string root,string mode){
        var handler=new UpdateTestTransport{Root=root,Case=mode};
        using(var client=new HttpClient(handler)){
            var method=asm.GetType("Mipao.Updater").GetMethod("Download",BindingFlags.Static|BindingFlags.NonPublic);
            var messages=new List<string>();
            var task=(Task)method.Invoke(null,new object[]{client,2,true,false,new Action<string>(messages.Add)});
            bool rejected=false;
            try{task.GetAwaiter().GetResult();}
            catch(CryptographicException){
                if(!mode.StartsWith("bad"))throw;
                rejected=true;
            }catch(ApplicationException ex){
                if(mode!="error"||!ex.Message.Contains("HTTP 403")||!ex.Message.Contains("gh-proxy.com")||!ex.Message.Contains("ZIP"))throw;
                rejected=true;
            }
            string trace=String.Join(",",handler.Requests);
            string expect="Mipao-update.txt";
            if(mode!="badMeta"){
                if(mode!="html"&&mode!="error")expect+=",Mipao-Setup.exe";
                if(mode!="direct"&&mode!="badExe"){
                    expect+=",Mipao-zip.txt";
                    if(mode!="error")expect+=",Mipao-Windows.zip";
                }
            }
            if(trace!=expect||rejected!=(mode=="error"||mode.StartsWith("bad")))throw new Exception(mode+" unexpected: "+trace);
            if(!rejected){
                var result=task.GetType().GetProperty("Result").GetValue(task,null);
                var bytes=(byte[])result.GetType().GetField("Bytes",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(result);
                if(!bytes.SequenceEqual(File.ReadAllBytes(Path.Combine(root,"Mipao-Setup.exe")))||!messages.Any(s=>s.Contains("%")))throw new Exception("installer/progress mismatch");
            }
            Console.WriteLine("PASS {0} : {1}",mode,trace);
        }
    }
}
