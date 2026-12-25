using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

internal static class RuntimeInfo {
    public class Catalog { public int schema; public Package[] packages; }
    public class Package {
        public string id,name,version;
        public string[] required;
        public Asset[] items;
    }
    public class Asset { public string sha256; public long bytes; }
    public class Report {
        public string id,name,version,status;
        public long bytes;
    }
    public class Receipt { public string source; public Dictionary<string,string> files; }
    public static readonly string[] Ids={"node","ffmpeg","ytdlp","speech"};
    public static string Root {get{return Path.GetDirectoryName(typeof(RuntimeInfo).Assembly.Location);}}
    public static string Hash(string file){
        using(var sha=SHA256.Create())
        using(var s=File.OpenRead(file)) return BitConverter.ToString(sha.ComputeHash(s)).Replace("-","");
    }
    static bool IsLink(string path){return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;}
    // Only the .runtime next to this app. Never accept a caller-supplied path.
    public static string RuntimePath(){
        string root=Root;
        if(Path.GetFileName(typeof(RuntimeInfo).Assembly.Location).Equals("doctor.exe",StringComparison.OrdinalIgnoreCase)){
            if(!Path.GetFileName(root).Equals("engine",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            root=Path.GetDirectoryName(root);
        }
        if(!File.Exists(Path.Combine(root,"setup","dependencies.json"))||IsLink(root))throw new InvalidDataException();
        return Path.Combine(root,".runtime");
    }
    static void ValidateTree(string path,bool top){
        if(IsLink(path))throw new IOException("Linked paths cannot be removed.");
        foreach(string entry in Directory.EnumerateFileSystemEntries(path)){
            if(IsLink(entry))throw new IOException("Linked paths cannot be removed.");
            string name=Path.GetFileName(entry);
            bool dir=Directory.Exists(entry);
            if(top && !(dir?(Ids.Contains(name)||name=="backups"||name=="cache"||
               System.Text.RegularExpressions.Regex.IsMatch(name,@"^stage-[0-9a-f]{32}(\.extract)?$")):name==".install.lock"))
                throw new IOException("Unexpected file or folder. Inspect .runtime.");
            if(dir)ValidateTree(entry,false);
        }
    }
    public static void Purge(){
        string path=RuntimePath();
        if(!Directory.Exists(path))return;
        if(IsLink(path))throw new IOException("Linked runtime.");
        string marker=Path.Combine(path,".install.lock");
        if(!File.Exists(marker)||IsLink(marker))throw new IOException("Installer marker missing.");
        using(var guard=File.Open(marker,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
            ValidateTree(path,true);
            foreach(string entry in Directory.GetDirectories(path)){
                if(IsLink(entry))throw new IOException("Linked component.");
                Directory.Delete(entry,true);
            }
        }
        File.Delete(marker);
        Directory.Delete(path,false);
    }
    static string Check(Package p,string runtime,bool full){
        var dir=Path.Combine(runtime,p.id);
        if(!Directory.Exists(dir))return "missing";
        try {
            if(IsLink(runtime)||IsLink(dir))return "invalid";
            var file=Path.Combine(dir,"receipt.json");
            if(!File.Exists(file)||IsLink(file))return "invalid";
            var receipt=new JavaScriptSerializer().Deserialize<Receipt>(File.ReadAllText(file));
            if(receipt.source!=String.Join(":",p.items.Select(i=>i.sha256)))return "outdated";
            if(p.required.Any(key=>!receipt.files.ContainsKey(key)))return "invalid";
            foreach(var pair in receipt.files){
                string path=dir;
                foreach(var part in pair.Key.Split('/')){
                    if(part==""||part=="."||part==".."||part.Contains("\\")||part.Contains(":"))return "invalid";
                    path=Path.Combine(path,part);
                    if(IsLink(path))return "invalid";
                }
                if(!File.Exists(path)||new FileInfo(path).Length==0&&p.required.Contains(pair.Key))return "invalid";
                if(full&&!String.Equals(Hash(path),pair.Value,StringComparison.OrdinalIgnoreCase))return "invalid";
            }
            return "ready";
        }catch(Exception){return "invalid";}
    }
    public static Report[] Scan(string root,bool full){
        var spec=new JavaScriptSerializer().Deserialize<Catalog>(File.ReadAllText(Path.Combine(root,"setup","dependencies.json")));
        if(spec.schema!=1||!spec.packages.Select(x=>x.id).SequenceEqual(Ids))throw new InvalidDataException("Invalid catalog");
        return spec.packages.Select(p=>new Report{id=p.id,name=p.name,version=p.version,
            bytes=p.items.Sum(i=>i.bytes),status=Check(p,Path.Combine(root,".runtime"),full)}).ToArray();
    }
}
