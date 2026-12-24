using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;

namespace ShiQi
{
partial class MainWin
{
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static string BrowserVersion()
    {
        return CoreWebView2Environment.GetAvailableBrowserVersionString(null);
    }
    static bool RuntimeReady()
    {
        try
        {
            string dir=Path.GetDirectoryName(Desk.Exe);
            return File.Exists(Path.Combine(dir,"Microsoft.Web.WebView2.Wpf.dll")) &&
                File.Exists(Path.Combine(dir,"Microsoft.Web.WebView2.Core.dll")) &&
                !string.IsNullOrWhiteSpace(BrowserVersion());
        }
        catch(Exception){return false;}
    }
    static bool CliReady(string path)
    {
        try{return File.Exists(Client.Find(path));}catch(Exception){return false;}
    }
    static bool CanStore()
    {
        try
        {
            using(var s=new FileStream(Path.Combine(U.Root,Guid.NewGuid().ToString("N")+".tmp"),
                FileMode.CreateNew,FileAccess.Write,FileShare.None,512,FileOptions.DeleteOnClose))
            {s.WriteByte(1);s.Flush(true);}
            return true;
        }
        catch(Exception){return false;}
    }
    void EnvironmentPanel(TextBox path)
    {
        var state=Txt("",13,Ink);
        var install=Btn("获取 WebView2",()=>Desk.Open("https://developer.microsoft.com/microsoft-edge/webview2/"),Soft,Blue);
        Action refresh=()=>{
            bool web=RuntimeReady(),cli=CliReady(path.Text),write=CanStore();
            state.Text=(web?"内置浏览器可用":"内置网页不可用，请完整解压并安装 WebView2")+
                "  ·  "+(cli?"已找到 Codex CLI":"未找到 Codex CLI，请安装或指定路径")+"  ·  "+(write?"配置可写":"配置不可写");
            state.Foreground=B(web&&cli&&write?Teal:Red);
            install.Visibility=web?Visibility.Collapsed:Visibility.Visible;
        };
        refresh();
        Add(Box(Row(V(Txt("运行环境",15,Ink,true),Pad(state,0,5)),H(install,Pad(Btn("重新检测",refresh),6)))));
    }
}
}
