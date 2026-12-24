using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace ShiQi
{
    // Keep this identity stable across versions, install paths and launchers.
    public static class TaskbarIdentity
    {
        public const string Id = "ShiQi.QuotaScheduler.Desktop";
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string name);
        [DllImport("shell32.dll")]
        static extern int GetCurrentProcessExplicitAppUserModelID(out IntPtr name);
        [DllImport("shell32.dll")]
        static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, out Properties store);
        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PropValue value);

        [StructLayout(LayoutKind.Sequential,Pack=4)]
        struct Key { public Guid Format; public uint Index; }
        [StructLayout(LayoutKind.Sequential)]
        struct PropValue
        {
            public ushort Type,Reserved1,Reserved2,Reserved3;
            public IntPtr Data,Other;
        }
        static Key appId = new Key { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Index = 5 };
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Properties
        {
            void GetCount(out uint count);
            void GetAt(uint index,out Key key);
            void GetValue(ref Key key,out PropValue value);
            void SetValue(ref Key key,ref PropValue value);
            void Commit();
        }
        public static void Initialize()
        {
            Marshal.ThrowExceptionForHR(SetCurrentProcessExplicitAppUserModelID(Id));
        }
        public static string ProcessId()
        {
            IntPtr s;
            Marshal.ThrowExceptionForHR(GetCurrentProcessExplicitAppUserModelID(out s));
            try { return Marshal.PtrToStringUni(s); }
            finally { Marshal.FreeCoTaskMem(s); }
        }
        static Properties ForWindow(IntPtr handle)
        {
            var id = typeof(Properties).GUID;
            Properties props;
            Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(handle,ref id,out props));
            return props;
        }
        static void Write(Properties props,bool remove)
        {
            PropValue v = new PropValue();
            if (!remove)
            {
                v.Type = 31; // VT_LPWSTR
                v.Data = Marshal.StringToCoTaskMemUni(Id);
            }
            try { props.SetValue(ref appId,ref v); }
            finally { PropVariantClear(ref v); }
        }
        static string Read(Properties props)
        {
            PropValue v;
            props.GetValue(ref appId,out v);
            try { return v.Type==31 ? Marshal.PtrToStringUni(v.Data) : ""; }
            finally { PropVariantClear(ref v); }
        }
        public static void SetWindow(IntPtr handle,bool remove)
        {
            var props=ForWindow(handle);
            try { Write(props,remove); }
            finally { Marshal.ReleaseComObject(props); }
        }
        public static string ReadWindow(IntPtr handle)
        {
            var props=ForWindow(handle);
            try { return Read(props); }
            finally { Marshal.ReleaseComObject(props); }
        }
        // Only the explicit shortcut setup tool calls this. App startup never changes user links.
        public static string Shortcut(string path,bool update)
        {
            var type=Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046"));
            object link=Activator.CreateInstance(type);
            try
            {
                IPersistFile file=(IPersistFile)link;
                file.Load(path,update?2:0);
                var props=(Properties)link;
                if(update)
                {
                    Write(props,false);
                    props.Commit();
                    file.Save(path,true);
                }
                return Read(props);
            }
            finally { Marshal.ReleaseComObject(link); }
        }
    }
}
