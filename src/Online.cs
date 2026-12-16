using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Andows {
    internal static partial class Provision {
        const int Block=4*1024*1024, Workers=24;
        internal static Action<long,long,double> Progress;
        static readonly string[] Nodes=Manifest("cn-nodes.txt").Select(row=>row[0]).Distinct().ToArray();

        // Only literal mainland CDN endpoints are dialled. The TLS/HTTP virtual host
        // selects a catalogue on that same endpoint. It is never a DNS fallback.
        static HttpWebRequest RangeRequest(string address,string file,long start,long end){
            IPAddress ip;
            if(!Nodes.Contains(address) || !IPAddress.TryParse(address,out ip) ||
                ip.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork || ip.ToString()!=address)
                throw new InvalidDataException("无效的国内镜像节点。");
            switch(file){
                case "emulator-windows_x64-16970787.zip":
                case "sys-img/google_apis/x86_64-34_r14.zip":
                case "sys-img/google_apis_playstore/x86_64-30_r10-windows.zip":
                case "sys-img/google_apis_playstore/x86_64-36_r07.zip":break;
                default:throw new InvalidDataException("未知的国内镜像文件。");
            }
            // The China catalogue lists the API 30 Windows ZIP but answers 404.
            // Its alternate virtual host serves that ZIP on the same China CDN.
            string site=file.EndsWith("/x86_64-30_r10-windows.zip",StringComparison.Ordinal)?"dl.google.com":"googledownloads.cn";
            var uri=new UriBuilder(Uri.UriSchemeHttps,address,443,"/android/repository/"+file).Uri;
            var request=(HttpWebRequest)WebRequest.Create(uri);
            request.Proxy=null;
            request.Host=site;
            request.ConnectionGroupName="Andows-"+site;
            request.AllowAutoRedirect=false;
            request.KeepAlive=true;
            request.ServicePoint.ConnectionLimit=8;
            request.Timeout=9500;
            request.ReadWriteTimeout=12000;
            request.UserAgent="Andows/"+typeof(Provision).Assembly.GetName().Version.ToString(3);
            request.Headers[HttpRequestHeader.AcceptEncoding]="identity";
            request.AddRange(start,end);
            return request;
        }

        static HttpWebResponse OpenRange(string address,string file,long start,long end,long total){
            var request=RangeRequest(address,file,start,end);
            HttpWebResponse response;
            try{response=(HttpWebResponse)request.GetResponse();}
            catch(WebException ex){if(ex.Response!=null)ex.Response.Dispose();throw;}
            if(response.StatusCode==HttpStatusCode.PartialContent &&
               response.Headers[HttpResponseHeader.ContentRange]=="bytes "+start+"-"+end+"/"+total &&
               (response.ContentLength<0 || response.ContentLength==end-start+1))return response;
            using(response)throw new InvalidDataException("国内镜像分段响应不匹配，HTTP "+(int)response.StatusCode);
        }

        sealed class Sources {
            readonly double[] speed=new double[Nodes.Length];
            readonly int[] active=new int[Nodes.Length];
            readonly long[] retryAfter=new long[Nodes.Length];
            readonly Stopwatch clock=Stopwatch.StartNew();
            int next;
            // Each first sample is a useful range. Then favour faster nodes with
            // fewer active requests. Failed nodes cool down across all workers.
            internal int Pick(HashSet<int> tried){
                lock(speed){
                    for(int pass=0;pass<2;pass++){
                        int best=-1;
                        double priority=-1;
                        for(int i=0;i<Nodes.Length;i++){
                            int n=(next+i)%Nodes.Length;
                            if(tried.Contains(n) || retryAfter[n]>clock.ElapsedMilliseconds)continue;
                            double score=(speed[n]>0?speed[n]:8*1024*1024.0)/(active[n]+1);
                            if(best<0 || score>priority){priority=score;best=n;}
                        }
                        if(best>=0){
                            next=(best+1)%Nodes.Length;
                            active[best]++;
                            tried.Add(best);
                            return best;
                        }
                        tried.Clear();
                    }
                    return -1;
                }
            }
            internal void Report(int node,double rate){
                lock(speed){
                    active[node]--;
                    speed[node]=rate<=0 || speed[node]==0?rate:speed[node]*.65+rate*.35;
                    retryAfter[node]=rate>0?0:clock.ElapsedMilliseconds+30000;
                }
            }
        }

        sealed class Meter {
            readonly Stopwatch clock=Stopwatch.StartNew();
            readonly long total;
            long received,transferred,previous,updated;
            double speed;
            internal Meter(long bytes){total=bytes;}
            internal void Add(long count,bool network,bool force=false){
                lock(clock){
                    received+=count;
                    if(network)transferred+=count;
                    long now=clock.ElapsedMilliseconds;
                    if(!force && now-updated<200)return;
                    if(now-updated>=200){
                        double current=(transferred-previous)*1000.0/(now-updated);
                        speed=speed==0?current:speed*.6+current*.4;
                        previous=transferred;updated=now;
                    }
                    var report=Progress;
                    if(report!=null)report(received,total,force?0:speed);
                }
            }
        }

        static bool ValidBlock(string path,long size,string expected){
            if(!File.Exists(path)||new FileInfo(path).Length!=size)return false;
            using(var sha=SHA256.Create())
            using(var input=File.OpenRead(path))return Convert.ToBase64String(sha.ComputeHash(input))==expected;
        }

        static void FetchBlock(string path,Sources sources,string file,long start,long end,long total,string hash,Meter meter){
            var tried=new HashSet<int>();
            string temp=path+".tmp";
            byte[] buffer=new byte[128*1024];
            long count=0;
            try{
                using(var output=File.Create(temp)){
                    for(int attempt=0;attempt<Nodes.Length+2;attempt++){
                        int node=sources.Pick(tried);
                        if(node<0)break;
                        long before=count;
                        var timer=Stopwatch.StartNew();
                        double rate=0;
                        try{
                            using(var response=OpenRange(Nodes[node],file,start+count,end,total))
                            using(var input=response.GetResponseStream()){
                                while(count<end-start+1){
                                    int n=input.Read(buffer,0,(int)Math.Min(buffer.Length,end-start+1-count));
                                    if(n==0)throw new EndOfStreamException();
                                    output.Write(buffer,0,n);
                                    count+=n;
                                    meter.Add(n,true);
                                    if(count<end-start+1 && timer.ElapsedMilliseconds>90000)
                                        throw new WebException("分段传输超时");
                                }
                            }
                            output.Flush();
                            output.Position=0;
                            using(var sha=SHA256.Create())
                                if(Convert.ToBase64String(sha.ComputeHash(output))!=hash)
                                    throw new InvalidDataException("分段校验失败");
                            rate=(count-before)/Math.Max(.001,timer.Elapsed.TotalSeconds);
                            break;
                        }catch(Exception e){
                            if(!(e is WebException || e is IOException || e is InvalidDataException))throw;
                            if(count==end-start+1 || e is InvalidDataException){
                                meter.Add(-count,false);
                                count=0;
                                output.SetLength(0);
                                output.Position=0;
                            }
                            Engine.Log("国内镜像重试 "+Nodes[node]+" "+file+" "+(start+count)+" "+e.GetType().Name);
                        }finally{sources.Report(node,rate);}
                    }
                }
                if(count!=end-start+1)throw new IOException("国内镜像暂时不可用。已保留校验通过的分段，请检查网络或磁盘空间，稍后重试。");
                File.Delete(path);
                File.Move(temp,path);
            }finally{File.Delete(temp);}
        }

        static string[][] Manifest(string resource){
            using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)))
                return reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(s=>s.Split(' ')).ToArray();
        }

