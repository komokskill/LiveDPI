using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Net;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

[assembly:AssemblyTitle("LiveDPI")]
[assembly:AssemblyVersion("3.2.0.0")]

namespace LiveDPI {
class Program {
    [STAThread] static int Main(string[] args){
        try {
            Directory.CreateDirectory(Files.Data);
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
#if CHECK
            if(args.Length==0){Checks.Run();return 0;}
            Device.Initialize();
            const string appLock=@"Local\LiveDPI-Test";
#else
            const string appLock=@"Local\LiveDPI-v3";
#endif
            using(var mutex=new Mutex(false,appLock)){
                try{if(!mutex.WaitOne(0)){MessageBox.Show("LiveDPI уже открыт.");return 0;}}catch(AbandonedMutexException){}
#if !CHECK
                Device.Initialize();
#endif
                Profiles.Restore();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using(var single=new Mutex(false,@"Global\LiveDPI-31-"+(appLock.EndsWith("Test")?"check":"main"))){
                    try{if(!single.WaitOne(0)){MessageBox.Show("На устройстве уже запущен LiveDPI.");return 0;}}catch(AbandonedMutexException){}
                    Application.Run(new Window());
                }
            }
            return 0;
        }catch(Exception e){
#if CHECK
            Console.WriteLine(e);
#else
            MessageBox.Show("Не удалось открыть LiveDPI. Распакуйте всю папку и проверьте WebView2.\n"+e.Message,"LiveDPI");
#endif
            return 1;
        }
    }
}

class Request {
    public string link {get;set;}
    public string flag {get;set;}
    public int[] ids {get;set;}
    public string address {get;set;}
    public string title {get;set;}
    public string template {get;set;}
    public string action {get;set;}
    public int n {get;set;}
    public int adapter {get;set;}
}

partial class Window:Form {
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int code,ref int v,int size);
    readonly WebView2 web=new WebView2();
    readonly Dpi dpi=new Dpi();
    readonly Tunnel vpn=new Tunnel();
    readonly Telegram telegram=new Telegram();
    readonly Settings prefs=Settings.Load();
    readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer{Interval=750};
    readonly CancellationTokenSource lifetime=new CancellationTokenSource();
    CancellationTokenSource testing;
    NetworkInterface[] adapters=new NetworkInterface[0];
    string busy="";
    DateTime dpiSince,vpnSince;
    bool fixedPictures,closing;
    public Window(){
        Text="LiveDPI";BackColor=Color.Black;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;
        using(var g=CreateGraphics()){
            var area=Screen.PrimaryScreen.WorkingArea;
            float scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-20)/1020f,(area.Height-20)/692f));
            ClientSize=new Size((int)(1020*scale),(int)(692*scale));
            web.ZoomFactor=scale*96f/g.DpiX;
        }
        web.Dock=DockStyle.Fill;web.DefaultBackgroundColor=Color.Black;Controls.Add(web);
        Shown+=Open;
        FormClosing+=(s,e)=>{
            closing=true;clock.Stop();lifetime.Cancel();
            if(busy!=""){e.Cancel=true;Hide();return;}

            dpi.Dispose();vpn.Dispose();telegram.Dispose();
        };
    }
    static string Asset(string name){
        using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)))return r.ReadToEnd();
    }
    async void Open(object sender,EventArgs args){
        try{
            int curve=2;DwmSetWindowAttribute(Handle,33,ref curve,4);
#if CHECK
            Location=new Point(-16000,-16000);
#endif
            var env=await CoreWebView2Environment.CreateAsync(null,Files.Local("web"));
            await web.EnsureCoreWebView2Async(env);
            var view=web.CoreWebView2;
            var options=view.Settings;
            options.AreDevToolsEnabled=false;options.AreDefaultContextMenusEnabled=false;
            options.IsZoomControlEnabled=false;options.AreBrowserAcceleratorKeysEnabled=false;
            options.IsPasswordAutosaveEnabled=false;options.IsGeneralAutofillEnabled=false;
            options.AreHostObjectsAllowed=false;options.IsStatusBarEnabled=false;
            view.NewWindowRequested+=(s,e)=>e.Handled=true;
            view.NavigationStarting+=(s,e)=>{if(e.Uri!="about:blank" && !e.Uri.StartsWith("data:text/html"))e.Cancel=true;};
            view.AddWebResourceRequestedFilter("https://assets.livedpi.invalid/*",CoreWebView2WebResourceContext.All);
            view.WebResourceRequested+=(s,e)=>{
                string id=new Uri(e.Request.Uri).AbsolutePath.TrimStart('/');
                if(id!="day"&&id!="water"&&id!="clouds")return;
                var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(id);
                e.Response=env.CreateWebResourceResponse(stream,200,"OK","Content-Type: image/"+(id=="clouds"?"png":"jpeg")+"\r\nAccess-Control-Allow-Origin: *\r\nCache-Control: no-store");
            };
            view.WebMessageReceived+=Message;
            view.NavigateToString(Asset("index").Replace("/*STYLE*/",Asset("css")+Asset("extra")).Replace("/*SCRIPT*/",Asset("js")+"\n"+Asset("extras")+"\n"+Asset("scene")));
        }catch(Exception e){
#if CHECK
            Console.WriteLine(e);
#else
            MessageBox.Show("Не удалось открыть окно WebView2.\n"+e.Message,"LiveDPI");
#endif
            Close();
        }
    }
    void Send(object message){
        if(closing)return;
        if(InvokeRequired){BeginInvoke((Action)(()=>Send(message)));return;}
        if(!closing && web.CoreWebView2!=null)web.CoreWebView2.PostWebMessageAsJson(Files.Json(message));
    }
    void Notice(string text){Send(new{kind="notice",text=text});}
    long lastUsed=-1;
    void State(){
        lastUsed=vpn.Bill.Used;
        Send(new{kind="state",prefs=prefs,busy=busy,dpi=dpi.Alive,vpn=vpn.Alive,tg=telegram.Alive,rb=fixedPictures,
            used=lastUsed,flags=Profiles.Flags,limit=Ledger.Limit,fault=vpn.Bill.Fault,
            dpiTime=dpi.Alive?(int)(DateTime.UtcNow-dpiSince).TotalSeconds:0,
            vpnTime=vpn.Alive?(int)(DateTime.UtcNow-vpnSince).TotalSeconds:0});
    }
    void Tick(object sender,EventArgs args){
        if(busy!="")return;
        bool refresh=dpi.Active||vpn.Active||telegram.Active;
        if(dpi.Active && !dpi.Alive){Notice("winws2 завершился. "+dpi.LastError);dpi.Dispose();}
        if(vpn.Active && (!vpn.Alive||vpn.Bill.Used>=Ledger.Limit||vpn.Bill.Fault)){
            vpn.Dispose();Notice(vpn.Bill.Used>=Ledger.Limit?"Лимит VPN исчерпан.":"Туннель остановлен. Проверьте подключение и счётчик.");
        }
        if(telegram.Active && !telegram.Alive){telegram.Dispose();Notice("Прокси Telegram остановлен.");}
        if(refresh || lastUsed!=vpn.Bill.Used)State();
    }
    async Task RefreshTools(){
        adapters=await Task.Run(()=>Tools.Adapters());
        fixedPictures=Tools.Fixed;
        Send(new{kind="network",adapters=adapters.Select(a=>new{name=a.Name,id=a.Id,restore=File.Exists(Files.Private(Tools.Backup(a))),
            dns=String.Join(", ",a.GetIPProperties().DnsAddresses.Where(x=>x.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork).Select(x=>x.ToString()))}).ToArray()});
    }
    async Task Test(int[] items){
        Files.Require(items!=null && items.Length>0 && items.Length<=30 && items.All(i=>i>=0 && i<Dpi.Paths.Length),"Выберите профили для проверки.");
        items=items.Distinct().OrderBy(i=>i).ToArray();
        bool all=items.Length>1;
        bool restore=dpi.Active;
        testing=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        var token=testing.Token;
        Exception failure=null;
        try{
            dpi.Dispose();

            foreach(var index in items){
                token.ThrowIfCancellationRequested();
                Send(new{kind="progress",index=index});
                try{
                    await dpi.Start(index,token);
                    var webTests=Task.WhenAll(Dpi.Tests.Select(p=>Dpi.Probe(p[1],token)));
                    var timings=Task.WhenAll(Dpi.Tests.Select(p=>Dpi.TcpPing(p[1],token)));
                    await Task.WhenAll(webTests,timings);
                    int[] results=timings.Result;
                    dpi.Check();
                    Send(new{kind="result",index=index,results=results,https=webTests.Result});
                }catch(InvalidOperationException ex){
                    if(!all || Process.GetProcessesByName("winws").Length>0 || (!dpi.Active && Process.GetProcessesByName("winws2").Length>0))throw;
                    Send(new{kind="result",index=index,results=new int[0],error=ex.Message});
                }finally{dpi.Dispose();}
            }
        }catch(Exception e){failure=e;}
        var finished=testing;testing=null;finished.Dispose();
        Send(new{kind="done"});
        if(restore && !closing && !lifetime.IsCancellationRequested){
            await dpi.Start(prefs.profile,lifetime.Token);
            dpiSince=DateTime.UtcNow;
        }
        if(failure!=null)throw failure;
    }
    async void Message(object sender,CoreWebView2WebMessageReceivedEventArgs args){
        if(closing)return;
        Request req;
        try{req=Files.Parse<Request>(args.WebMessageAsJson);}catch{return;}
        if(req==null || req.action==null)return;
        int n=req.n;
        switch(req.action){
            case "close":Close();return;
            case "min":WindowState=FormWindowState.Minimized;return;
            case "drag":ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);return;
            case "cancel":var stop=testing;if(stop!=null)try{stop.Cancel();}catch(ObjectDisposedException){}return;
            case "processes":
                try{processes=await Task.Run(()=>Running.Snapshot());Send(new{kind="processes",items=processes});}
                catch{Notice("Список процессов недоступен.");}
                return;
            case "network":
                try{await RefreshTools();}catch{Notice("Не удалось прочитать список адаптеров.");}return;
            case "ready":
                web.CoreWebView2.PostWebMessageAsJson("{\"kind\":\"flags\",\"data\":"+Asset("flags")+"}");
                Send(new{kind="init",names=Dpi.Names,sites=Dpi.Tests.Select(t=>t[0]).ToArray()});
                fixedPictures=Tools.Fixed;State();clock.Tick+=Tick;clock.Start();
#if CHECK
                await Preview();
#endif
                return;
        }
        if(busy!=""){Notice("Дождитесь окончания операции.");return;}
        busy=req.action;
        if(busy=="dpi" || busy=="vpn" || busy=="test" || busy=="import" || busy=="tg" || busy=="dns" || busy=="roblox" || ExtraBusy(busy)) State();
        try{
            var token=lifetime.Token;
            switch(busy){
                default: await Extra(req,token);break;
                case "theme":
                    if(n>=0 && n<=3){prefs.theme=n;await Task.Run(()=>prefs.Save());}break;
                case "import":
                    Files.Require(!vpn.Active,"Сначала отключите VPN.");
                    Files.Require(Profiles.Count<Profiles.Max,"Уже добавлено 10 профилей.");
                    try{
                        var node=Node.Parse(req.link,req.flag);
                        req.link=null;
                        await Task.Run(()=>Tunnel.ValidateNode(node));
                        token.ThrowIfCancellationRequested();
                        Profiles.Add(node);
                    }catch(InvalidOperationException){throw;}
                    catch{throw new InvalidOperationException("Не удалось добавить VLESS. Проверьте конфигурацию.");}
                    prefs.country=Profiles.Count-1;await Task.Run(()=>prefs.Save());
                    Send(new{kind="imported"});break;
                case "deleteNode":
                    Files.Require(!vpn.Active,"Сначала отключите VPN.");
                    Profiles.Remove(n);
                    if(prefs.country==n)prefs.country=0;
                    else if(prefs.country>n)prefs.country--;
                    await Task.Run(()=>prefs.Save());break;
                case "motion":prefs.motion=!prefs.motion;await Task.Run(()=>prefs.Save());break;
                case "profile":
                    Files.Require(!dpi.Active,"Сначала остановите обход DPI.");
                    if(n>=0 && n<30){prefs.profile=n;await Task.Run(()=>prefs.Save());}break;
                case "dpi":
                    if(dpi.Active){await Task.Run(()=>dpi.Dispose());Notice("Обход DPI остановлен.");}
                    else{
                        Files.Require(!vpn.Active,"Сначала отключите VPN.");
                        await Task.Run(()=>dpi.Start(prefs.profile,token));dpiSince=DateTime.UtcNow;Notice("Обход DPI включён.");
                    }break;
                case "test":
                    Files.Require(!vpn.Active,"Для теста отключите VPN.");
                    await Task.Run(()=>Test(req.ids));break;
                case "vpn":
                    if(vpn.Active){await Task.Run(()=>vpn.Dispose());Notice("VPN отключён.");}
                    else{
                        Files.Require(!dpi.Active,"Сначала остановите обход DPI.");
                        await Task.Run(()=>vpn.Start(prefs,token));vpnSince=DateTime.UtcNow;Notice("VPN подключён.");
                    }break;
                case "country":case "core":case "removeApp":case "addApp":
                    Files.Require(!vpn.Active,"Сначала отключите VPN.");
                    if(busy=="country" && n>=0 && n<Profiles.Count)prefs.country=n;
                    if(busy=="core" && n>=0 && n<2)prefs.core=n;
                    if(busy=="removeApp" && n>=0 && n<prefs.apps.Count)prefs.apps.RemoveAt(n);
                    if(busy=="addApp"){
                        Files.Require(req.ids!=null && req.ids.Length>0 && req.ids.All(i=>i>=0&&i<processes.Length),"Выберите запущенные приложения.");
                        foreach(int i in req.ids){
                            var file=processes[i].exe;
                            if(!prefs.apps.Contains(file,StringComparer.OrdinalIgnoreCase))prefs.apps.Add(file);
                        }
                        Send(new{kind="appsAdded"});
                    }
                    await Task.Run(()=>prefs.Save());break;
                case "dns":
                    Files.Require(!vpn.Active,"Сначала отключите VPN.");
                    Files.Require(req.adapter>=0 && req.adapter<adapters.Length && n>=0 && n<5+prefs.resolvers.Count,"Выберите сетевой адаптер.");
                    var adapter=adapters[req.adapter];
                    Files.Require(adapter.Id==req.address,"Адаптер изменился. Выберите его заново.");
                    var resolver=n>=5?Resolver.From(prefs,n):null;
                    if(resolver!=null && resolver.url!="")Files.Require(await resolver.Test()>0,"DoH не ответил. Системные параметры остались прежними.");
                    await Task.Run(()=>Tools.SetDns(adapter,n,resolver));
                    await RefreshTools();Notice("DNS обновлён для "+adapter.Name+".");break;
                case "roblox":
                    bool enable=!Tools.Fixed;
                    await Task.Run(()=>Tools.Roblox(enable));
                    fixedPictures=Tools.Fixed;Notice(enable?"Исправление включено. Откройте Roblox заново.":"Записи удалены. Перезапустите Roblox, если он открыт.");break;
                case "tg":if(telegram.Active)await Task.Run(()=>telegram.Dispose());else await Task.Run(()=>telegram.Start(prefs,token));Notice(telegram.Alive?"Прокси Telegram запущен.":"Прокси Telegram остановлен.");break;
                case "openTG":telegram.Open();break;
            }
        }catch(OperationCanceledException){Notice("Тест остановлен.");}
        catch(Exception e){
            if(busy=="roblox")fixedPictures=Tools.Fixed;
            Notice(e is InvalidOperationException?e.Message:"Ошибка операции. "+e.Message);
        }
        finally{busy="";if(closing)Close();else State();}
    }
