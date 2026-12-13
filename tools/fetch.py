from pathlib import Path
import hashlib, zipfile, time, concurrent.futures as cf, urllib.request as req, shutil, os, subprocess, ipaddress
cache = Path(__file__).resolve().parents[1] / ".cache"
root = Path(os.environ["LOCALAPPDATA"]) / "Andows" / "engine"
cache.mkdir(exist_ok=True)
base = "https://dl.google.com/android/repository/"
files = [
    ("scrcpy.zip", "https://github.com/Genymobile/scrcpy/releases/download/v5.1/scrcpy-win64-v5.1.zip", 11573911,"c605b06a5875f54dcceecc499dcee0eca0e3102ecfacf738660c12dbcbdc78d4", "scrcpy-win64-v5.1", "screen"),
    ("emulator.zip", base+"emulator-windows_x64-16970787.zip",456613348,"7599293267e61ce67423f87848ff8219da09258b","emulator","emulator"),
    ("android.zip", base+"sys-img/google_apis/x86_64-34_r14.zip",1563721130,"e0f6c9a0691aa27bd597d0deb1bcfdc943ac8ca7","x86_64","system-images/android-34/google_apis/x86_64")
]
def get(entry):
    name,url,n,h,inner,target = entry
    dest = root/target
    if (dest/".complete").exists() and (dest/".complete").read_text()==h: return
    path = cache/name
    chunk = 8*1024*1024
    def fetch(start):
        stop = min(start+chunk,n)-1
        p = cache/(name+str(start)+".part")
        if p.exists() and p.stat().st_size==stop-start+1:return p
        for attempt in range(6):
            try:
                cdn = os.environ.get("ANDOWS_GOOGLE_CDN")
                if cdn and url.startswith(base) and attempt < 3:
                    addr = str(ipaddress.IPv4Address(cdn))
                    stats = subprocess.check_output(["curl.exe","--resolve","dl.google.com:443:"+addr,
                        "-fsS","--max-time","40","-H","Accept-Encoding: identity","--range",str(start)+"-"+str(stop),
                        "-o",str(p),"-w","%{response_code}",url])
                    if stats!=b"206" or p.stat().st_size!=stop-start+1: raise ValueError("range")
                    return p
                headers = {"Accept-Encoding":"identity","Range":"bytes=%d-%d"%(start,stop)}
                with req.urlopen(req.Request(url,headers=headers),timeout=45) as f:
                    if f.status==206 and f.headers.get("Content-Range")=="bytes %d-%d/%d"%(start,stop,n):
                        data = f.read()
                    elif f.status==200 and n<20000000: data=f.read()[start:stop+1]
                    else: raise ValueError(str(f.status))
                    if len(data)!=stop-start+1: raise ValueError("length")
                    p.write_bytes(data)
                    return p
            except Exception as e:
                print(name,start,str(e),flush=True)
                if attempt==5: raise
                time.sleep(1+attempt)
    if not path.exists():
        with cf.ThreadPoolExecutor(8) as pool:
            parts=list(pool.map(fetch,range(0,n,chunk)))
        with path.open("wb") as f:
            for p in parts:
                with p.open("rb") as src: shutil.copyfileobj(src,f)
    with path.open("rb") as f:
        digest = hashlib.file_digest(f, "sha256" if len(h)==64 else "sha1").hexdigest()
    if digest!=h: raise ValueError(name+" checksum "+digest)
    for p in cache.glob(name+"*.part"):p.unlink()
    print(name,"verified",flush=True)
    dest.mkdir(parents=True,exist_ok=True)
    with zipfile.ZipFile(path) as z:
        for info in z.infolist():
            if info.is_dir() or not info.filename.startswith(inner+"/"):continue
            out = dest/info.filename[len(inner)+1:]
            if not out.resolve().is_relative_to(dest.resolve()): raise ValueError("path")
            out.parent.mkdir(parents=True,exist_ok=True)
            with z.open(info) as f, out.open("wb") as g:shutil.copyfileobj(f,g)
    (dest/".complete").write_text(h)
    print(name,"ready",flush=True)
if __name__=="__main__":
    with cf.ThreadPoolExecutor(3) as pool:list(pool.map(get,files))