#if ONLINE
        static void InstallBundledScreen(string data){
            string root=Path.Combine(data,"engine");
            if(Components[0].Valid(root))return;
#if CORE
            throw new IOException("缺少内置窗口组件，请重新运行 Andows 安装包。");
#else
            string dir=Path.Combine(data,"downloads",Components[0].Hash);
            Directory.CreateDirectory(dir);
            string archive=Path.Combine(dir,"scrcpy.zip");
            try{
                using(var source=typeof(Provision).Assembly.GetManifestResourceStream("scrcpy.zip"))
                using(var target=File.Create(archive))source.CopyTo(target);
                Extract(Components[0],dir,root);
            }finally{File.Delete(archive);}
#endif
        }
        static void DownloadMissing(string data,Action<string> status){
            InstallBundledScreen(data);
            Download(data,status,Components,Manifest("archives.txt").Where(row=>row[2]!="bundled").ToArray(),"blocks.txt");
            SupportFiles(data,Path.Combine(data,"engine"));
        }
#endif
        static void Download(string data,Action<string> status,Part[] components,string[][] archives,string blocks){
            string root=Path.Combine(data,"engine");
            var jobs=archives.Select(f=>new {
                Part=components.Single(c=>c.Archive==f[0]),Length=long.Parse(f[1]),File=f[2]
            }).Where(j=>!j.Part.Valid(root)).ToArray();
            if(jobs.Length==0)return;
            bool screenOnly=jobs.All(j=>j.Part==Components[0]);
            if(!screenOnly && new DriveInfo(Path.GetPathRoot(data)).AvailableFreeSpace<13L*1024*1024*1024)
                throw new IOException("请在 "+Path.GetPathRoot(data)+" 盘预留至少 16 GB 空间后重试。");
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            var hashes=Manifest(blocks).ToDictionary(f=>f[0],f=>f.Skip(1).ToArray());
            var meter=new Meter(jobs.Sum(j=>j.Length));
            try{
                foreach(var job in jobs){
                    Part part=job.Part;
                    string cache=Path.Combine(data,"downloads",part.Hash);
                    Directory.CreateDirectory(cache);
                    string archive=Path.Combine(cache,part.Archive);
                    int count=(int)((job.Length+Block-1)/Block);
                    string label=part==PlayImage || part==ModernImage?"Google Play 环境":part.Archive=="android.zip"?"安卓系统":part.Archive=="emulator.zip"?"模拟器":"窗口组件";
                    string[] paths=Enumerable.Range(0,count).Select(i=>archive+"."+i+".part").ToArray();
                    string[] expected=hashes[part.Archive];
                    if(expected.Length!=count)throw new InvalidDataException("分段清单与组件不匹配。");
                    var sources=new Sources();
                    status("正在从国内镜像下载"+label);
                    meter.Add(0,false,true);
                    try{
                        Parallel.For(0,count,new ParallelOptions{MaxDegreeOfParallelism=Workers},i=>{
                            long start=(long)i*Block,end=Math.Min(job.Length,start+Block)-1;
                            if(ValidBlock(paths[i],end-start+1,expected[i]))meter.Add(end-start+1,false);
                            else FetchBlock(paths[i],sources,job.File,start,end,job.Length,expected[i],meter);
                        });
                    }catch(AggregateException e){
                        throw e.Flatten().InnerExceptions[0];
                    }
                    meter.Add(0,false,true);
                    status("正在校验并解压"+label);
                    try{
                        using(var target=File.Create(archive))
                            foreach(var file in paths)using(var source=File.OpenRead(file))source.CopyTo(target);
                        Extract(part,cache,root);
                    }finally{File.Delete(archive);}
                    foreach(var file in paths)File.Delete(file);
                }
                if(!components.All(c=>c.Valid(root)))throw new IOException("运行组件不完整，请重新准备。");
            }finally{
                var report=Progress;
                if(report!=null)report(0,0,0);
            }
        }
    }
}
