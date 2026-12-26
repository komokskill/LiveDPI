using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Management;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;

namespace LiveDPI {
static class Device {
    static readonly Lazy<byte[]> hardware=new Lazy<byte[]>(Fingerprint);
    static byte[] Fingerprint(){
        using(var query=new ManagementObjectSearcher("SELECT UUID FROM Win32_ComputerSystemProduct"))
        using(var rows=query.Get()){
            foreach(ManagementObject row in rows){
                Guid id;
                if(Guid.TryParse(Convert.ToString(row["UUID"]),out id) && id!=Guid.Empty && id.ToByteArray().Any(b=>b!=255)){
                    using(var sha=SHA256.Create())return sha.ComputeHash(Encoding.UTF8.GetBytes("LiveDPI.device.v1/"+id.ToString("N")));
                }
            }
        }
        throw new InvalidOperationException("Не удалось определить аппаратный UUID.");
    }
    static byte[] Entropy(string name){
        using(var sha=SHA256.Create())return sha.ComputeHash(hardware.Value.Concat(Encoding.UTF8.GetBytes(name)).ToArray());
    }
    public static string Root;
    public static string User;
    public static void Initialize(){
#if CHECK
        Root=Path.Combine(Path.GetDirectoryName(Files.Data),Path.GetFileName(Files.Data)+"-device");
        Directory.CreateDirectory(Root);
#else
        Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"LiveDPI");
        var acl=new DirectorySecurity();
        acl.SetAccessRuleProtection(true,false);
        foreach(var type in new[]{WellKnownSidType.BuiltinAdministratorsSid,WellKnownSidType.LocalSystemSid})
            acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(type,null),FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        if(!Directory.Exists(Root))Directory.CreateDirectory(Root,acl);
        Files.Require((File.GetAttributes(Root)&FileAttributes.ReparsePoint)==0,"Неверная папка данных.");
        var owner=Directory.GetAccessControl(Root).GetOwner(typeof(SecurityIdentifier));
        Files.Require(owner.Equals(WindowsIdentity.GetCurrent().User) || owner.Equals(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null)) || owner.Equals(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null)),"Неверный владелец папки данных.");
        Directory.SetAccessControl(Root,acl);
#endif
        User=Path.Combine(Root,WindowsIdentity.GetCurrent().User.Value);
        Directory.CreateDirectory(User);
        Files.Require((File.GetAttributes(User)&FileAttributes.ReparsePoint)==0,"Неверная папка профиля.");
        if(File.Exists(Files.Private("migration.done")))return;
        foreach(var file in Directory.GetFiles(Files.Data,"*.bin")){
            string name=Path.GetFileName(file);
            if(name!="settings.bin" && name!="tg.bin" && !name.StartsWith("dns-"))continue;
            if(File.Exists(Path.Combine(User,name)))continue;
            try{Files.Save(name,Files.Read(file));}catch(CryptographicException){}
        }
        Files.Save("migration.done","3.1");
    }
    public static string Decode(string path,string name,bool machine){
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),Entropy(name),
            machine?DataProtectionScope.LocalMachine:DataProtectionScope.CurrentUser));
    }
    public static void Write(string path,string name,string text,bool machine){
        Files.Atomic(path,ProtectedData.Protect(Encoding.UTF8.GetBytes(text),Entropy(name),
            machine?DataProtectionScope.LocalMachine:DataProtectionScope.CurrentUser));
    }
}

// Calendar periods are local, monotonically increasing, including across a year boundary.
sealed class Ledger {
    public const long Limit=30000000000L;
    long used,reserved;
    readonly object gate=new object();
    readonly string file,name;
    readonly Func<DateTime> clock;
    int period;
    public volatile bool Fault;
    public long Used {get{lock(gate){Roll();return used;}}}
    static int Month(DateTime t){return t.Year*100+t.Month;}
    public Ledger(string key,Func<DateTime> now=null){
        name=key;file=Path.Combine(Device.Root,key);
        clock=now??(()=>DateTime.Now);
        period=Month(clock());
        try{
            if(File.Exists(file)){
                var fields=Device.Decode(file,key,true).Split('|');
                if(fields.Length!=2)throw new FormatException();
                period=Int32.Parse(fields[0]);
                used=reserved=Int64.Parse(fields[1]);
                if(used<0 || used>Limit || period%100<1 || period%100>12)throw new FormatException();
                Roll();
            }else{
                string legacy=Files.Local(key);
                if(File.Exists(legacy) && Month(File.GetLastWriteTime(legacy))==period)
                    used=Math.Min(Limit,Math.Max(0,Int64.Parse(Files.Read(legacy))));
                Store(used);
            }
        }catch{Fault=true;}
    }
    void Roll(){
        int next=Month(clock());
        if(!Fault && next>period){
            period=next;used=0;Store(0);
        }
    }
    void Store(long value){
        try{Device.Write(file,name,period+"|"+value,true);reserved=value;}
        catch{Fault=true;}
    }
    public int Charge(int n){
        lock(gate){
            Roll();
            if(Fault || n<=0)return 0;
            int count=(int)Math.Min(n,Limit-used);
            if(used+count>reserved) Store(Math.Min(Limit,used+Math.Max(1048576,count)));
            if(Fault)return 0;
            used+=count;
            return count;
        }
    }
    public void Settle(){lock(gate){Roll();if(!Fault && reserved!=used)Store(used);}}
}
}
