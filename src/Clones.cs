using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;

namespace Andows {
    internal static partial class Engine {
        // Numbering is per package. Different packages may share a profile,
        // but two instances of one package never share private app data.
        internal static int NextCloneNumber(string package,IEnumerable<Entry> items){
            var used=new HashSet<int>();
            foreach(var item in items)
                if(item.Target==Guest.Core && item.Id==package)used.Add(item.Number);
            int next=2;
            while(used.Contains(next))next++;
            return next;
        }
        static int EntryUser(Entry item){return item.IsClone?CloneUser(item.Number,false,false):0;}
        static string CloneName(int number){return number==2?"AndowsClone":"AndowsClone"+number;}

        // The image can report the original CLONE profile as MANAGED after reboot.
        // Only reuse the exact id + non-recycled serial we created, with no
        // profile owner. Never adopt another work, guest or clone profile.
        internal static string CloneIdentity(string users,int number,int created){
            if(number<2)return null;
            foreach(Match m in Regex.Matches(users.Replace("\r",""),
                @"(?m)^[ \t]*UserInfo\{([1-9]\d*):"+CloneName(number)+@":[0-9a-fA-F]+\} serialNo=(\d+) isPrimary=false parentId=0[ \t]*\n"+
                @"[ \t]*Type: android\.os\.usertype\.profile\.(CLONE|MANAGED)[ \t]*\n[ \t]*Has profile owner: false[ \t]*$")){
                int id;
                if(!Int32.TryParse(m.Groups[1].Value,out id))continue;
                if(number>2 && m.Groups[3].Value!="MANAGED")continue;
                if(created>0 && (created!=id || (number==2 && m.Groups[3].Value!="CLONE")))continue;
                return id+":"+m.Groups[2].Value;
            }
            return null;
        }
        static int CloneUser(int number,bool create,bool start){
            if(number<2 || current!=Guest.Core || !CoreOwned())throw new IOException("无法连接分身环境。");
            string record=Path.Combine(Data,number==2?"AndowsCore.clone":"AndowsCore.clone."+number);
            int created=0;
            if(!File.Exists(record)){
                if(!create)throw new IOException("没有找到分身，请从原应用打开分身。");
                // Android allows a single CLONE per parent. The bundled image
                // supports additional separate MANAGED profiles under user 0.
                string kind=number==2?"CLONE":"MANAGED";
                string reply=Shell("pm create-user --profileOf 0 --user-type android.os.usertype.profile."+kind+" "+CloneName(number),45000);
                if(!Int32.TryParse(Regex.Match(reply,@"Success: created user id ([1-9]\d*)").Groups[1].Value,out created))
                    throw new IOException("无法创建分身 "+number+"，请检查磁盘空间和 Android 用户数量限制。");
            }
            string users=Shell(@"dumpsys user | grep -E 'UserInfo\{|Type: android.os.usertype|Has profile owner'");
            string identity=CloneIdentity(users,number,created);
            if(identity==null || (created==0 && identity!=File.ReadAllText(record)))
                throw new IOException("无法确认分身空间的身份，已保留现有数据。");
            if(created>0)File.WriteAllText(record,identity);
            int user=Int32.Parse(identity.Split(':')[0]);
            if(start){
#if CORE
                PrepareProfile(user);
#endif
                if(Shell("am get-started-user-state "+user)!="RUNNING_UNLOCKED"){
                    Shell("am start-user -w "+user,30000);
                    if(Shell("am get-started-user-state "+user)!="RUNNING_UNLOCKED")
                        throw new IOException("分身空间尚未就绪，请稍后再试。");
                }
                PrepareCloneKeyboard(user);
            }
            return user;
        }
        static void PrepareCloneKeyboard(int user){
            try{
                string method=Shell("settings --user "+user+" get secure default_input_method");
                if(method==KeyboardId || !FactoryKeyboard(method) || Shell(ReadKeyboard)!=KeyboardId)return;
                // A clone profile can run its own IME process. Use the same
                // keyboard package without copying either profile's settings.
                Shell("cmd package install-existing --user "+user+" top.andows.input",15000);
                Shell("ime enable --user "+user+" "+KeyboardId+" && ime set --user "+user+" "+KeyboardId);
            }catch(Exception e){Log("分身键盘 "+e.Message);}
        }
        static void CloneIcon(Entry source,Entry clone){
            string badgeText=clone.Number.ToString();
            int size=badgeText.Length==1?34:badgeText.Length==2?30:23;
            using(var fallback=File.Exists(source.Png)?null:Icon.ExtractAssociatedIcon(Desktop.Exe))
            using(var app=fallback==null?Image.FromFile(source.Png):fallback.ToBitmap())
            using(var icon=new Bitmap(128,128))
            using(var g=Graphics.FromImage(icon))
            using(var badge=new SolidBrush(Color.FromArgb(0,115,91)))
            using(var font=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            using(var output=new MemoryStream()){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(app,0,0,128,128);
                g.FillEllipse(Brushes.White,68,68,60,60);
                g.FillEllipse(badge,72,72,52,52);
                g.DrawString(badgeText,font,Brushes.White,new RectangleF(72,71,52,52),center);
                icon.Save(output,ImageFormat.Png);
                clone.WriteIcon(output.ToArray());
            }
        }
        static Entry CreateClone(Entry source,int number,int user){
            var item=new Entry(Entry.KeyFor(Guest.Core,number+"+"+source.Id));
            var owner=source.IsClone?new Entry(Entry.KeyFor(Guest.Core,source.Id)):source;
            var original=String.IsNullOrEmpty(owner.Hash)?source:owner;
            // Reuse the installed base and all splits, but no login or application data.
            if(!Shell("pm path --user "+user+" "+item.Id).StartsWith("package:")){
                Shell("cmd package install-existing --user "+user+" "+item.Id,60000);
                if(!Shell("pm path --user "+user+" "+item.Id).StartsWith("package:"))
                    throw new IOException("Android 未能为此应用创建分身。");
            }
            string label=original.Label;
            if(original.IsClone)label=Regex.Replace(label,@" · 分身 [0-9]+\z","");
            item.Label=label+" · 分身 "+number;
            item.Hash=original.Hash;
            item.Game=original.Game;
            item.Landscape=original.Landscape;
            CloneIcon(original,item);
            item.Save();
            item.AutoLink();
            return item;
        }
    }
}
