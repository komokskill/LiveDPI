using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
namespace LiveDPI {
class Running {
    public string name,exe;
    public int pid,count;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder name,ref int length);
    [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(int access,bool inherit,int id);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
    public static string PathFor(int pid){
        IntPtr handle=OpenProcess(0x1000,false,pid);
        if(handle==IntPtr.Zero)return null;
        try{
            var b=new StringBuilder(2048);int len=b.Capacity;
            return QueryFullProcessImageName(handle,0,b,ref len)?b.ToString():null;
        }finally{CloseHandle(handle);}
    }
    public static Running[] Snapshot(){
        var rows=new Dictionary<string,Running>(StringComparer.OrdinalIgnoreCase);
        int session=Process.GetCurrentProcess().SessionId;
        foreach(var p in Process.GetProcesses())using(p){
            try{
                if(p.SessionId!=session)continue;
                string path=PathFor(p.Id);
                if(path==null||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||path.StartsWith(Files.Root,StringComparison.OrdinalIgnoreCase))continue;
                if(rows.ContainsKey(path)){rows[path].count++;continue;}
                rows.Add(path,new Running{name=Path.GetFileNameWithoutExtension(path),exe=path,pid=p.Id,count=1});
            }catch{}
        }
        return rows.Values.OrderBy(r=>r.name,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
    public static void Flush(){
        using(var c=new Child(Path.Combine(Environment.SystemDirectory,"ipconfig.exe"),"/flushdns"))
            Files.Require(c.Wait(8000)==0,"Не удалось очистить кэш DNS.");
    }
    public static string RobloxFile(bool studio){
        var name=studio?"RobloxStudioBeta":"RobloxPlayerBeta";
        string[] dirs={Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)};
        var file=dirs.Select(root=>Path.Combine(root,@"Roblox\Versions")).Where(Directory.Exists)
            .SelectMany(d=>Directory.GetDirectories(d,"version-*")).Select(d=>Path.Combine(d,name+".exe"))
            .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        Files.Require(file!=null,"Установка Roblox не найдена.");
        return file;
    }
    public static void Restart(bool studio,CancellationToken cancel){
        string file=RobloxFile(studio);
        var name=Path.GetFileNameWithoutExtension(file);
        // Verify the publisher before closing any windows. Never force-close Studio.
        var script="$ErrorActionPreference='Stop'; $p=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('"+
            Convert.ToBase64String(Encoding.UTF8.GetBytes(file))+"')); $s=Get-AuthenticodeSignature -LiteralPath $p; if($s.Status -ne 'Valid' -or $s.SignerCertificate.Subject -notlike 'CN=Roblox Corporation,*'){exit 1}";
        using(var c=new Child(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script))))
            Files.Require(c.Wait(16000)==0,"Не удалось подтвердить подпись Roblox.");
        var running=Process.GetProcessesByName(name).Where(p=>p.SessionId==Process.GetCurrentProcess().SessionId).ToArray();
        try{
            cancel.ThrowIfCancellationRequested();
            foreach(var p in running)if(!p.HasExited)Files.Require(p.CloseMainWindow() || p.HasExited,"Закройте окно Roblox вручную.");
            var sw=Stopwatch.StartNew();
            while(running.Any(p=>!p.HasExited)){
                cancel.ThrowIfCancellationRequested();
                Files.Require(sw.ElapsedMilliseconds<25000,"Окно осталось открытым. Проверьте запрос сохранения в Roblox.");
                Thread.Sleep(150);
            }
            cancel.ThrowIfCancellationRequested();
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+file+"\""){UseShellExecute=false});
        }finally{foreach(var p in running)p.Dispose();}
    }
}
}
