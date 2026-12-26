using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Net.NetworkInformation;

namespace LiveDPI {
class Resolver {
    public string name,ip,url;
    public static Resolver Create(string title,string address,string template){
        IPAddress a;
        Files.Require(!String.IsNullOrWhiteSpace(address) && Regex.IsMatch(address,@"^\d{1,3}(\.\d{1,3}){3}$"),"Укажите адрес DNS в формате IPv4.");
        if(!IPAddress.TryParse(address,out a)||a.ToString()!=address || a.Equals(IPAddress.Any) || a.GetAddressBytes()[0]>=224)
            throw new InvalidOperationException("Некорректный адрес DNS.");
        if(!String.IsNullOrWhiteSpace(template)){
            Uri u;
            if(template.Length>512 || !Uri.TryCreate(template,UriKind.Absolute,out u) || u.Scheme!="https" ||
                u.UserInfo!="" || u.Fragment!="" || template.Any(Char.IsControl))
                throw new InvalidOperationException("Укажите URL DoH с https:// без пароля и фрагмента.");
            template=u.AbsoluteUri;
        }else template="";
        title=(title??"").Trim();
        Files.Require(title.Length<=36 && !title.Any(Char.IsControl),"Сократите название до 36 символов.");
        return new Resolver{name=title.Length==0?address:title,ip=address,url=template};
    }
    public static Resolver From(Settings s,int n){
        if(n>=0 && n<3)return Create("DNS",Tools.Providers[n].Split(',')[0],"");
        Files.Require(n>=5 && n-5<s.resolvers.Count,"Выберите сервер DNS.");
        return s.resolvers[n-5];
    }
    static byte[] Packet(bool doh){
        var b=new byte[]{0,0,1,0,0,1,0,0,0,0,0,0,7,101,120,97,109,112,108,101,3,99,111,109,0,0,1,0,1};
        if(!doh)using(var rng=RandomNumberGenerator.Create()){byte[] id=new byte[2];rng.GetBytes(id);b[0]=id[0];b[1]=id[1];}
        return b;
    }
    static string Line(Stream stream){
        var line=new StringBuilder();
        while(line.Length<8192){
            int b=stream.ReadByte();
            if(b<0)break;
            if(b==10)return line.ToString().TrimEnd('\r');
            line.Append((char)b);
        }
        throw new IOException();
    }
    byte[] Https(byte[] query){
        var u=new Uri(url);
        using(var client=new TcpClient()){
            client.SendTimeout=4000;client.ReceiveTimeout=4000;
            if(!client.ConnectAsync(IPAddress.Parse(ip),u.Port).Wait(4000))throw new TimeoutException();
            using(var ssl=new SslStream(client.GetStream(),false)){
                ssl.AuthenticateAsClient(u.IdnHost,null,SslProtocols.Tls12,true);
                byte[] hdr=Encoding.ASCII.GetBytes("POST "+u.PathAndQuery+" HTTP/1.1\r\nHost: "+u.Authority+
                    "\r\nAccept: application/dns-message\r\nContent-Type: application/dns-message\r\nConnection: close\r\nContent-Length: "+query.Length+"\r\n\r\n");
                ssl.Write(hdr,0,hdr.Length);ssl.Write(query,0,query.Length);
                if(!Line(ssl).Contains(" 200 "))throw new IOException();
                bool chunk=false,dns=false;
                for(int i=0;i<80;i++){
                    string line=Line(ssl).ToLowerInvariant();
                    if(line=="")break;
                    if(line.StartsWith("content-type:")&&line.Contains("application/dns-message"))dns=true;
                    if(line.StartsWith("transfer-encoding:")&&line.Contains("chunked"))chunk=true;
                }
                if(!dns)throw new IOException();
                byte[] reply=new byte[12];
                int offset=0;
                while(offset<12){
                    int len=chunk?Convert.ToInt32(Line(ssl).Split(';')[0],16):12;
                    if(len<=0 || len>65536)throw new IOException();
                    int end=Math.Min(12,offset+len);
                    while(offset<end){
                        int n=ssl.Read(reply,offset,end-offset);
                        if(n==0)throw new IOException();offset+=n;
                    }
                    if(chunk&&offset<12)Line(ssl);
                }
                return reply;
            }
        }
    }
    int Probe(){
        var q=Packet(url!="");
        var watch=Stopwatch.StartNew();
        byte[] response;
        if(url!="")response=Https(q);
        else using(var udp=new UdpClient()){
            udp.Client.ReceiveTimeout=3500;
            udp.Connect(IPAddress.Parse(ip),53);udp.Send(q,q.Length);
            var from=new IPEndPoint(IPAddress.Any,0);
            response=udp.Receive(ref from);
        }
        if(response.Length<12 || response[0]!=q[0]|| response[1]!=q[1] ||
            (response[2]&0x82)!=128 || (response[3]&15)!=0 || (response[6]+response[7])==0)throw new IOException();
        return Math.Max(1,(int)watch.ElapsedMilliseconds);
    }
    public async Task<int> Test(){
        var test=Task.Run(()=>{try{return Probe();}catch{return -1;}});
        return await Task.WhenAny(test,Task.Delay(6500))==test?test.Result:-1;
    }

    // Only numeric interface identifiers and base64 JSON enter the fixed script.
    public static void Apply(NetworkInterface adapter,string[] ips,Resolver server){
        int index=adapter.GetIPProperties().GetIPv4Properties().Index;
        string config=Convert.ToBase64String(Encoding.UTF8.GetBytes(Files.Json(new{root=Device.Root,guid=Guid.Parse(adapter.Id).ToString("N"),index=index,ips=ips,doh=server==null?"":server.url})));
        string code;
        using(var reader=new StreamReader(typeof(Resolver).Assembly.GetManifestResourceStream("dns-script")))
            code="$configB64='"+config+"'\n"+reader.ReadToEnd();
        using(var child=new Child(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(code)))){
            int rc=child.Wait(25000);
            Files.Require(rc!=12,"Эта версия Windows не поддерживает системный DoH.");
            Files.Require(rc!=15,"Этот DoH уже назначен другому адаптеру через LiveDPI.");
            Files.Require(rc!=13,"Для этого IP в Windows зарегистрирован другой шаблон DoH.");
            Files.Require(rc==0,"Windows не применила DNS. Проверьте адаптер и права.");
        }
    }
}
}
