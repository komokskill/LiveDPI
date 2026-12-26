using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace LiveDPI {
static class Files {
    public static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
#if CHECK
    public static readonly string Data=Path.Combine(Path.GetTempPath(),"LiveDPI-check-"+Guid.NewGuid().ToString("N"));
#else
    public static readonly string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LiveDPI3");
#endif
    public static string Private(string name){return Path.Combine(Device.User,name);}
    public static string Load(string name){return Device.Decode(Private(name),name,false);}
    public static string PathOf(string path){return Path.Combine(Root,path);}
    public static string Local(string path){return Path.Combine(Data,path);}
    public static string Json(object o){return new JavaScriptSerializer().Serialize(o);}
    public static T Parse<T>(string text){return new JavaScriptSerializer().Deserialize<T>(text);}
    public static void Atomic(string path,byte[] content){
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllBytes(temp,content);
        if(File.Exists(path)) File.Replace(temp,path,null);
        else File.Move(temp,path);
    }
    public static void Save(string name,string text){
        Device.Write(Private(name),name,text,false);
    }
    public static string Read(string path){
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser));
    }
    public static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
}

// Keep children in a job so a crash cannot leave a tunnel or packet filter running.
sealed class Child:IDisposable {
    [DllImport("kernel32.dll")] static extern IntPtr CreateJobObject(IntPtr a,string n);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job,int c,IntPtr data,uint size);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    IntPtr job;
    Process p;
    public volatile string Last="";
    public bool Alive {get{return p!=null && !p.HasExited;}}
    public Child(string file,string args,string input=null,bool diagnostics=false){
        var path=Files.PathOf(file);
        Files.Require(File.Exists(path),"Файл не найден: "+Path.GetFileName(path));
        var info=new ProcessStartInfo(path,args){WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=false,
            RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true,CreateNoWindow=true};
        job=CreateJobObject(IntPtr.Zero,null);
        try {
            // JOBOBJECT_EXTENDED_LIMIT_INFORMATION (x64), JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            IntPtr mem=Marshal.AllocHGlobal(144);
            try {
                Marshal.Copy(new byte[144],0,mem,144);
                Marshal.WriteInt32(mem,16,0x2000);
                Files.Require(job!=IntPtr.Zero && SetInformationJobObject(job,9,mem,144),"Не удалось создать группу процессов.");
            } finally {Marshal.FreeHGlobal(mem);}
            p=Process.Start(info);
            Files.Require(AssignProcessToJobObject(job,p.Handle)||p.HasExited,"Не удалось взять процесс под контроль.");
            DataReceivedEventHandler consume=(s,e)=>{
                if(diagnostics && !String.IsNullOrWhiteSpace(e.Data)) Last=e.Data.Substring(0,Math.Min(190,e.Data.Length));
            };
            p.ErrorDataReceived+=consume;p.OutputDataReceived+=consume;
            p.BeginErrorReadLine();p.BeginOutputReadLine();
            if(input!=null){
                var b=Encoding.UTF8.GetBytes(input+"\n");
                p.StandardInput.BaseStream.Write(b,0,b.Length);
                Array.Clear(b,0,b.Length);
            }
            p.StandardInput.Close();
        } catch {Dispose();throw;}
    }
    public int Wait(int ms){
        if(!p.WaitForExit(ms))return -1;
        p.WaitForExit();return p.ExitCode;
    }
    public void Dispose(){
        if(job!=IntPtr.Zero){CloseHandle(job);job=IntPtr.Zero;}
        if(p!=null){
            try {if(!p.WaitForExit(600)){p.Kill();p.WaitForExit(1500);}}catch{}
            p.Dispose();p=null;
        }
    }
}

class Settings {
    public int profile=0,country=0,core=0;
    public bool motion=true;
    public int theme=0,port=1443,background=1,stars=142,starSize=100,speed=100,waves=12,amplitude=60,waveSize=12,globe=100;
    public bool fast=false;
    public List<Resolver> resolvers=new List<Resolver>();
    public List<string> apps=new List<string>();
    public void Save(){Files.Save("settings.bin",Files.Json(this));}
    public void Visual(int[] v){
        int[] low={0,20,40,10,2,10,5,55},high={3,260,220,220,32,140,35,155};
        Files.Require(v!=null && v.Length==low.Length && v.Select((x,i)=>x>=low[i]&&x<=high[i]).All(x=>x),"Проверьте параметры фона.");
        background=v[0];stars=v[1];starSize=v[2];speed=v[3];waves=v[4];amplitude=v[5];waveSize=v[6];globe=v[7];
    }
    public static Settings Load(){
        try{
            var s=Files.Parse<Settings>(Files.Load("settings.bin"));
            if(s.profile>=0 && s.profile<30 && s.country>=0 && s.country<Profiles.Count && s.theme>=0 && s.theme<4 && s.core>=0 && s.core<2 && s.apps!=null)return s;
        }catch{}
        return new Settings();
    }
}

