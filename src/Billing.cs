using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Mipao {
// Published deepseek-flash CNY tariff: https://api-docs.deepseek.com/zh-cn/quick_start/pricing/
// Holidays: https://www.gov.cn/zhengce/content/202611/content_7085101.htm
internal sealed class Tariff {
    internal readonly bool Peak,KnownCalendar;
    internal readonly decimal Hit,Miss,Output;
    internal readonly string Name;
    internal static DateTime Beijing(DateTimeOffset time){return time.ToOffset(TimeSpan.FromHours(8)).DateTime;}
    internal Tariff(DateTime bj){
        int d=bj.Month*100+bj.Day;
        KnownCalendar=bj.Year==2027||bj.Year==2026;
        bool holiday=bj.Year==2027?
            d<=103||d>=205&&d<=213||d>=403&&d<=405||d>=501&&d<=505||d==609||d==915||d>=1001&&d<=1007:
            bj.Year==2026&&(d<=103||d>=215&&d<=223||d>=404&&d<=406||d>=501&&d<=505||d>=619&&d<=621||d>=925&&d<=927||d>=1001&&d<=1007);
        Peak=!holiday&&bj.DayOfWeek!=DayOfWeek.Saturday&&bj.DayOfWeek!=DayOfWeek.Sunday&&
             (bj.Hour>=9&&bj.Hour<12||bj.Hour>=14&&bj.Hour<18);
        Name=(KnownCalendar?"":"预计")+(Peak?"高峰":"低谷");
        Hit=Peak?.04m:.02m;Miss=Peak?2m:1m;Output=Peak?8m:4m;
    }
    internal decimal Charge(long hit,long miss,long output){return (hit*Hit+miss*Miss+output*Output)/1000000m;}
}
internal sealed class UsageTotals {
    public long Calls,Missing,Tokens;
    public decimal Total,Last,Today,Month;
    public string Since="",Date="",LastRate="";
    public void Add(DateTime bj,long tokens,decimal price,string rate){
        string day=bj.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        if(Since==""||String.CompareOrdinal(day,Since)<0)Since=day;
        if(String.CompareOrdinal(day,Date)>0){
            if(Date==""||day.Substring(0,7)!=Date.Substring(0,7))Month=0;
            Today=0;Date=day;
        }
        if(Date==day)Today+=price;
        if(Date.Substring(0,7)==day.Substring(0,7))Month+=price;
        Last=price;Total+=price;Calls++;Tokens+=tokens;LastRate=rate;
    }
}
internal sealed class UsageBook {
    internal static UsageBook Active;
    readonly string file;
    Dictionary<string,UsageTotals> rows=new Dictionary<string,UsageTotals>();
    internal bool Unreadable,Unsaved;
    internal UsageBook(string path){
        file=path;
        try{
            if(!File.Exists(file))return;
            var info=new FileInfo(file);
            if(info.Length>4194304||(info.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
            var json=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,UsageTotals>>(Encoding.UTF8.GetString(json));
            foreach(var v in data.Values){
                DateTime validated;
                if(v==null||v.Total<0||v.Calls<0||v.Missing<0||v.Tokens<0||
                   v.Date!=""&&!DateTime.TryParseExact(v.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out validated))
                    throw new InvalidDataException();
            }
            rows=data;
        }catch{Unreadable=true;}
    }
    // Only a local, protected grouping ID. No prompts, credentials or balances on disk.
    internal static string Group(string key){
        using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes("Mipao usage:"+key)));
    }
    internal UsageTotals Get(string id){
        UsageTotals row;
        return id!=null&&rows.TryGetValue(id,out row)?row:new UsageTotals();
    }
    void Save(){
        if(Unreadable)return;
        var dir=Directory.CreateDirectory(Path.GetDirectoryName(file));
        if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            byte[] bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(rows));
            File.WriteAllBytes(tmp,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
            if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static long Num(object x){
        if(!(x is int||x is long)||Convert.ToInt64(x)<0)throw new InvalidDataException();
        return Convert.ToInt64(x);
    }
    // All app requests run on the UI dispatcher. Account before parsing the
    // assistant message: even truncated or empty replies and retries can cost money.
    internal void Record(string id,string envelope,DateTimeOffset received){
        var row=Get(id);rows[id]=row;
        try{
            var root=(Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(envelope);
            var u=(Dictionary<string,object>)root["usage"];
            object value;
            if(root.TryGetValue("model",out value)&&
                !System.Text.RegularExpressions.Regex.IsMatch(value as string??"",@"^deepseek-(?:v4(?:\.1)?-)?flash(?:-|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                throw new InvalidDataException();
            long input=Num(u["prompt_tokens"]),output=Num(u["completion_tokens"]);
            if(input>2000000||output>2000000)throw new InvalidDataException();
            long hit;
            if(u.TryGetValue("prompt_cache_hit_tokens",out value))hit=Num(value);
            else if(u.TryGetValue("prompt_cache_miss_tokens",out value))hit=input-Num(value);
            else hit=Num(((Dictionary<string,object>)u["prompt_tokens_details"])["cached_tokens"]);
            if(hit<0||hit>input||u.TryGetValue("prompt_cache_miss_tokens",out value)&&Num(value)!=input-hit||
               u.TryGetValue("total_tokens",out value)&&Num(value)!=input+output)throw new InvalidDataException();
            var time=root.TryGetValue("created",out value)?DateTimeOffset.FromUnixTimeSeconds(Num(value)):received;
            var bj=Tariff.Beijing(time);
            var rate=new Tariff(bj);
            row.Add(bj,input+output,rate.Charge(hit,input-hit,output),rate.Name);
        }catch{row.Missing++;}
        try{Save();Unsaved=Unreadable;}catch{Unsaved=true;}
    }
    internal async Task<string> Meter(string id,Func<Task<string>> request){
        var response=await request();
        Record(id,response,DateTimeOffset.UtcNow);
        return response;
    }
}
internal static class AccountBalance {
    static string Amount(object x){
        decimal v;
        if(!decimal.TryParse(x as string,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,out v))throw new InvalidDataException();
        return v.ToString("0.00########",CultureInfo.InvariantCulture);
    }
    internal static string Read(string json){
        var root=(Dictionary<string,object>)new JavaScriptSerializer{MaxJsonLength=65536}.DeserializeObject(json);
        var lines=new List<string>();
        foreach(Dictionary<string,object> item in (object[])root["balance_infos"]){
            string currency=(string)item["currency"];
            if(currency!="CNY"&&currency!="USD")throw new InvalidDataException();
            lines.Add(currency+"  "+Amount(item["total_balance"])+"\n充值 "+Amount(item["topped_up_balance"])+"   ·   赠送 "+Amount(item["granted_balance"]));
        }
        if(lines.Count==0)throw new InvalidDataException();
        return ((bool)root["is_available"]?"":"账户当前不可用\n")+string.Join("\n",lines);
    }
    internal static async Task<string> Query(HttpClient client,string key,CancellationToken token){
        if(!Home.Valid(key))throw new ApplicationException("请先在「连接」保存密钥。");
        using(var req=new HttpRequestMessage(HttpMethod.Get,"https://api.deepseek.com/user/balance")){
            req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
            using(var response=await client.SendAsync(req,token)){
                int status=(int)response.StatusCode;
                if(!response.IsSuccessStatusCode)throw new ApplicationException(status==401?"密钥未通过验证，请检查「连接」。":
                    status==429?"查询频繁，请稍后刷新。":"余额查询失败（HTTP "+status+"）。");
                return Read(await response.Content.ReadAsStringAsync());
            }
        }
    }
}
internal sealed partial class Chat {
    readonly DispatcherTimer billClock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
    CancellationTokenSource balanceRequest;
    string billGroup;
    static string Money(decimal n){return "¥"+n.ToString("0.00######",CultureInfo.InvariantCulture);}
    void BillingControls(){
        Click("UsageQuick",()=>{Settings(true);Page("Usage");});
        Click("PriceSource",()=>{
            try{
                using(var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "https://api-docs.deepseek.com/zh-cn/quick_start/pricing/"){UseShellExecute=true})){}
            }catch{MessageBox.Show(this,"无法打开浏览器，请前往 DeepSeek 官方文档查看模型与价格。");}
        });
        Click("RefreshBalance",RefreshBalance);
        billClock.Tick+=delegate{DrawUsage();};
        IsVisibleChanged+=delegate{if(IsVisible){DrawUsage();billClock.Start();}else billClock.Stop();};
        Get<StackPanel>("PageUsage").IsVisibleChanged+=delegate{
            if(Get<StackPanel>("PageUsage").IsVisible)RefreshBalance();else CloseBalance();
        };
    }
    void CloseBalance(){
        var request=balanceRequest;balanceRequest=null;
        if(request!=null)request.Cancel();
        billGroup=null;
        Get<TextBlock>("BalanceValue").Text="—";
        Get<TextBlock>("BalanceStamp").Text="";
        Get<Button>("RefreshBalance").IsEnabled=true;
    }
    void DrawUsage(){
        bool onPage=Get<StackPanel>("PageUsage").IsVisible;
        if(!onPage&&mode!=1)return;
        var now=Tariff.Beijing(DateTimeOffset.UtcNow);
        var rate=new Tariff(now);
        var quick=Get<Button>("UsageQuick");
        quick.Content=rate.Name+" · 用量";
        quick.Background=ColorOf(rate.Peak?"#FFF1D3":"#DCFAF0");
        quick.Foreground=ColorOf(rate.Peak?"#894A0B":"#12695C");
        if(!onPage)return;
        var book=UsageBook.Active;
        DrawPrice(now,rate);
        var row=book==null?new UsageTotals():book.Get(billGroup);
        DrawTotals(row,now,billGroup!=null,book!=null&&book.Unreadable,book!=null&&book.Unsaved);
    }
    void DrawPrice(DateTime now,Tariff rate){
        var badge=Get<TextBlock>("RateName");
        badge.Text=rate.Name+(rate.Peak?" · 标准价":" · 半价");
        badge.Foreground=ColorOf(rate.Peak?"#984D10":"#12695C");
        Get<Border>("RateBadge").Background=ColorOf(rate.Peak?"#FFF1D3":"#DCFAF0");
        Get<TextBlock>("RateTime").Text="北京时间 "+now.ToString("MM-dd HH:mm",CultureInfo.InvariantCulture);
        Get<TextBlock>("RatePrices").Text="命中 "+Money(rate.Hit)+"   ·   未命中 "+Money(rate.Miss)+"   ·   输出 "+Money(rate.Output);
        Get<TextBlock>("RateRules").Text="周一至周五 09:00–12:00、14:00–18:00 为高峰，周末和节假日为低谷。"+
            (rate.KnownCalendar?"":"本年度节假日尚未收录，按普通周推算。");
    }
    void DrawTotals(UsageTotals row,DateTime now,bool hasKey,bool unreadable,bool unsaved){
        var date=now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        Get<TextBlock>("UsageTotal").Text=!hasKey||unreadable?"—":Money(row.Total);
        Get<TextBlock>("UsageDaily").Text=!hasKey?"请先在「连接」配置 API Key。":unreadable?"本地统计无法读取，已保留原文件。":
            "今日 "+Money(row.Date==date?row.Today:0)+"   ·   本月 "+Money(row.Date.StartsWith(date.Substring(0,7))?row.Month:0);
        Get<TextBlock>("UsageDetail").Text=!hasKey||unreadable?"":(row.Calls==0?"还没有收到可计费的用量数据。":
            "上次 "+Money(row.Last)+"（"+row.LastRate+"）\n自 "+row.Since+" 起  ·  "+row.Calls+" 次  ·  "+row.Tokens.ToString("N0")+" tokens")+
            (row.Missing>0?"\n有 "+row.Missing+" 次用量不完整，未计入。":"")+(unsaved?"\n统计暂未保存到磁盘。":"");
    }
    async void RefreshBalance(){
        if(balanceRequest!=null||!Get<StackPanel>("PageUsage").IsVisible)return;
        var key=Home.Key();
        billGroup=Home.Valid(key)?UsageBook.Group(key):null;
        DrawUsage();
        var line=Get<TextBlock>("BalanceValue");var stamp=Get<TextBlock>("BalanceStamp");
        stamp.Text="";
        if(billGroup==null){line.Text="未配置密钥";return;}
        var source=balanceRequest=new CancellationTokenSource(TimeSpan.FromSeconds(12));
        Get<Button>("RefreshBalance").IsEnabled=false;line.Text="查询中…";
        try{
            var text=await AccountBalance.Query(Brain.Api,key,source.Token);
            if(source!=balanceRequest||pet.Quitting)return;
            if(key!=Home.Key()){CloseBalance();DrawUsage();return;}
            line.Text=text;
            stamp.Text="余额更新于 "+Tariff.Beijing(DateTimeOffset.UtcNow).ToString("MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"（北京）";
        }catch(Exception ex){
            if(source==balanceRequest&&!pet.Quitting)line.Text=ex is ApplicationException?ex.Message:
                ex is OperationCanceledException?"查询超时，请刷新。":ex is HttpRequestException?"网络连接失败，请刷新。":"余额格式异常，请稍后重试。";
        }finally{
            if(source==balanceRequest){balanceRequest=null;Get<Button>("RefreshBalance").IsEnabled=true;}
            source.Dispose();
        }
    }
}
}
