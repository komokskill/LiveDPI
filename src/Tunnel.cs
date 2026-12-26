using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;

namespace LiveDPI {
// Both VLESS cores send encrypted TCP through this loopback relay. Direct applications
// never reach it. The bridge does not parse TLS or store any payload.
sealed class Relay:IDisposable {
    readonly Ledger bill;
    readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);
    readonly HashSet<TcpClient> sockets=new HashSet<TcpClient>();
    readonly IPAddress remote;
    readonly int target;
    volatile bool closed;
    long incoming;
    public int Port {get{return ((IPEndPoint)listener.LocalEndpoint).Port;}}
    public long Incoming {get{return Interlocked.Read(ref incoming);}}
    public Relay(Ledger ledger,IPAddress address,int port=443){
        bill=ledger;remote=address;target=port;listener.Start();Accept();
    }
    async void Accept(){
        while(!closed){
            try{
                var local=await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                Serve(local);
            }catch{if(!closed)Dispose();break;}
        }
    }
    public bool Closed {get{return closed;}}
    async void Serve(TcpClient local){
        var upstream=new TcpClient(remote.AddressFamily);
        lock(sockets){
            if(closed){local.Close();upstream.Close();return;}
            sockets.Add(local);sockets.Add(upstream);
        }
        try{
            local.NoDelay=true;upstream.NoDelay=true;
            var connect=upstream.ConnectAsync(remote,target);
            if(await Task.WhenAny(connect,Task.Delay(9000)).ConfigureAwait(false)!=connect)return;
            await connect.ConfigureAwait(false);
            var up=Copy(local.GetStream(),upstream.GetStream(),false);
            var down=Copy(upstream.GetStream(),local.GetStream(),true);
            await Task.WhenAny(up,down).ConfigureAwait(false);
        }catch{}finally{
            lock(sockets){sockets.Remove(local);sockets.Remove(upstream);}
            local.Close();upstream.Close();
        }
    }
    async Task Copy(NetworkStream from,NetworkStream to,bool rx){
        try{
            var buffer=new byte[32768];
            while(!closed){
                var n=await from.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false);
                if(n==0||closed)return;
                int count;
                lock(sockets){if(closed)return;count=bill.Charge(n);}
                if(count==0)return;
                await to.WriteAsync(buffer,0,count).ConfigureAwait(false);
                if(rx)Interlocked.Add(ref incoming,count);
                if(count!=n)return;
            }
        }catch{}
    }
    public void Dispose(){
        lock(sockets){
            if(closed)return;
            closed=true;listener.Stop();
            foreach(var s in sockets.ToArray())s.Close();
            sockets.Clear();
        }
        bill.Settle();
    }
}

