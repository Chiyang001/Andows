using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;

namespace Andows {
    internal static class Taskbar {
        [StructLayout(LayoutKind.Sequential,Pack=4)]
        struct PropertyKey {
            public Guid Format;
            public uint Id;
            public PropertyKey(uint id){Format=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");Id=id;}
        }
        [StructLayout(LayoutKind.Explicit,Size=24)]
        struct Value {
            [FieldOffset(0)] public ushort Type;
            [FieldOffset(8)] public IntPtr Text;
        }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore {
            void GetCount(out uint count);
            void GetAt(uint index,out PropertyKey key);
            void GetValue(ref PropertyKey key,out Value value);
            void SetValue(ref PropertyKey key,ref Value value);
            void Commit();
        }
        [DllImport("shell32.dll",PreserveSig=false)]
        static extern void SHGetPropertyStoreForWindow(IntPtr window,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IPropertyStore store);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value value);
        [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW {
            void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int count,IntPtr data,uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription(IntPtr text,int count);
            void SetDescription(IntPtr text);
            void GetWorkingDirectory(IntPtr text,int count);
            void SetWorkingDirectory(IntPtr text);
            void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments,int count);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern void SHChangeNotify(int change,uint flags,string path,IntPtr ignored);

        internal static string Identity(string id){
            if(!Entry.ValidKey(id))throw new ArgumentException("应用标识无效");
            id=id.Replace("+",".");
            if(id.Length<=110)return "Andows.Android."+id;
            using(var sha=SHA256.Create())return "Andows.Android."+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(id))).Replace("-","");
        }
        static string Get(IPropertyStore store,uint id){
            var key=new PropertyKey(id);
            Value value;
            store.GetValue(ref key,out value);
            try{return value.Type==31?Marshal.PtrToStringUni(value.Text):null;}
            finally{PropVariantClear(ref value);}
        }
        static void Put(IPropertyStore store,uint id,string text){
            var key=new PropertyKey(id);
            var value=new Value{Type=31,Text=Marshal.StringToCoTaskMemUni(text)};
            try{store.SetValue(ref key,ref value);}finally{PropVariantClear(ref value);}
        }
        static IPropertyStore ForWindow(IntPtr window){
            Guid iid=typeof(IPropertyStore).GUID;
            IPropertyStore store;
            SHGetPropertyStoreForWindow(window,ref iid,out store);
            return store;
        }
        internal static string WindowProperty(IntPtr window,uint id){
            var store=ForWindow(window);
            try{return Get(store,id);}finally{Marshal.ReleaseComObject(store);}
        }
        internal static void Apply(IntPtr window,Entry entry){
            try{
                var store=ForWindow(window);
                try{
                    // Set the relaunch properties before the ID. Explorer reads them when grouping the window.
                    Put(store,2,"\""+Desktop.Exe+"\" --open "+entry.Key);
                    Put(store,3,(File.Exists(entry.Ico)?entry.Ico:Desktop.Exe)+",0");
                    Put(store,4,entry.Label.StartsWith("@")?"Andows · "+entry.Label:entry.Label);
                    Put(store,5,Identity(entry.Key));
                }finally{Marshal.ReleaseComObject(store);}
            }catch(Exception e){Engine.Log("任务栏 "+entry.Id+" "+e.Message);}
        }
        static object OpenLink(string path,int mode){
            object link=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
            ((IPersistFile)link).Load(path,mode);
            return link;
        }
        internal static string LinkId(string path){
            object link=OpenLink(path,0);
            try{return Get((IPropertyStore)link,5);}
            finally{Marshal.ReleaseComObject(link);}
        }
        internal static bool Matches(string path,string args){
            object link=OpenLink(path,0);
            try{
                var native=(IShellLinkW)link;
                var target=new StringBuilder(32768);
                var command=new StringBuilder(4096);
                native.GetPath(target,target.Capacity,IntPtr.Zero,0);
                native.GetArguments(command,command.Capacity);
                return String.Equals(target.ToString(),Desktop.Exe,StringComparison.OrdinalIgnoreCase) &&
                       command.ToString()==args;
            }finally{Marshal.ReleaseComObject(link);}
        }
        internal static void Stamp(Entry entry){
            object link=OpenLink(entry.Shortcut,2);
            try{
                var store=(IPropertyStore)link;
                string expected=Identity(entry.Key);
                if(Get(store,5)==expected)return;
                Put(store,5,expected);
                store.Commit();
                ((IPersistFile)link).Save(entry.Shortcut,true);
                SHChangeNotify(0x2000,5,entry.Shortcut,IntPtr.Zero);
            }finally{Marshal.ReleaseComObject(link);}
        }
        // Let scrcpy own its native window icons for its entire lifetime.
        internal static void Prepare(ProcessStartInfo start,Entry entry){
            if(!File.Exists(entry.Png))return;
            try{
                File.Copy(entry.Png,Path.Combine(entry.Folder,"scrcpy.png"),true);
                string fallback=Path.Combine(start.WorkingDirectory,"disconnected.png");
                if(File.Exists(fallback))File.Copy(fallback,Path.Combine(entry.Folder,"disconnected.png"),true);
                start.EnvironmentVariables["SCRCPY_ICON_DIR"]=entry.Folder;
            }catch(IOException ex){Engine.Log("窗口图标 "+ex.Message);}
        }
    }
}
