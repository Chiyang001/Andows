using System;
using System.IO;
using System.Linq;
using Andows;

// Only the operating-system side effects are simulated. File validation and recovery
// use the release helper's complete embedded payload in an isolated directory.
internal sealed class TestHost : CoreSupport.ISystem {
    public bool NativeX64 {get;set;}
    public string Server {get;set;}
    public string Driver {get;set;}
    public bool DriverKey {get;set;}
    readonly string root;
    HostStep fail,skip;
    string calls="";
    TestHost(string folder){
        root=folder;
        NativeX64=true;
        Server=Driver="";
    }
    public int Register(HostStep step,string folder){
        calls+=step+" ";
        if(step==fail)return SharedHost.Result(step,5);
        if(step==skip)return 0;
        if(step==HostStep.Server)Server=Path.Combine(folder,SharedHost.Service);
        if(step==HostStep.Driver){
            if(!File.Exists(Path.Combine(folder,"SUPInstall.exe")))throw new Exception("Missing driver installer");
            DriverKey=true;
            Driver=Path.Combine(folder,SharedHost.Driver);
        }
        return 0;
    }
    void Run(HostStep expected,string order){
        calls="";
        int code=CoreSupport.Install(root,this);
        if((code>>16)!=(int)expected || calls.Trim()!=order)
            throw new Exception(Path.GetFileName(root)+" expected "+expected+" got "+code+" "+SharedHost.Message(code)+" calls="+calls);
        if(expected==HostStep.Success){
            if(!File.Exists(Server) || !File.Exists(Driver) ||
               Directory.GetFiles(Path.GetDirectoryName(Server)).Length!=81 ||
               Directory.GetFiles(Path.GetDirectoryName(Driver)).Length!=56)throw new Exception("Incomplete payload");
        }
    }
    static void CopyFiles(string src,string dst){
        Directory.CreateDirectory(dst);
        foreach(string path in Directory.GetFiles(src))
            File.Copy(path,Path.Combine(dst,Path.GetFileName(path)));
    }
    static void Main(string[] args){
        var work=args[0];
        const string all="Server Class Proxy Driver",resume="Class Proxy Driver";
        var clean=new TestHost(Path.Combine(work,"clean"));
        clean.Run(HostStep.Success,all);
        clean.Run(HostStep.Success,"");
        if(args.Length>1){
            var original=new TestHost(Path.Combine(work,"original-release"));
            CopyFiles(Path.Combine(args[1],"Hypervisor"),Path.Combine(original.root,"Hypervisor"));
            original.Run(HostStep.Success,all);
            Console.WriteLine("Recovered the original 0.2.0 B fixture");
        }
        foreach(var stage in new[]{HostStep.Server,HostStep.Class,HostStep.Proxy,HostStep.Driver}){
            var state=new TestHost(Path.Combine(work,stage.ToString())){fail=stage};
            state.Run(stage,all.Substring(0,all.IndexOf(stage.ToString(),StringComparison.Ordinal)+stage.ToString().Length));
            if(stage==HostStep.Server && Directory.Exists(Path.Combine(state.root,"LoadedDrivers")))
                throw new Exception("Driver files deployed before service registration");
            state.fail=HostStep.Success;
            state.Run(HostStep.Success,stage==HostStep.Server?all:resume);
            Console.WriteLine("Recovered after "+stage+" failure");
        }
        var partial=new TestHost(Path.Combine(work,"partial"));
        var hv=Path.Combine(partial.root,"Hypervisor");
        Directory.CreateDirectory(hv);
        string exe=Path.Combine(hv,SharedHost.Service);
        File.Copy(clean.Server,exe);
        var before=File.GetLastWriteTimeUtc(exe);
        partial.Run(HostStep.Success,all);
        if(File.GetLastWriteTimeUtc(exe)!=before)throw new Exception("Overwrote existing file");

        var conflict=new TestHost(Path.Combine(work,"conflict"));
        string wrong=Path.Combine(conflict.root,"LoadedDrivers");
        Directory.CreateDirectory(wrong);
        var stale=Path.Combine(wrong,SharedHost.Driver);
        File.WriteAllText(stale,"foreign driver");
        conflict.Run(HostStep.Mismatch,"");
        if(File.ReadAllText(stale)!="foreign driver" || Directory.Exists(Path.Combine(conflict.root,"Hypervisor")))
            throw new Exception("Preflight modified files");
        var extra=new TestHost(Path.Combine(work,"extra"));
        string existing=Path.Combine(extra.root,"Hypervisor");
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing,"unknown.dll"),"sample");
        extra.Run(HostStep.Mismatch,"");
        new TestHost(Path.Combine(work,"other")){Server="other.exe"}.Run(HostStep.OtherPath,"");
        new TestHost(Path.Combine(work,"otherDriver")){DriverKey=true}.Run(HostStep.OtherPath,"");
        new TestHost(Path.Combine(work,"arm")){NativeX64=false}.Run(HostStep.Unsupported,"");
        new TestHost(Path.Combine(work,"missingCOM")){skip=HostStep.Server}.Run(HostStep.ServiceCheck,"Server Class Proxy");
        new TestHost(Path.Combine(work,"missingDriver")){skip=HostStep.Driver}.Run(HostStep.DriverCheck,all);
        Console.WriteLine("Clean install, no-op retry, partial files, conflicts, native platform and postconditions passed");
    }
}
