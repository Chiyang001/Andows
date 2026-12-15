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
        const int Block=4*1024*1024, Workers=12;
        internal static Action<long,long,double> Progress;

        // Keep connections alive across blocks. The first requests sample independent
        // sources in parallel; later blocks prefer fast, healthy connections.
        sealed class Sources {
            readonly string[] urls;
            readonly double[] speed;
            readonly long[] retryAfter;
            readonly Stopwatch clock=Stopwatch.StartNew();
            int next;
            internal Sources(string origin){
                urls=origin.StartsWith("https://dl.google.com/",StringComparison.Ordinal)?
                    new[]{origin,origin.Replace("dl.google.com/","dl-ssl.google.com/"),origin.Replace("dl.google.com/","redirector.gvt1.com/edgedl/")}:
                    new[]{origin,"https://sourceforge.net/projects/scrcpy.mirror/files/v5.1/scrcpy-win64-v5.1.zip/download"};
                speed=new double[urls.Length];retryAfter=new long[urls.Length];
            }
            internal string Pick(HashSet<string> tried){
                lock(speed){
                    if(tried.Count==urls.Length)tried.Clear();
                    int best=-1;
                    for(int i=0;i<urls.Length;i++){
                        int n=(next+i)%urls.Length;
                        if(tried.Contains(urls[n]))continue;
                        if(best<0 || retryAfter[n]<retryAfter[best] ||
                           (retryAfter[n]==retryAfter[best] && speed[n]>speed[best]))best=n;
                    }
                    next=(best+1)%urls.Length;
                    tried.Add(urls[best]);
                    return urls[best];
                }
            }
            internal void Report(string url,double rate){
                lock(speed){
                    int i=Array.IndexOf(urls,url);
                    speed[i]=rate<=0 || speed[i]==0?rate:(speed[i]+rate)/2;
                    retryAfter[i]=rate>0?0:clock.ElapsedMilliseconds+30000;
                    for(int k=0;k<urls.Length;k++)if(retryAfter[k]<=clock.ElapsedMilliseconds)retryAfter[k]=0;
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

        static HttpWebResponse OpenRange(string url,long start,long end,long total){
            Uri uri=new Uri(url);
            for(int redirect=0;redirect<=6;redirect++){
                if(uri.Scheme!=Uri.UriSchemeHttps)throw new InvalidDataException("下载地址必须使用 HTTPS。");
                var request=(HttpWebRequest)WebRequest.Create(uri);
                request.AllowAutoRedirect=false;
                request.ServicePoint.ConnectionLimit=Workers;
                request.Timeout=15000;
                request.ReadWriteTimeout=15000;
                request.UserAgent="Andows/"+typeof(Provision).Assembly.GetName().Version.ToString(3);
                request.Headers[HttpRequestHeader.AcceptEncoding]="identity";
                request.AddRange(start,end);
                HttpWebResponse response;
                try{response=(HttpWebResponse)request.GetResponse();}
                catch(WebException ex){if(ex.Response!=null)ex.Response.Close();throw;}
                if(response.StatusCode==HttpStatusCode.PartialContent &&
                   response.Headers[HttpResponseHeader.ContentRange]=="bytes "+start+"-"+end+"/"+total &&
                   (response.ContentLength<0 || response.ContentLength==end-start+1))return response;
                using(response){
                    int code=(int)response.StatusCode;
                    string location=response.Headers[HttpResponseHeader.Location];
                    if(code<300 || code>=400 || String.IsNullOrWhiteSpace(location))
                        throw new InvalidDataException("下载分段响应不匹配，HTTP "+code);
                    uri=new Uri(uri,location);
                }
            }
            throw new InvalidDataException("下载重定向过多。");
        }

        static bool ValidBlock(string path,long size,string expected){
            if(!File.Exists(path)||new FileInfo(path).Length!=size)return false;
            using(var sha=SHA256.Create())
            using(var input=File.OpenRead(path))return Convert.ToBase64String(sha.ComputeHash(input))==expected;
        }

        static void FetchBlock(string path,Sources sources,long start,long end,long total,string hash,Meter meter){
            var tried=new HashSet<string>();
            string temp=path+".tmp";
            byte[] buffer=new byte[65536];
            for(int attempt=0;attempt<5;attempt++){
                string url=sources.Pick(tried);
                long count=0;
                var timer=Stopwatch.StartNew();
                try{
                    using(var response=OpenRange(url,start,end,total))
                    using(var input=response.GetResponseStream())
                    using(var output=File.Create(temp)){
                        int n;
                        while((n=input.Read(buffer,0,buffer.Length))>0){
                            if(count+n>end-start+1)throw new InvalidDataException("分段过长");
                            output.Write(buffer,0,n);
                            count+=n;
                            meter.Add(n,true);
                            if(timer.ElapsedMilliseconds>120000)throw new WebException("分段传输超时");
                        }
                    }
                    if(!ValidBlock(temp,end-start+1,hash))throw new InvalidDataException("分段校验失败");
                    File.Delete(path);
                    File.Move(temp,path);
                    sources.Report(url,count/Math.Max(.001,timer.Elapsed.TotalSeconds));
                    return;
                }catch(Exception e){
                    if(!(e is WebException || e is IOException || e is InvalidDataException))throw;
                    meter.Add(-count,false);
                    sources.Report(url,0);
                    Engine.Log("分段重试 "+new Uri(url).Host+" "+start+" "+e.GetType().Name);
                    if(attempt<4)Thread.Sleep(200*(attempt+1));
                }finally{File.Delete(temp);}
            }
            throw new IOException("下载中断。已保留校验通过的分段，请检查网络和磁盘空间后重新打开。");
        }

        static string[][] Manifest(string resource){
            using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)))
                return reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(s=>s.Split(' ')).ToArray();
        }

#if ONLINE
        static void DownloadMissing(string data,Action<string> status){
            Download(data,status,Components,Manifest("archives.txt"),"blocks.txt");
            SupportFiles(data,Path.Combine(data,"engine"));
        }
#endif
        static void Download(string data,Action<string> status,Part[] components,string[][] archives,string blocks){
            string root=Path.Combine(data,"engine");
            var jobs=archives.Select(f=>new {
                Part=components.Single(c=>c.Archive==f[0]),Length=long.Parse(f[1]),Url=f[2]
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
                    var sources=new Sources(job.Url);
                    status("正在下载"+label);
                    meter.Add(0,false,true);
                    Parallel.For(0,count,new ParallelOptions{MaxDegreeOfParallelism=Workers},i=>{
                        long start=(long)i*Block,end=Math.Min(job.Length,start+Block)-1;
                        if(ValidBlock(paths[i],end-start+1,expected[i]))meter.Add(end-start+1,false);
                        else FetchBlock(paths[i],sources,start,end,job.Length,expected[i],meter);
                    });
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
