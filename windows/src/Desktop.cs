using System;
using System.Diagnostics;
using System.IO;

namespace ShiQi
{
static class CodexDesktop
{
    internal static bool IsApp(string path,bool hasWindow,string product)
    {
        if(String.IsNullOrEmpty(path))return false;
        string file=Path.GetFileName(path).ToLowerInvariant();
        if(file!="codex.exe" && file!="chatgpt.exe")return false;
        string folder=Path.GetDirectoryName(path).ToLowerInvariant();
        if(folder.Contains(@"\openai.codex_") && folder.EndsWith(@"\app"))return true;
        if(file!="codex.exe" || folder.EndsWith(@"\bin") || folder.Contains(@"\bin\") ||
            folder.Contains(@"\resources") || folder.Contains(@"\node_modules\"))return false;
        return hasWindow && (folder.EndsWith(@"\codex") || String.Equals(product,"Codex",StringComparison.OrdinalIgnoreCase));
    }
    public static bool Running()
    {
        try
        {
            int session;
            using(var self=Process.GetCurrentProcess())session=self.SessionId;
            foreach(string name in new[]{"ChatGPT","Codex"})
            {
                bool found=false;
                foreach(var process in Process.GetProcessesByName(name))
                using(process)
                {
                    try
                    {
                        if(found||process.SessionId!=session||process.HasExited)continue;
                        string path=process.MainModule.FileName;
                        if(IsApp(path,false,""))found=true;
                        else if(name=="Codex" && process.MainWindowHandle!=IntPtr.Zero)
                            found=IsApp(path,true,FileVersionInfo.GetVersionInfo(path).ProductName);
                    }
                    catch(Exception) { } // A process may have just exited.
                }
                if(found)return true;
            }
        }
        catch(Exception) { }
        return false;
    }
}
}