sealed class Dpi:IDisposable {
    public static readonly string[] Paths=Directory.GetFiles(Files.PathOf("dpi"),"general *.bat").OrderBy(x=>x).ToArray();
    public static readonly string[] Names=Paths.Select(x=>Path.GetFileNameWithoutExtension(x).Substring(8)).ToArray();
    Child engine;
    public bool Active {get{return engine!=null;}} public string LastError {get{return engine==null?"":engine.Last;}}
    public bool Alive {get{return Active && engine.Alive;}}
    public static string Args(int i){
        Files.Require(Paths.Length==30 && i>=0 && i<Paths.Length,"Проверьте комплект из 30 профилей в папке dpi.");
        var bat=File.ReadAllText(Paths[i]);
        var m=Regex.Match(bat,@"(?im)^start\s+""[^""]*""\s+/min\s+""%BIN%winws2\.exe""\s+");
        Files.Require(m.Success,"В профиле нет команды winws2.");
        // Expand only known macros. Never interpret batch commands in cmd.exe.
        var args=Regex.Replace(bat.Substring(m.Index+m.Length),@"\^\s*\r?\n"," ").Trim()
            .Replace("%LISTS%",@"..\lists\").Replace("%LUA%",@"..\lua\").Replace("%BIN%",@".\")
            .Replace("%GameFilterTCP%","12").Replace("%GameFilterUDP%","12")
            .Replace("%YoutubeWSOptions%",@"--wf-tcp-empty=1 --ipcache-hostname=1 --lua-init=@""..\lua\wssize-compensate.lua"" --lua-init=@""..\lua\wssize-retry.lua""")
            .Replace("%YoutubeWSProfile%","--name=GooglevideoWS --filter-tcp=443 --hostlist-domains=googlevideo.com --payload=all --in-range=-s1 --lua-desync=wssize_first_retry --lua-desync=wssize_compensate --in-range=x --lua-desync=wssize:wsize=1:scale=1 --payload=tls_client_hello --lua-desync=multidisorder:pos=1,midsld-1:ip_id=zero --new");
        Files.Require(!Regex.IsMatch(args,@"[%\r\n]") && args.Contains("--filter-"),"Неизвестный формат профиля.");
        foreach(Match f in Regex.Matches(args,@"\.\.\\(?:lists|lua)\\[^""\s]+"))
            Files.Require(File.Exists(Files.PathOf(@"dpi\bin\"+f.Value)),"Нет файла "+f.Value);
        return args;
    }
    public async Task Start(int index,CancellationToken cancel){
        Dispose();
        Files.Require(Process.GetProcessesByName("winws").Length+Process.GetProcessesByName("winws2").Length==0,
            "Уже запущен другой winws. Остановите его перед запуском.");
        engine=new Child(@"dpi\bin\winws2.exe",Args(index),null,true);
        try{
            await Task.Delay(1050,cancel);
            Check();
        }catch{Dispose();throw;}
    }
    public void Check(){
        if(!Alive)throw new InvalidOperationException("winws2 остановился. "+(engine==null?"":engine.Last));
    }
    public void Dispose(){if(engine!=null)engine.Dispose();engine=null;}
    public static string[][] Tests={
        new[]{"YouTube","https://www.youtube.com/generate_204"},
        new[]{"Discord","https://discord.com/api/v10/gateway"},
        new[]{"Cloudflare","https://www.cloudflare.com/cdn-cgi/trace"},
        new[]{"Twitch","https://www.twitch.tv/"},
        new[]{"Steam","https://store.steampowered.com/"},
        new[]{"X","https://x.com/"}
    };
    public static async Task<int> TcpPing(string url,CancellationToken token){
        try{
            var uri=new Uri(url);
            var dns=Dns.GetHostAddressesAsync(uri.Host);
            var timeout=Task.Delay(5000,token);
            if(await Task.WhenAny(dns,timeout)!=dns){token.ThrowIfCancellationRequested();return -1;}
            var ips=await dns;
            var ip=ips.FirstOrDefault(a=>a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork)??ips.First();
            using(var tcp=new System.Net.Sockets.TcpClient(ip.AddressFamily)){
                var timer=Stopwatch.StartNew();
                var connect=tcp.ConnectAsync(ip,uri.Port);
                if(await Task.WhenAny(connect,timeout)!=connect){token.ThrowIfCancellationRequested();return -1;}
                await connect;
                return Math.Max(1,(int)Math.Round(timer.Elapsed.TotalMilliseconds));
            }
        }catch{token.ThrowIfCancellationRequested();return -1;}
    }
    public static async Task<int> Probe(string url,CancellationToken token){
        using(var client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false})){
            client.Timeout=TimeSpan.FromSeconds(5);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) LiveDPI/3.1");
            var watch=Stopwatch.StartNew();
            try{
                using(var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token)){
                    return (int)response.StatusCode>=200 && (int)response.StatusCode<400 ? Math.Max(1,(int)watch.ElapsedMilliseconds) : -1;
                }
            }catch{token.ThrowIfCancellationRequested();return -1;}
        }
    }
}
}

