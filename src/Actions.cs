using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Net.NetworkInformation;

namespace LiveDPI {
partial class Window {
    Running[] processes=new Running[0];
    static bool ExtraBusy(string action){
        return new[]{"tgPort","regenerate","fast","dnsTest","flush","restart","saveDNS","addApp"}.Contains(action);
    }
    async Task ProxyChange(string action,int port,CancellationToken cancel){
        bool running=telegram.Active;
        var oldPort=prefs.port;var oldFast=prefs.fast;
        string original=File.Exists(Files.Private("tg.bin"))?Files.Load("tg.bin"):null;
        if(action=="tgPort"){
            Files.Require(port>=1024 && port<=65535,"Введите порт от 1024 до 65535.");
            if(port==oldPort)return;
            Files.Require(!IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==port),"Этот порт уже занят.");
        }
        Exception failure=null;
        try{
            if(running)telegram.Dispose();
            if(action=="fast")prefs.fast=!prefs.fast;
            if(action=="regenerate")Telegram.Rotate();
            if(action=="tgPort")prefs.port=port;
            if(running)await telegram.Start(prefs,cancel);
            prefs.Save();
        }catch(Exception e){
            telegram.Dispose();prefs.fast=oldFast;prefs.port=oldPort;
            if(original!=null)Files.Save("tg.bin",original);
            failure=e;
        }
        if(failure!=null){
            if(running&&!cancel.IsCancellationRequested)await telegram.Start(prefs,cancel);
            throw failure;
        }
    }

    async Task Extra(Request req,CancellationToken token){
        switch(req.action){
            case "visual":
                prefs.Visual(req.ids);await Task.Run(()=>prefs.Save());break;
            case "tgPort":case "fast":case "regenerate":
                await Task.Run(()=>ProxyChange(req.action,req.n,token));
                Notice(req.action=="fast"?(prefs.fast?"Расширенный пул включён.":"Возвращены обычные параметры."):
                    (req.action=="regenerate"?"Ключ обновлён. ":"Порт сохранён. ")+"Обновите подключение в Telegram.");break;
            case "flush":await Task.Run(()=>Running.Flush());Notice("Кэш DNS очищен.");break;
            case "restart":await Task.Run(()=>Running.Restart(req.n==1,token));Notice("Запрос на запуск отправлен.");break;
            case "github":Process.Start(new ProcessStartInfo("https://github.com/komokskill/LiveDPI"){UseShellExecute=true});break;
            case "saveDNS":
                var custom=Resolver.Create(req.title,req.address,req.template);
                Files.Require(prefs.resolvers.Count<50,"Сохранено уже 50 серверов.");
                Files.Require(!prefs.resolvers.Any(x=>x.ip==custom.ip && x.url==custom.url),"Сервер уже добавлен.");
                prefs.resolvers.Add(custom);
                await Task.Run(()=>prefs.Save());
                Send(new{kind="dnsSaved",index=prefs.resolvers.Count+4});Notice("Сервер добавлен в список.");break;
            case "forgetDNS":
                Files.Require(req.n>=5 && req.n-5<prefs.resolvers.Count,"Выберите свой DNS.");
                prefs.resolvers.RemoveAt(req.n-5);await Task.Run(()=>prefs.Save());
                Send(new{kind="dnsSaved",index=0});Notice("Сервер удалён из списка. Настройки Windows не менялись.");break;
            case "dnsTest":
                var server=req.n==-1?Resolver.Create(req.title,req.address,req.template):Resolver.From(prefs,req.n);
                var time=await server.Test();
                Send(new{kind="dnsResult",ms=time,ip=server.ip,doh=server.url!=""});break;
            default:throw new InvalidOperationException("Неизвестная команда.");
        }
    }

}
}