#if CHECK
    async Task Preview(){
        try{
            await web.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(Files.PathOf(@"src\preview.js")));
            await Task.Delay(150);
            await web.CoreWebView2.ExecuteScriptAsync("navigate('vpn');window.beforeButton=$('connect').firstChild; $('countries').children[1].click()");
            await Task.Delay(300);
            Console.WriteLine("Country switch: "+await web.CoreWebView2.ExecuteScriptAsync("[state.prefs.country,window.beforeButton===$('connect').firstChild,$('connect').disabled]"));
            await web.CoreWebView2.ExecuteScriptAsync("$('countries').children[0].click()");
            await Task.Delay(250);
            await web.CoreWebView2.ExecuteScriptAsync("window.onerror=(msg,s,l,c)=>window.earthError=msg+' '+l+':'+c");
            Directory.CreateDirectory(Files.PathOf("preview"));
            foreach(string page in new[]{"dpi","vpn","tools","profiles","settings","choose","tests","dns","doh","custom","roblox","themes","telegram","about","waves","planet","planetHome","white","notification"}){
                await Task.Delay(75);
                string result=await web.CoreWebView2.ExecuteScriptAsync("preview('"+page+"')");
                Console.WriteLine(page+": "+result);
                await Task.Delay(page=="planet"?2500:600);
                using(var stream=File.Create(Files.PathOf(@"preview\"+page+".png")))
                    await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
            }
        }catch(Exception e){Console.WriteLine(e);}
        Close();
    }
#endif
}
}
