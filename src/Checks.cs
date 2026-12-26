#if CHECK
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
namespace LiveDPI {
static class Checks {
    public static void Run(){
        string legacy=Files.Local("usage.bin");
        File.WriteAllBytes(legacy,System.Security.Cryptography.ProtectedData.Protect(Encoding.UTF8.GetBytes("54321"),null,System.Security.Cryptography.DataProtectionScope.CurrentUser));
        File.WriteAllBytes(Files.Local("settings.bin"),System.Security.Cryptography.ProtectedData.Protect(Encoding.UTF8.GetBytes(Files.Json(new {profile=7,theme=1})),null,System.Security.Cryptography.DataProtectionScope.CurrentUser));
        Device.Initialize();
        Files.Require(new Ledger("usage.bin").Used==54321 && Settings.Load().profile==7,"migration");
        File.Delete(legacy);
        File.Delete(Files.Local("settings.bin"));
        Directory.Delete(Files.Data);
        Directory.CreateDirectory(Files.Data);
        Device.Initialize();
        Files.Require(new Ledger("usage.bin").Used==54321 && Settings.Load().theme==1,"restore after clearing AppData");
        bool bound=false;
        try{Device.Decode(Files.Private("settings.bin"),"wrong-entropy",false);}
        catch(System.Security.Cryptography.CryptographicException){bound=true;}
        Files.Require(bound,"device entropy");
        Console.WriteLine("3.0 migration, AppData removal and device binding OK");
        string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        Console.WriteLine("DPI: "+Dpi.Paths.Length+" profiles");
        for(int i=0;i<30;i++)Files.Require(Dpi.Args(i).Length<32000,"args");
        foreach(var file in new[]{"winws2.exe","WinDivert64.sys","WinDivert.dll","cygwin1.dll"})
            Files.Require(File.Exists(Files.PathOf(@"dpi\bin\"+file)),file);
        var blobs=File.ReadAllText(Files.PathOf(@"dpi\lua\blobs.lua"));
        foreach(System.Text.RegularExpressions.Match f in System.Text.RegularExpressions.Regex.Matches(blobs,@"[\w.-]+\.bin\b"))
            Files.Require(File.Exists(Files.PathOf(@"dpi\bin\"+f.Value)),f.Value);
        Console.WriteLine("DPI macros, lists, engine, Lua and binary files OK");
        var hosts=Path.Combine(temp,"hosts");
        var original=Encoding.UTF8.GetBytes("127.0.0.1 localhost\r\n# комментарий\r\n");
        File.WriteAllBytes(hosts,original);
        Tools.Pictures(hosts,true);var once=File.ReadAllBytes(hosts);
        Tools.Pictures(hosts,true);Files.Require(once.SequenceEqual(File.ReadAllBytes(hosts)),"duplicate hosts");
        Tools.Pictures(hosts,false);Files.Require(original.SequenceEqual(File.ReadAllBytes(hosts)),"restore");
        Files.Require(original.SequenceEqual(File.ReadAllBytes(hosts+".roblox-image-fix-backup")),"backup");
        Console.WriteLine("EscRBPicture apply, repeat, backup, undo OK");
        File.Delete(hosts);File.Delete(hosts+".roblox-image-fix-backup");Directory.Delete(temp);
        string name="check-"+Guid.NewGuid().ToString("N");
        try{
            var dest=new TcpListener(IPAddress.Loopback,0);dest.Start();
            var ledger=new Ledger(name);
            using(var relay=new Relay(ledger,IPAddress.Loopback,((IPEndPoint)dest.LocalEndpoint).Port))
            using(var client=new TcpClient("127.0.0.1",relay.Port))
            using(var other=dest.AcceptTcpClient()){
                client.ReceiveTimeout=other.ReceiveTimeout=3000;
                client.GetStream().WriteByte(27);Files.Require(other.GetStream().ReadByte()==27,"tx");
                other.GetStream().WriteByte(39);Files.Require(client.GetStream().ReadByte()==39,"rx");
            }
            dest.Stop();
            Files.Require(new Ledger(name).Used==2,"roundtrip");
            Device.Write(Path.Combine(Device.Root,name),name,DateTime.Now.ToString("yyyyMM")+"|"+(Ledger.Limit-53),true);
            var limit=new Ledger(name);long accepted=0;
            Parallel.For(0,20,i=>Interlocked.Add(ref accepted,limit.Charge(20)));
            Files.Require(accepted==53 && limit.Used==Ledger.Limit && limit.Charge(1)==0,"limit");
            Console.WriteLine("TCP loopback and shared 30 GB quota OK");
        }finally{File.Delete(Path.Combine(Device.Root,name));}
        var now=new DateTime(2026,12,31,23,59,59);
        var month=new Ledger("month",()=>now);
        month.Charge(123);month.Settle();
        Files.Require(new Ledger("month",()=>now).Used==123,"persistence");
        now=now.AddSeconds(1);
        Files.Require(month.Used==0 && month.Charge(9)==9,"calendar roll");
        month.Settle();
        Files.Require(new Ledger("month",()=>now).Used==9,"new year");
        Console.WriteLine("Calendar rollover and persistence OK");
        bool rejected=false;
        try{Node.Parse("https://example.org/subscribe","US");}catch(InvalidOperationException){rejected=true;}
        Files.Require(rejected,"subscription rejected");
        for(int i=0;i<7;i++){
            string network=new[]{"tcp","ws","grpc"}[i%3];
            var parsed=Node.Parse("vless://"+Guid.NewGuid().ToString()+"@example.org:8443?security=tls&type="+network+"&path=%2Fws&serviceName=test","NL");
            if(i<3)Tunnel.ValidateNode(parsed);
            Profiles.Add(parsed);
        }
        Profiles.Restore();
        Files.Require(Profiles.Count==10 && Profiles.Get(9).port==8443,"import persistence");
        rejected=false;
        try{Profiles.Add(new Node());}catch(InvalidOperationException){rejected=true;}
        Files.Require(rejected,"limit");
        for(int i=9;i>=3;i--)Profiles.Remove(i);
        Files.Require(Profiles.Count==3,"remove");
        Console.WriteLine("Import, storage, limit, removal OK");
        var tcpTest=new TcpListener(IPAddress.Loopback,0);tcpTest.Start();
        int delay=Dpi.TcpPing("https://127.0.0.1:"+((IPEndPoint)tcpTest.LocalEndpoint).Port+"/",CancellationToken.None).GetAwaiter().GetResult();
        tcpTest.Stop();Files.Require(delay>0,"TCP");
        Console.WriteLine("TCP ping OK");
        var nodes=Node.Load();
        foreach(var node in nodes){
            var apps=new[]{@"C:\Program Files\Тест\App.exe"};
            Tunnel.Validate(Tunnel.Sing,"check -c stdin",Tunnel.Config(node,23123,0,"","192.0.2.1",apps));
            Console.WriteLine("sing-box / VLESS OK");
            Tunnel.Validate(Tunnel.Sing,"check -c stdin",Tunnel.Config(node,23123,23455,"test","192.0.2.1",apps));
            Tunnel.Validate(Tunnel.Xray,"run -test -c stdin:",Tunnel.XConfig(node,23123,23455,"test"));
            Console.WriteLine("sing-box / SOCKS + Xray / VLESS OK");
        }
        var settings=Settings.Load();
        Files.Require(settings.port==1443 && settings.background==1 && settings.resolvers!=null,"missing defaults");
        settings.Visual(new[]{2,100,95,115,16,45,12,120});
        settings.port=15222;settings.fast=true;
        settings.resolvers.Add(Resolver.Create("Local test","192.0.2.1","https://example.net/dns-query"));
        settings.Save();
        settings=Settings.Load();
        Files.Require(settings.port==15222 && settings.fast && settings.waves==16 && settings.resolvers[0].ip=="192.0.2.1","3.2 persistence");
        bool invalid=false;
        try{Resolver.Create("Bad","192.0.2.1","http://example.net/dns-query");}catch(InvalidOperationException){invalid=true;}
        Files.Require(invalid,"insecure template");
        Console.WriteLine("3.2 settings, DoH validation and migration defaults OK");
        Console.WriteLine("ALL CHECKS PASSED");
    }
}
}
#endif
