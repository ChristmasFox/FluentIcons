using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

partial class Studio {
    static void AssertVersion(bool condition,string msg){if(!condition)throw new Exception(msg);}
    public static void TestVersions(bool live){
        data=Path.Combine(Path.GetTempPath(),"FluentVersionTest-"+Guid.NewGuid().ToString("N"));
        lib=Path.Combine(data,"Icons");
        Directory.CreateDirectory(lib);
        try {
            byte[] a=File.ReadAllBytes("Icons/微信.ico"),b=File.ReadAllBytes("Icons/迅雷.ico");
            var first=new GitInfo{path="Icons/微信.ico",sha=BlobId(a),size=a.Length};
            var second=new GitInfo{path=first.path,sha=BlobId(b),size=b.Length};
            int fetched=0;
            Func<GitInfo,Task<byte[]>> get=e=>{fetched++;return Task.FromResult(e==first?a:b);};
            Library();PrepareMatches();
            var app=new Item{name="WeChat",old="",path="sample.lnk"};items.Add(app);
            AssertVersion(Plan(new[]{first},false).Length==1,"alias");
            app.game=true;
            AssertVersion(Plan(new[]{first},false).Length==0,"game");
            app.game=false;
            InstallBatch(new[]{first},get,CancellationToken.None).GetAwaiter().GetResult();
            Library();var previous=Lookup("微信");
            AssertVersion(previous!=null&&Plan(new[]{first},true).Length==0,"unchanged");
            AssertVersion(Plan(new[]{second},true).Length==1,"delta");
            try{InstallBatch(new[]{second},get,new CancellationToken(true)).GetAwaiter().GetResult();throw new Exception("cancel ignored");}catch(OperationCanceledException){}
            AssertVersion(Active(LoadState())["微信"]==first.sha,"cancelled batch changed active version");
            var bad=new GitInfo{path="Icons/Fake.ico",sha=new string('a',40)};
            try{InstallBatch(new[]{second,bad},get,CancellationToken.None).GetAwaiter().GetResult();throw new Exception("invalid accepted");}
            catch(InvalidDataException){}
            AssertVersion(Active(LoadState())["微信"]==first.sha,"failed batch changed active version");
            InstallBatch(new[]{second},get,CancellationToken.None).GetAwaiter().GetResult();
            Library();AssertVersion(fetched==3&&Lookup("微信")!=previous,"cache reuse");
            app.old=previous+",0";SuggestVersion(app);AssertVersion(app.next==Lookup("微信"),"update suggestion");
            RevertBatch();Library();AssertVersion(Lookup("微信")==previous,"rollback");
            RevertBatch();Library();AssertVersion(Lookup("微信")==null,"initial rollback");
            File.WriteAllBytes(Path.Combine(lib,"微信.ico"),a);
            File.WriteAllText(Path.Combine(lib,"versions.txt"),first.sha+" 微信");
            Library();AssertVersion(Plan(new[]{second},true).Length==1,"pack update");
            InstallBatch(new[]{second},get,CancellationToken.None).GetAwaiter().GetResult();
            Library();AssertVersion(Managed(Lookup("微信")),"pack override");
            RevertBatch();Library();AssertVersion(!Managed(Lookup("微信")),"pack restore");
            File.WriteAllBytes(Path.Combine(lib,"微信.ico"),b);
            AssertVersion(Plan(new[]{second},true).Length==0,"local override");
            if(live)using(var http=GitClient("")){
                var entries=Catalog(http).GetAwaiter().GetResult();
                var e=entries.First(x=>x.ToString()=="迅雷");
                InstallBatch(new[]{e},x=>FetchIcon(http,x),CancellationToken.None).GetAwaiter().GetResult();
                AssertVersion(Active(LoadState())["迅雷"]==e.sha,"live");
                Console.WriteLine("Live catalog: "+entries.Length);
            }
            Console.WriteLine("Version tests passed");
        }finally{Directory.Delete(data,true);}
    }
}
class VersionTests {
    [STAThread] static void Main(string[] args){try{Studio.TestVersions(args.Contains("--live"));}catch(Exception ex){Console.WriteLine(ex.GetBaseException().Message+" "+ex.StackTrace);Environment.ExitCode=1;}}
}