sealed class Tunnel:IDisposable {
    const string Localhost="127.0.0.1";
    public const string Sing=@"core\sing-box.exe",Xray=@"core\xray.exe";
    public readonly Ledger Bill=new Ledger("usage.bin");
    Child tun,transport;
    Relay relay;
    public bool Active {get{return relay!=null;}}
    public bool Alive {get{return Active && !relay.Closed && tun!=null && tun.Alive && (transport==null || transport.Alive);}}
    public static string XConfig(Node n,int port,int socks,string pass){
        var stream=new Dictionary<string,object>{{"network",n.network},{"security",n.security}};
        if(n.security=="reality")stream.Add("realitySettings",new{serverName=n.sni,fingerprint=n.fp,password=n.key,shortId=n.sid,spiderX=n.spx});
        else stream.Add("tlsSettings",new{serverName=n.sni,fingerprint=n.fp});
        if(n.network=="ws")stream.Add("wsSettings",new{path=n.path,host=n.host==""?n.sni:n.host});
        if(n.network=="grpc")stream.Add("grpcSettings",new{serviceName=n.service});
        return Files.Json(new {
            log=new{loglevel="none"},
            inbounds=new[]{new{listen=Localhost,port=socks,protocol="socks",settings=new{auth="password",accounts=new[]{new{user="local",pass=pass}},udp=true}}},
            outbounds=new[]{new{protocol="vless",
                settings=new{address=Localhost,port=port,id=n.id,encryption="none",flow=n.flow},
                streamSettings=stream
            }}
        });
    }
    public static string Config(Node n,int port,int socks,string pass,string ip,string[] apps){
        var rules=new List<object>();
        rules.Add(new{port=53,action="hijack-dns"});
        if(apps.Length>0)rules.Add(new{process_path=apps,action="route",outbound="direct"});
        rules.Add(new{ip_is_private=true,action="route",outbound="direct"});
        object outbound;
        if(socks>0)outbound=new{type="socks",tag="vpn",server=Localhost,server_port=socks,version="5",username="local",password=pass};
        else {
            var tls=new Dictionary<string,object>{{"enabled",true},{"server_name",n.sni},{"utls",new{enabled=true,fingerprint=n.fp}}};
            if(n.security=="reality")tls.Add("reality",new{enabled=true,public_key=n.key,short_id=n.sid});
            var vless=new Dictionary<string,object>{{"type","vless"},{"tag","vpn"},{"server",Localhost},{"server_port",port},{"uuid",n.id},{"flow",n.flow},{"tls",tls}};
            if(n.network=="ws")vless.Add("transport",new{type="ws",path=n.path,headers=new{Host=n.host==""?n.sni:n.host}});
            if(n.network=="grpc")vless.Add("transport",new{type="grpc",service_name=n.service});
            outbound=vless;
        }
        return Files.Json(new{
            log=new{disabled=true},
            dns=new{servers=new[]{new{type="https",tag="remote",server="1.1.1.1",detour="vpn",tls=new{enabled=true,server_name="cloudflare-dns.com"}}},final="remote"},
            inbounds=new[]{new{type="tun",interface_name="LiveDPI",address=new[]{"172.29.111.1/30","fd8a:bac1:209::1/126"},
                auto_route=true,strict_route=true,stack="mixed",route_exclude_address=new[]{ip+"/32"}}},
            outbounds=new object[]{outbound,new{type="direct",tag="direct"}},
            route=new{rules=rules,auto_detect_interface=true,final="vpn"}
        });
    }
    public static int FreePort(){
        var socket=new TcpListener(IPAddress.Loopback,0);socket.Start();
        try{return ((IPEndPoint)socket.LocalEndpoint).Port;}finally{socket.Stop();}
    }
    public static void Validate(string exe,string cmd,string config){
        using(var c=new Child(exe,cmd,config)){
            Files.Require(c.Wait(15000)==0,Path.GetFileName(exe)+" не принял конфигурацию.");
        }
    }
    public static void ValidateNode(Node node){
        Validate(Sing,"check -c stdin",Config(node,23123,0,"","192.0.2.1",new string[0]));
        Validate(Xray,"run -test -c stdin:",XConfig(node,23123,23455,"test"));
    }
    public async Task Start(Settings prefs,CancellationToken cancel){
        Files.Require(!Bill.Fault,"Ошибка чтения счётчика VPN.");
        Files.Require(Bill.Used<Ledger.Limit,"Лимит 30 ГБ исчерпан до следующего месяца.");
        Node n=Profiles.Get(prefs.country);
        var lookup=Dns.GetHostAddressesAsync(n.server);
        Files.Require(await Task.WhenAny(lookup,Task.Delay(8000,cancel))==lookup && !lookup.IsFaulted,"Сервер VPN не найден. Проверьте DNS.");
        var ip=lookup.Result.FirstOrDefault(x=>x.AddressFamily==AddressFamily.InterNetwork);
        Files.Require(ip!=null,"У сервера нет доступного IPv4.");
        cancel.ThrowIfCancellationRequested();
        try{
            relay=new Relay(Bill,ip,n.port);
            int socks=prefs.core==1?FreePort():0;
            string pass=Guid.NewGuid().ToString("N");
            if(socks!=0){
                transport=new Child(Xray,"run -c stdin:",XConfig(n,relay.Port,socks,pass));
                await Task.Delay(600,cancel);
                Files.Require(transport.Alive,"Xray не запустился.");
            }
            tun=new Child(Sing,"run -c stdin",Config(n,relay.Port,socks,pass,ip.ToString(),prefs.apps.ToArray()));
            await Task.Delay(1700,cancel);
            Files.Require(Alive,"Не удалось создать туннель. Проверьте права и другие VPN.");
            long previous=relay.Incoming;
            var checks=await Task.WhenAll(Dpi.Probe("https://www.gstatic.com/generate_204",cancel),Dpi.Probe("https://www.cloudflare.com/cdn-cgi/trace",cancel));
            Files.Require(Alive && checks.Any(x=>x>0) && relay.Incoming>previous,
                "Соединение не подтверждено. Туннель закрыт. Попробуйте другую страну или ядро.");
        }catch{Dispose();throw;}
    }
    public void Dispose(){
        if(tun!=null)tun.Dispose();tun=null;
        if(transport!=null)transport.Dispose();transport=null;
        if(relay!=null)relay.Dispose();relay=null;
    }
}
}

