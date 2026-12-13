#if ONLINE
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace Andows {
    internal static partial class Provision {
        const int Block=4*1024*1024;
        static readonly string Curl=Path.Combine(Environment.SystemDirectory,"curl.exe");

        static void FetchBlock(string path,string url,long start,long end,bool ranged){
            long bytes=end-start+1;
            if(File.Exists(path) && new FileInfo(path).Length==bytes)return;
            string temp=path+".tmp";
            for(int attempt=0;attempt<4;attempt++){
                string source=url;
                if(ranged && attempt%2==1)source=url.Replace("https://dl.google.com/","https://dl-ssl.google.com/");
                string args="-q -fsSL --proto =https --proto-redir =https --connect-timeout 12 --max-time 120 "+
                    "--max-filesize "+bytes+" -H \"Accept-Encoding: identity\" -w \"%{http_code}\"";
                if(ranged)args+=" --range "+start+"-"+end;
                try{
                    string code=Engine.Run(Curl,args+" -o \""+temp+"\" "+source,125000);
                    if(code==(ranged?"206":"200") && new FileInfo(temp).Length==bytes){
                        File.Delete(path);
                        File.Move(temp,path);
                        return;
                    }
                }catch(IOException){}
                catch(System.ComponentModel.Win32Exception){throw new IOException("无法运行系统 curl.exe，请使用 Andows 离线安装包。");}
                catch(Exception e){Engine.Log("下载重试 "+e.Message);}
                Thread.Sleep(500*(attempt+1));
            }
            throw new IOException("下载中断，请检查网络后重新打开应用以续传，或使用 Andows 离线安装包。");
        }

        static void DownloadMissing(string data,Action<string> status){
            string root=Path.Combine(data,"engine");
            if(!Components.All(c=>c.Valid(root)) &&
                new DriveInfo(Path.GetPathRoot(data)).AvailableFreeSpace<10L*1024*1024*1024)
                throw new IOException("请在系统盘预留至少 13 GB 空间后重试。");
            using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("archives.txt"))){
                string line;
                while((line=reader.ReadLine())!=null){
                    var fields=line.Split(' ');
                    Part part=Components.Single(c=>c.Archive==fields[0]);
                    if(part.Valid(root))continue;
                    long length=long.Parse(fields[1]);
                    string url=fields[2];
                    string cache=Path.Combine(data,"downloads",part.Hash);
                    Directory.CreateDirectory(cache);
                    string archive=Path.Combine(cache,part.Archive);
                    bool ranged=url.StartsWith("https://dl.google.com/",StringComparison.Ordinal);
                    long step=ranged?Block:length;
                    int count=(int)((length+step-1)/step),done=0;
                    string label=part.Archive=="android.zip"?"安卓系统":part.Archive=="emulator.zip"?"模拟器":"窗口组件";
                    string[] paths=Enumerable.Range(0,count).Select(i=>archive+"."+i+".part").ToArray();
                    status("正在下载"+label);
                    Parallel.For(0,count,new ParallelOptions{MaxDegreeOfParallelism=10},i=>{
                        FetchBlock(paths[i],url,i*step,Math.Min(length,(i+1)*step)-1,ranged);
                        lock(paths){status("正在下载"+label+"  "+(++done*100/count)+"%");}
                    });
                    status("正在校验并解压"+label);
                    try{
                        using(var target=File.Create(archive))
                            foreach(var file in paths)using(var source=File.OpenRead(file))source.CopyTo(target);
                        Extract(part,cache,root);
                    }catch(InvalidDataException){
                        foreach(var file in paths)File.Delete(file);
                        throw new IOException(label+"校验失败，请重新打开应用下载，或使用离线安装包。");
                    }finally{File.Delete(archive);}
                    foreach(var file in paths)File.Delete(file);
                }
            }
            if(!Components.All(c=>c.Valid(root)))throw new IOException("运行组件不完整，请使用离线安装包。");
            SupportFiles(data,root);
        }
    }
}
#endif
