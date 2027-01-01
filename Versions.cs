using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

partial class Studio {
    static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
    static string StoreDir { get {return Path.Combine(data,"LibraryVersions");} }
    static string StateFile {get{return Path.Combine(StoreDir,"index.xml");}}
    static string ObjectPath(string sha,string name){
        if(!Regex.IsMatch(sha,"^[a-f0-9]{40}$")||!SafeIconName(name))throw new InvalidDataException("无效的图标索引");
        return Path.Combine(StoreDir,sha,name+".ico");
    }
    // Git object identity, used for change detection. HTTPS supplies the trusted catalog.
    static string BlobId(byte[] bytes){
        using(var sha=SHA1.Create()){
            var prefix=Encoding.ASCII.GetBytes("blob "+bytes.Length+"\0");
            sha.TransformBlock(prefix,0,prefix.Length,prefix,0);
            sha.TransformFinalBlock(bytes,0,bytes.Length);
            return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
        }
    }
    static XElement LoadState(){
        if(File.Exists(StateFile))return XElement.Load(StateFile);
        var root=new XElement("versions",new XElement("snapshot"));
        var current=root.Element("snapshot");
        var seen=new HashSet<string>(Names);
        if(Directory.Exists(OnlineDir)){
            foreach(var dir in new DirectoryInfo(OnlineDir).GetDirectories().OrderByDescending(x=>x.LastWriteTimeUtc))
            foreach(var file in dir.GetFiles("*.ico")){
                string name=Path.GetFileNameWithoutExtension(file.Name);
                if(file.Length>1048576||!SafeIconName(name)||seen.Contains(name))continue;
                var bytes=File.ReadAllBytes(file.FullName);
                if(BlobId(bytes)!=dir.Name)continue;
                PutObject(name,dir.Name,bytes);seen.Add(name);
                current.Add(Record(name,dir.Name));
            }
        }
        return root;
    }
    static XElement Record(string name,string sha){
        return new XElement("icon",new XAttribute("name",name),new XAttribute("sha",sha));
    }
    static Dictionary<string,string> Active(XElement root){
        return root.Element("snapshot").Elements("icon").ToDictionary(x=>(string)x.Attribute("name"),x=>(string)x.Attribute("sha"),Names);
    }
    static void CommitState(XElement root){
        Directory.CreateDirectory(StoreDir);
        string tmp=Path.Combine(StoreDir,Guid.NewGuid()+".tmp");
        root.Save(tmp);
        if(File.Exists(StateFile))File.Replace(tmp,StateFile,null);
        else File.Move(tmp,StateFile);
    }
    static void PutObject(string name,string sha,byte[] bytes){
        var path=ObjectPath(sha,name);
        if(bytes.Length>1048576||BlobId(bytes)!=sha)throw new InvalidDataException("图标与远程版本不符");
        IconQuality.CheckIco(bytes,false);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        if(File.Exists(path)&&BlobId(File.ReadAllBytes(path))==sha)return;
        var tmp=path+"."+Guid.NewGuid()+".tmp";
        File.WriteAllBytes(tmp,bytes);
        if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
    }
    static string VersionPath(string name,string sha){
        var path=ObjectPath(sha,name);
        return File.Exists(path)?path:null;
    }
    static Dictionary<string,string> PackIndex(){
        var result=new Dictionary<string,string>(Names);
        var path=Path.Combine(lib,"versions.txt");
        if(File.Exists(path))foreach(var line in File.ReadLines(path)){
            if(line.Length<42||line[40]!=' ')continue;
            string key=line.Substring(41),id=line.Substring(0,40);
            if(SafeIconName(key)&&Regex.IsMatch(id,"^[a-f0-9]{40}$"))result[key]=id;
        }
        return result;
    }
    static bool IsPackFile(string path,Dictionary<string,string> pack){
        string id;
        return Names.Equals(Path.GetDirectoryName(path),lib)&&pack.TryGetValue(Path.GetFileNameWithoutExtension(path),out id)
            &&File.Exists(path)&&new FileInfo(path).Length<=1048576&&BlobId(File.ReadAllBytes(path))==id;
    }
    static Dictionary<string,string> currentVersions=new Dictionary<string,string>(Names);
    static Dictionary<string,string> packVersions=new Dictionary<string,string>(Names);
    static void AppendOnline(){
        var local=files.GroupBy(x=>Path.GetFileNameWithoutExtension(x),Names).ToDictionary(g=>g.Key,g=>g.First(),Names);
        packVersions=PackIndex();
        currentVersions.Clear();
        if(!File.Exists(StateFile)&&Directory.Exists(OnlineDir))CommitState(LoadState());
        foreach(var pair in Active(LoadState())){
            var path=VersionPath(pair.Key,pair.Value);
            if(path==null)continue;
            string present;
            if(local.TryGetValue(pair.Key,out present)){
                if(!IsPackFile(present,packVersions))continue;
                files.Remove(present);
            }
            currentVersions[pair.Key]=path;
            files.Add(path);
        }
    }
    static string UpdatedPath(string path){
        if(String.IsNullOrWhiteSpace(path))return path;
        var key=Path.GetFileNameWithoutExtension(path);
        if(!Managed(path)&&!IsPackFile(path,packVersions))return path;
        string version;
        if(currentVersions.TryGetValue(key,out version))return version;
        string baseline=Path.Combine(lib,key+".ico");
        return IsPackFile(baseline,packVersions)?baseline:path;
    }
    static void SuggestVersion(Item a){
        if(a.game)return;
        string old=a.old??"";
        if(old.EndsWith(",0",StringComparison.Ordinal))old=old.Substring(0,old.Length-2);
        if(!old.EndsWith(".ico",StringComparison.OrdinalIgnoreCase))return;
        var update=UpdatedPath(old);
        if(!Names.Equals(old,update)){a.next=update;a.reason="在线图库版本变更";a.selected=false;}
    }
    static bool NeedsUpdate(GitInfo e,Dictionary<string,string> active,Dictionary<string,string> pack){
        string name=e.ToString(),version;
        var local=Path.Combine(lib,name+".ico");
        if(!active.ContainsKey(name)&&(!pack.TryGetValue(name,out version)||version==e.sha))return false;
        if(File.Exists(local)&&!IsPackFile(local,pack))return false;
        if(active.TryGetValue(name,out version)){
            if(version!=e.sha)return true;
            var path=VersionPath(name,version);
            return path==null||BlobId(File.ReadAllBytes(path))!=version;
        }
        return pack.TryGetValue(name,out version)&&version!=e.sha&&IsPackFile(local,pack);
    }
    static string FindOnline(Item item,Dictionary<string,GitInfo> catalog){
        Func<string,string> find=key=>{
            if(String.IsNullOrWhiteSpace(key))return null;
            string alias;key=key.Trim();
            if(aliases.TryGetValue(key,out alias)&&catalog.ContainsKey(alias))return alias;
            return catalog.ContainsKey(key)?key:null;
        };
        string match=find(item.name);
        if(match!=null)return match;
        dynamic link=null;
        try{
            link=shell.CreateShortcut(item.path);string target=link.TargetPath;
            if(String.IsNullOrEmpty(target)||!target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return null;
            string stem=Path.GetFileNameWithoutExtension(target);
            if(new[]{"explorer","cmd","powershell","rundll32","launcher","update","uninstall"}.Contains(stem,Names))return null;
            return find(stem)??find(System.Diagnostics.FileVersionInfo.GetVersionInfo(target).ProductName);
        }catch{return null;}finally{if(link!=null)System.Runtime.InteropServices.Marshal.ReleaseComObject(link);}
    }
    static GitInfo[] Plan(GitInfo[] entries,bool updates){
        var index=entries.GroupBy(x=>x.ToString(),Names).Where(x=>x.Count()==1).ToDictionary(x=>x.Key,x=>x.First(),Names);
        var active=Active(LoadState());
        if(updates){var pack=PackIndex();return index.Values.Where(e=>NeedsUpdate(e,active,pack)).ToArray();}
        var wanted=new HashSet<string>(Names);
        foreach(var item in items.Where(x=>!x.game&&!Custom(x)&&x.next==null)){
            var name=FindOnline(item,index);
            if(name!=null&&!active.ContainsKey(name)&&Lookup(name)==null)wanted.Add(name);
        }
        return wanted.Select(n=>index[n]).ToArray();
    }
    static async Task<int> InstallBatch(IEnumerable<GitInfo> entries,Func<GitInfo,Task<byte[]>> fetch,CancellationToken token){
        var root=LoadState();var active=Active(root);
        int count=0;
        foreach(var entry in entries){
            token.ThrowIfCancellationRequested();
            string name=entry.ToString(),sha=entry.sha;
            string path=VersionPath(name,sha);
            if(path!=null&&BlobId(File.ReadAllBytes(path))!=sha)path=null;
            if(path!=null&&active.ContainsKey(name)&&active[name]==sha)continue;
            if(path==null)PutObject(name,sha,await fetch(entry));
            active[name]=sha;count++;
        }
        token.ThrowIfCancellationRequested();
        if(count>0){
            var snapshot=new XElement("snapshot",new XAttribute("time",DateTime.UtcNow.ToString("o")));
            foreach(var pair in active)snapshot.Add(Record(pair.Key,pair.Value));
            root.AddFirst(snapshot);
            CommitState(root);
        }
        return count;
    }
    static void RevertBatch(){
        var root=LoadState();var snapshots=root.Elements("snapshot").ToList();
        if(snapshots.Count<2)throw new InvalidOperationException("暂无可回退版本");
        snapshots[0].Remove();
        foreach(var pair in Active(root)){
            var path=ObjectPath(pair.Value,pair.Key);
            if(!File.Exists(path)||BlobId(File.ReadAllBytes(path))!=pair.Value)throw new InvalidDataException("历史文件缺失或损坏，未切换版本");
        }
        CommitState(root);
    }
    static bool Managed(string path){
        return path!=null&&(path.StartsWith(StoreDir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||
            path.StartsWith(OnlineDir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase));
    }
    static void RefreshVersions(){
        cache.Clear();Library();PrepareMatches();
        foreach(var a in items.Where(x=>!x.game)){
            if(a.next!=null&&!Managed(a.next)&&!IsPackFile(a.next,packVersions))continue;
            a.next=null;a.selected=false;
            SuggestVersion(a);
            if(!Custom(a)){
                var path=Artwork(a);
                if(path!=null&&File.Exists(path))a.next=path;
            }
        }
        Draw();
    }
}
