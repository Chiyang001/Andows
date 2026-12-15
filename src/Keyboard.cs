using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

namespace Andows {
    internal static partial class Engine {
        const string KeyboardId="top.andows.input/.Keyboard";
        const string ReadKeyboard="settings get secure default_input_method";
        static string AndroidKeyboardChoice {get{return Path.Combine(Data,"AndowsCore.android-keyboard");}}

        internal static bool FactoryKeyboard(string id){
            return id=="" || id=="null" ||
                   id=="com.sohu.inputmethod.sogou.chuizi/com.sohu.inputmethod.sogou.SogouIME" ||
                   id.StartsWith("com.android.inputmethod.latin/",StringComparison.Ordinal) ||
                   id.StartsWith("com.google.android.inputmethod.latin/",StringComparison.Ordinal);
        }

        // Android 15 resets its keyboard to the factory IME at cold boot even
        // when our IME remains enabled. Record the user's choice before shutdown.
        static void RememberCoreKeyboard(string serial){
            try{
                string id=Run(Adb,"-s "+serial+" shell "+ReadKeyboard,3000);
                if(id.Contains("/") && !id.Contains("\n"))WritePreference(AndroidKeyboardChoice,id!=KeyboardId);
            }catch(Exception ex){Log("未能记录输入法选择 "+ex.GetType().Name);}
        }

        // Called under the device operation lock. Never switch a live editor.
        static void PrepareKeyboard(bool coldCore=false){
            try{
                string stamp=Path.Combine(Data,Profile+".input.sha256");
                string path=Path.Combine(Data,"input.apk");
                byte[] bytes;
                using(var source=typeof(Engine).Assembly.GetManifestResourceStream("input.apk"))
                using(var buffer=new MemoryStream()){source.CopyTo(buffer);bytes=buffer.ToArray();}
                string digest;
                using(var sha=SHA256.Create())digest=BitConverter.ToString(sha.ComputeHash(bytes));
                bool installed=Shell("pm path top.andows.input").StartsWith("package:",StringComparison.Ordinal);
                bool first=!installed || !File.Exists(stamp);
                bool update=first || File.ReadAllText(stamp)!=digest;
                if(!update && !coldCore)return;
                string previous=Shell(ReadKeyboard);
                if(update){
                    File.WriteAllBytes(path,bytes);
                    if(!Cmd("install "+(current==Guest.Core?"--user 0 ":"")+"--no-incremental -r "+Quote(path),60000).Contains("Success")){
                        Log("电脑输入法安装失败，保留当前安卓键盘。");
                        return;
                    }
                }
                bool restore=coldCore && !File.Exists(AndroidKeyboardChoice) && previous!=KeyboardId &&
                    Shell("ime list -s").Contains(KeyboardId);
                if((first || restore) && FactoryKeyboard(previous)){
                    for(int i=0;i<5;i++){
                        Shell("ime enable --user 0 "+KeyboardId+" && ime set --user 0 "+KeyboardId);
                        if(Shell(ReadKeyboard)==KeyboardId)break;
                        if(i==4){Log("电脑输入法尚未就绪，下次启动时重试。");return;}
                        Thread.Sleep(250);
                    }
                }
                if(update)File.WriteAllText(stamp,digest);
            }catch(Exception ex){
                Log("电脑输入法初始化失败，保留当前安卓键盘。"+ex.GetType().Name);
            }
        }
    }
}
