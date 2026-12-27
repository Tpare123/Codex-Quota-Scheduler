using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;

namespace ShiQi {
static class Storage {
    const string Key=@"Software\ShiQi\QuotaScheduler";
    public static string DefaultParent(){
        var path=AppDomain.CurrentDomain.BaseDirectory;
        var system=Path.GetPathRoot(Environment.SystemDirectory);
        if(!path.StartsWith(system,StringComparison.OrdinalIgnoreCase) &&
           !path.StartsWith(Path.GetTempPath(),StringComparison.OrdinalIgnoreCase) && Writable(path)) return path;
        foreach(var disk in DriveInfo.GetDrives()){
            try{
                if(disk.DriveType!=DriveType.Fixed || !disk.IsReady || disk.Name==system)continue;
                var folder=Path.Combine(disk.Name,"Codex额度调度器");
                Directory.CreateDirectory(folder);
                if(Writable(folder))return folder;
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }
    static bool Writable(string dir){
        try{
            using(var f=new FileStream(Path.Combine(dir,Guid.NewGuid().ToString("N")),FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose))return true;
        }catch{return false;}
    }
    public static void Request(string parent){
        if(!Directory.Exists(parent)||!Writable(parent))throw new Rule("请选择可写的本地文件夹");
        using(var k=Registry.CurrentUser.CreateSubKey(Key))k.SetValue("Next",Path.GetFullPath(parent));
    }
    static string Digest(string path){
        using(var h=SHA256.Create())using(var f=File.OpenRead(path))return Convert.ToBase64String(h.ComputeHash(f));
    }
    static void CopyTree(string from,string to){
        if((File.GetAttributes(from)&FileAttributes.ReparsePoint)!=0)throw new Rule("数据包含目录链接，已停止迁移");
        Directory.CreateDirectory(to);
        foreach(var file in Directory.GetFiles(from)){
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new Rule("数据包含文件链接，已停止迁移");
            var output=Path.Combine(to,Path.GetFileName(file));
            File.Copy(file,output,false);
            if(Digest(file)!=Digest(output))throw new IOException("数据校验失败");
        }
        foreach(var dir in Directory.GetDirectories(from))CopyTree(dir,Path.Combine(to,Path.GetFileName(dir)));
    }
    internal static string Transfer(string old,string parent){
        var drive=new DriveInfo(Path.GetPathRoot(parent));
        if(!Directory.Exists(parent)||drive.DriveType!=DriveType.Fixed||!Writable(parent))
            throw new Rule("请使用可写的本地固定磁盘");
        var sid=WindowsIdentity.GetCurrent().User;
        string dest=Path.Combine(parent,"调度器数据-"+U.Hash(sid.Value).Substring(0,8));
        if(String.Equals(dest,old,StringComparison.OrdinalIgnoreCase))return old;
        if(dest.StartsWith(old.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new Rule("不能迁入当前数据目录内部");
        if(Directory.Exists(dest)||File.Exists(dest))dest+="-"+Guid.NewGuid().ToString("N").Substring(0,8);
        var acl=new DirectorySecurity();
        acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        Directory.CreateDirectory(dest,acl);
        if(!Directory.GetAccessControl(dest).AreAccessRulesProtected)throw new Rule("无法保护此目录，请选择 NTFS 磁盘");
        if(Directory.Exists(old))CopyTree(old,dest);
        File.WriteAllText(Path.Combine(dest,"目录说明.txt"),
            "settings.json 与备份：账号、计划、队列和记录。\r\nweb-profiles：网页登录资料和缓存。mobile：配对。cloud-outbox：防重复提交。accounts：自建登录目录。\r\n请勿分享或随软件打包。更换位置请用偏好设置。");
        return dest;
    }
    public static void Open(){
        using(var k=Registry.CurrentUser.CreateSubKey(Key)){
            var old=k.GetValue("Root") as string;
            if(old!=null && (!Directory.Exists(old)||!Writable(old)))throw new Rule("数据目录不可用，请恢复位置后重试："+old);
            var next=k.GetValue("Next") as string;
            if(old!=null && next==null){U.Root=old;return;}
            var source=old??U.Root;
            try{
                var dest=Transfer(source,next??DefaultParent());
                U.Root=dest;
                var cfg=Config.Load();
                foreach(var profile in cfg.Accounts){
                    if(profile.Home.StartsWith(Path.Combine(source,"accounts")+"\\",StringComparison.OrdinalIgnoreCase))
                        profile.Home=dest+profile.Home.Substring(source.Length);
                }
                cfg.Save();
                k.SetValue("Root",dest);
            }catch(Exception err){
                U.Root=source;
                if(!Directory.Exists(source))throw;
                System.Windows.MessageBox.Show("迁移未完成，仍使用原数据。请在偏好设置重试。\n"+err.Message,U.Title);
            }
            finally{if(next!=null)k.DeleteValue("Next",false);}
        }
    }
}
}
