using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace LiveDPI {
static class Tools {
    const string Marker="# RobloxImageFix: tr.rbxcdn.com";
    public static string Hosts {get{return Path.Combine(Environment.SystemDirectory,@"drivers\etc\hosts");}}
    public static bool Fixed {get{
        try{return File.ReadAllText(Hosts).Contains(Marker);}catch{return false;}
    }}
    public static void Pictures(string file,bool enable){
        byte[] raw=File.ReadAllBytes(file);
        // Keep the original bytes intact, including non-ASCII comments.
        var enc=Encoding.GetEncoding(28591);
        string before=enc.GetString(raw);
        Files.Require(!before.Contains("\0"),"Неподдерживаемая кодировка hosts.");
        string value=Regex.Replace(before,@"(?m)^[^\r\n]*"+Regex.Escape(Marker)+@"[^\r\n]*(?:\r?\n|$)","");
        if(enable){
            if(value.Length>0 && !value.EndsWith("\n"))value+="\r\n";
            value+=Marker+" - do not edit manually\r\n";
            foreach(string ip in new[]{"18.64.211.78","18.64.211.88","18.64.211.103","18.64.211.77"})
                value+=ip+" tr.rbxcdn.com "+Marker+"\r\n";
        }
        if(before==value)return;
        string backup=file+".roblox-image-fix-backup";
        if(!File.Exists(backup))File.Copy(file,backup);
        Files.Require(raw.SequenceEqual(File.ReadAllBytes(file)),"hosts изменился. Повторите операцию.");
        Files.Atomic(file,enc.GetBytes(value));
    }
    public static NetworkInterface[] Adapters(){
        return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up &&
            n.NetworkInterfaceType!=NetworkInterfaceType.Loopback && n.Name!="LiveDPI" &&
            n.Supports(NetworkInterfaceComponent.IPv4) && n.GetIPProperties().GatewayAddresses.Any(a=>a.Address.AddressFamily==AddressFamily.InterNetwork)).ToArray();
    }
    public static string[] Providers={"1.1.1.1,1.0.0.1","8.8.8.8,8.8.4.4","9.9.9.9,149.112.112.112",""};
    public static string Backup(NetworkInterface nic){return "dns-"+Guid.Parse(nic.Id).ToString("N")+".bin";}
    public static void SetDns(NetworkInterface nic,int choice,Resolver custom=null){
        string name=Backup(nic);
        string guid=Guid.Parse(nic.Id).ToString("B");
        if(choice!=4 && !File.Exists(Files.Private(name))){
            using(var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\"+guid)){
                Files.Require(key!=null,"Адаптер недоступен.");
                Files.Save(name,Convert.ToString(key.GetValue("NameServer","")));
            }
        }
        string data=choice==4?Files.Load(name):custom!=null?custom.ip:Providers[choice];
        string[] ips=Regex.Split(data,@"[,;\s]+").Where(ip=>ip.Length>0).ToArray();
        Files.Require(ips.All(ip=>IPAddress.Parse(ip).AddressFamily==AddressFamily.InterNetwork),"Резервная копия DNS не подходит.");
        Resolver.Apply(nic,ips,custom);
        if(choice==4)File.Delete(Files.Private(name));
    }
    public static void Roblox(bool enable){
        Pictures(Hosts,enable);
        using(var c=new Child(Path.Combine(Environment.SystemDirectory,"ipconfig.exe"),"/flushdns"))
            Files.Require(c.Wait(6000)==0,"hosts обновлён. Не удалось очистить кэш DNS.");
    }
}

sealed class Telegram:IDisposable {
    Child tg;
    string secret;
    int port;
    public bool Active {get{return tg!=null;}}
    public bool Alive {get{return Active && tg.Alive;}}
    public void Open(){
        Files.Require(Alive,"Сначала включите прокси.");
        Process.Start(new ProcessStartInfo("tg://proxy?server=127.0.0.1&port="+port+"&secret=dd"+secret){UseShellExecute=true});
    }
    bool Listening(){return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==port);}
    public static void Rotate(){
        var b=new byte[16];using(var random=RandomNumberGenerator.Create())random.GetBytes(b);
        Files.Save("tg.bin",BitConverter.ToString(b).Replace("-","").ToLowerInvariant());
    }
    public async Task Start(Settings prefs,CancellationToken token){
        port=prefs.port;
        Files.Require(port>=1024&&port<=65535,"Допустимые порты от 1024 до 65535.");
        Files.Require(!Listening(),"Порт "+port+" уже занят.");
        if(!File.Exists(Files.Private("tg.bin")))Rotate();
        secret=Files.Load("tg.bin");
        Files.Require(Regex.IsMatch(secret,"^[a-f0-9]{32}$"),"Ошибка ключа Telegram.");
        try{
            tg=new Child(@"core\TgWs\TgWs.exe","--port "+port+(prefs.fast?" --pool-size 8 --buf-kb 512":""),secret);
            for(int i=0;i<80 && Alive;i++){
                await Task.Delay(250,token);
                if(Alive && Listening())return;
            }
            throw new InvalidOperationException("TG WS не открыл порт "+port+". Проверьте доступ к сети.");
        }catch{Dispose();throw;}
    }
    public void Dispose(){if(tg!=null)tg.Dispose();tg=null;}
}
}
