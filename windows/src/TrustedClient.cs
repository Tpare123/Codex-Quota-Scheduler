using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace ShiQi
{
    static class TrustedClient
    {
        [StructLayout(LayoutKind.Sequential)]
        struct FileInfoW { public uint size; public IntPtr path,file,subject; }
        [StructLayout(LayoutKind.Sequential)]
        struct TrustData
        {
            public uint size;
            public IntPtr callback,sip;
            public uint ui,revocation,choice;
            public IntPtr file;
            public uint action;
            public IntPtr state,url;
            public uint flags,context;
            public IntPtr settings;
        }
        [DllImport("wintrust.dll",ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int WinVerifyTrust(IntPtr hwnd,ref Guid policy,ref TrustData data);
        internal static bool Valid(string path)
        {
            try
            {
#if SHIQI_TESTS
                if(path==Desk.Exe)return true; // Tests.exe hosts the in-process protocol fixture as a child.
#endif
                if(string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) ||
                   path.StartsWith(@"\\") || !Path.GetFileName(path).Equals("codex.exe",StringComparison.OrdinalIgnoreCase) ||
                   !File.Exists(path))return false;
                using(var handle=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    var policy=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                    var file=new FileInfoW{size=(uint)Marshal.SizeOf(typeof(FileInfoW))};
                    var data=new TrustData{size=(uint)Marshal.SizeOf(typeof(TrustData)),ui=2,choice=1,flags=0x1000};
                    try
                    {
                        file.path=Marshal.StringToHGlobalUni(path);
                        data.file=Marshal.AllocHGlobal((int)file.size);
                        Marshal.StructureToPtr(file,data.file,false);
                        if(WinVerifyTrust(new IntPtr(-1),ref policy,ref data)!=0)return false;
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(data.file);
                        Marshal.FreeHGlobal(file.path);
                    }
                    using(var signer=X509Certificate.CreateFromSignedFile(path))
                        return signer.Subject.StartsWith("CN=\"OpenAI OpCo, LLC\", O=\"OpenAI OpCo, LLC\",",StringComparison.Ordinal);
                }
            }
            catch(Exception){return false;}
        }
        internal static void Launch(Process process)
        {
            var path=process.StartInfo.FileName;
            // Keep the executable locked from the final verification through CreateProcess.
            using(var locked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(!Valid(path))throw new Rule("Codex 签名或发布者无法验证，已取消启动。");
                process.Start();
            }
        }
    }
}
