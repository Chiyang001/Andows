using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;

internal static class DomesticDownloads {
    const BindingFlags Static=BindingFlags.NonPublic|BindingFlags.Static;
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static long previous,transferred;
    static int prompts;
    static readonly Stopwatch watch=Stopwatch.StartNew();
    static void Status(string message){
        Console.WriteLine("{0:0.0}s {1}",watch.Elapsed.TotalSeconds,message);
    }
    static void Progress(long done,long total,double rate){
        Check(done>=0 && done<=total && rate>=0,"progress");
        if(total==0){transferred+=previous;previous=0;return;}
        if(done==total || done-previous>=128*1048576L){
            if(done!=previous)Status(String.Format("{0:0.0}% {1:0.0} MiB/s",done*100.0/total,rate/1048576));
            previous=done;
        }
    }
    static int Main(string[] args){
        try{
            string dir=AppDomain.CurrentDomain.BaseDirectory;
            var app=Assembly.LoadFile(Path.Combine(dir,"Andows.exe"));
            var prov=app.GetType("Andows.Provision");
            var data=Path.Combine(dir,"AndowsData");
            Check((string)app.GetType("Andows.Engine").GetField("Data").GetValue(null)==data,"test data isolation");
            string[] nodes=(string[])prov.GetField("Nodes",Static).GetValue(null);
            var range=prov.GetMethod("RangeRequest",Static);
            string[] files={"emulator-windows_x64-16970787.zip","sys-img/google_apis_playstore/x86_64-30_r10-windows.zip",
                "sys-img/google_apis_playstore/x86_64-36_r07.zip","sys-img/google_apis/x86_64-34_r14.zip"};
            foreach(var ip in nodes)foreach(var file in files){
                var r=(HttpWebRequest)range.Invoke(null,new object[]{ip,file,123L,999L});
                Check(r.RequestUri.Host==ip && r.RequestUri.Scheme=="https" && r.RequestUri.Port==443 &&
                    r.Proxy==null && !r.AllowAutoRedirect && r.Headers["Range"]=="bytes=123-999" &&
                    r.RequestUri.AbsolutePath=="/android/repository/"+file && r.ServerCertificateValidationCallback==null,"insecure request");
            }
            foreach(var pair in new[]{new[]{"192.0.2.2",files[0]},new[]{"example.org",files[1]},new[]{nodes[0],"https://example.org/file.zip"},new[]{nodes[0],"../other.zip"}}){
                try{range.Invoke(null,new object[]{pair[0],pair[1],0L,1L});throw new Exception("invalid source accepted");}
                catch(TargetInvocationException e){if(!(e.InnerException is InvalidDataException))throw;}
            }
            Status("Checked "+nodes.Length+" pinned nodes, TLS, no proxy, no redirect, ranges and address rejection");
            if(args.Length==0)return 0;
            var parts=(Array)prov.GetField("Components",Static).GetValue(null);
            prov.GetMethod("Extract",Static).Invoke(null,new object[]{parts.GetValue(0),dir,Path.Combine(data,"engine")});
            prov.GetField("Progress",Static).SetValue(null,(Action<long,long,double>)Progress);
            prov.GetField("ConfirmPlay",Static).SetValue(null,(Func<bool,bool>)(modern=>{prompts++;return true;}));
            foreach(bool modern in new[]{false,true}){
                Status(modern?"Play 36":"Play 30");
                var ensure=prov.GetMethod("EnsurePlay",Static);
                ensure.Invoke(null,new object[]{modern,(Action<string>)Status});
                ensure.Invoke(null,new object[]{modern,null});
            }
            Check(prompts==2 && transferred==456613348L+1404405641L+1924689206L,"download size or repeated prompt");
            Check(!Directory.GetFiles(Path.Combine(data,"downloads"),"*",SearchOption.AllDirectories).Any(),"unused cache files");
            Status("Verified Play 30 + 36, emulator and reuse, bytes="+transferred);
            return 0;
        }catch(Exception e){Console.WriteLine(e.GetBaseException());return 1;}
    }
}
