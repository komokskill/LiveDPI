using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace LiveDPI {
class Node {
    public string id {get;set;}
    public string server {get;set;}
    public string sni {get;set;}
    public string key {get;set;}
    public string sid {get;set;}
    public string flow {get;set;}
    public string country="";
    public string security="reality",network="tcp",fp="firefox",path="/",host="",service="",spx="/";
    public int port=443;
    // Public presets ship with the decryption material. Never package personal credentials.
    public static Node[] Load(){
        using(var stream=typeof(Node).Assembly.GetManifestResourceStream("public-presets")){
            Files.Require(stream!=null,"Для встроенных серверов нужна полная сборка LiveDPI.");
            using(var reader=new BinaryReader(stream))
            using(var aes=System.Security.Cryptography.Aes.Create()){
                aes.Key=reader.ReadBytes(32);
                aes.IV=reader.ReadBytes(16);
                var payload=reader.ReadBytes((int)stream.Length-48);
                using(var decoder=aes.CreateDecryptor()){
                    var decoded=decoder.TransformFinalBlock(payload,0,payload.Length);
                    try{
                        var servers=Files.Parse<Node[]>(Encoding.UTF8.GetString(decoded));
                        Files.Require(servers.Length==3,"Неверный комплект серверов.");
                        return servers;
                    }finally{Array.Clear(decoded,0,decoded.Length);}
                }
            }
        }
    }
    public static Node Parse(string raw,string flag){
        Files.Require(!String.IsNullOrEmpty(raw)&&raw.Length<8192 && raw.Trim().StartsWith("vless://",StringComparison.OrdinalIgnoreCase),
            "Нужна одна конфигурация vless://. Ссылки подписок не поддерживаются.");
        Files.Require(flag!=null && Regex.IsMatch(flag,"^[A-Z]{2}$"),"Выберите страну.");
        Uri u;Guid uuid;
        raw=raw.Trim();
        Files.Require(!Regex.IsMatch(raw,@"[\r\n]") && Uri.TryCreate(raw,UriKind.Absolute,out u),"Проверьте ссылку VLESS.");
        u=new Uri(raw);
        if(!Guid.TryParse(u.UserInfo,out uuid) || u.Port<1 || u.Host.Length==0 || u.AbsolutePath!="/")
            throw new InvalidOperationException("Проверьте UUID, адрес и порт VLESS.");
        var q=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var part in u.Query.TrimStart('?').Split('&')){
            int eq=part.IndexOf('=');
            if(eq<1)continue;
            string k=Uri.UnescapeDataString(part.Substring(0,eq)),v=Uri.UnescapeDataString(part.Substring(eq+1));
            Files.Require(!v.Any(Char.IsControl) && !q.ContainsKey(k),"Повторяющийся или некорректный параметр.");
            q[k]=v;
        }
        Func<string,string,string> get=(k,d)=>q.ContainsKey(k)?q[k]:d;
        var n=new Node {country=flag,server=u.IdnHost,port=u.Port,id=uuid.ToString(),
            network=get("type","tcp").ToLowerInvariant(),security=get("security","none").ToLowerInvariant(),
            sni=get("sni",get("host",u.IdnHost)),fp=get("fp","chrome"),key=get("pbk",""),sid=get("sid",""),
            flow=get("flow",""),path=get("path","/"),host=get("host",""),service=get("serviceName",""),spx=get("spx","/")};
        if(n.network=="raw")n.network="tcp";
        Files.Require(new[]{"tcp","ws","grpc"}.Contains(n.network) && get("headerType","none")=="none" && get("encryption","none")=="none",
            "Поддерживаются TCP, WebSocket и gRPC с encryption=none.");
        Files.Require(n.security=="tls"||n.security=="reality","Нужен VLESS с TLS или REALITY.");
        Files.Require(!String.IsNullOrEmpty(n.sni) && new[]{"0","false"}.Contains(get("allowInsecure","0").ToLowerInvariant()) && new[]{"0","false"}.Contains(get("insecure","0").ToLowerInvariant()),"Нужны SNI и проверка сертификата.");
        Files.Require(n.flow=="" || (n.flow=="xtls-rprx-vision" && n.network=="tcp"),"Этот flow не поддерживается.");
        if(n.security=="reality")Files.Require(Regex.IsMatch(n.key,@"^[A-Za-z0-9_-]{43}$") && Regex.IsMatch(n.sid,@"^(?:[0-9a-fA-F]{2}){0,8}$"),"Проверьте ключ и Short ID REALITY.");
        return n;
    }
}

static class Profiles {
    public const int Max=10;
    static List<Node> extra=new List<Node>();
    static readonly string[] builtins={"DE","FI","PL"};
    public static int Count {get{return 3+extra.Count;}}
    public static string[] Flags {get{return builtins.Concat(extra.Select(n=>n.country)).ToArray();}}
    public static void Restore(){
        if(File.Exists(Files.Private("custom.bin")))extra=Files.Parse<List<Node>>(Files.Load("custom.bin"));
        Files.Require(extra!=null && extra.Count<=Max-3,"Некорректный список серверов.");
    }
    public static Node Get(int index){
        Files.Require(index>=0 && index<Count,"Выберите сервер.");
        return index<3?Node.Load()[index]:extra[index-3];
    }
    public static void Add(Node node){
        Files.Require(Count<Max,"Можно добавить до 10 профилей вместе со встроенными.");
        Files.Require(!extra.Any(x=>Files.Json(x)==Files.Json(node)),"Этот профиль уже добавлен.");
        var updated=new List<Node>(extra){node};
        Files.Save("custom.bin",Files.Json(updated));extra=updated;
    }
    public static void Remove(int index){
        Files.Require(index>=3 && index<Count,"Можно удалить только свой профиль.");
        var updated=new List<Node>(extra);updated.RemoveAt(index-3);
        Files.Save("custom.bin",Files.Json(updated));extra=updated;
    }
}
}
