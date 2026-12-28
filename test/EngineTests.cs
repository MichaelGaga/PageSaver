using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks;
static class T {
    static int ok,bad; static readonly object L=new object();
    static void Is(string n,bool g,string more=""){ lock(L){ if(g) ok++; else {bad++; Console.WriteLine("BAD "+n+" "+(more.Length>500?more.Substring(0,500):more));} } }
    static string lib=File.ReadAllText("../src/page.js"), root;
    static async Task<Runner> Do(string name,string url,Action<Options> set,Func<Fake,Runner,string,Task> need=null,Func<Fake,Runner,Task> after=null){
        var f=new Fake(); var o=new Options{Parent=Path.Combine(root,name),WaitSeconds=1}; Directory.CreateDirectory(o.Parent); if(set!=null)set(o);
        await f.Go(url); var r=new Runner(f,lib,o);
        if(need!=null) r.NeedYou=w=>{ if(w!=null) need(f,r,w); };
        await r.Run(false); if(after!=null) await after(f,r); f.End(); return r;
    }
    static string Html(Runner r,int i){ return File.ReadAllText(Path.Combine(r.Folder,r.Pages[i].Html.Replace('\\','/'))); }
    static string Log(Runner r){ return r.Pages.Count+" pages, "+r.Result+" | "+string.Join(" ",r.Pages.Take(6).Select(p=>p.Url)); }
    static void Main(){ root=Path.Combine(Path.GetTempPath(),"pstest"+Process.GetCurrentProcess().Id); Runner.Speed=20; All().Wait(); Console.WriteLine(ok+" pass, "+bad+" fail"); Directory.Delete(root,true); Environment.Exit(bad>0?1:0); }
    static Task All(){ return Task.WhenAll(new Func<Task>[]{
        async()=>{ var r=await Do("next","https://t.test/next",null); Is("next",r.Pages.Count==4&&r.Result=="That was the last page.",Log(r));
            string h=Html(r,1); Is("offline picture",h.Contains("src=\"data:image/png;base64,")&&!h.Contains("src=\"http"),h); Is("css in",h.Contains("<style")&&h.Contains("url(\"data:image/png")&&!h.Contains("cid:"));
            Is("next joined",h.Contains("href=\"003%20-%20Next%20shop%2C%20page%203.html\""),h); Is("other links kept",h.Contains("href=\"https://t.test/about\"")); Is("doctype",h.StartsWith("<!DOCTYPE html>"));
            Is("files",string.Join("|",Directory.GetFiles(r.Folder).Select(Path.GetFileName).OrderBy(x=>x))==string.Join("|",Enumerable.Range(1,4).SelectMany(i=>new[]{"00"+i+" - Next shop, page "+i+".html","00"+i+" - Next shop, page "+i+".pdf"})),string.Join("|",Directory.GetFiles(r.Folder))); Is("no contents page",Directory.GetFileSystemEntries(r.Folder).Length==8); },
        async()=>{ Action<Options> o=x=>{x.FolderName="My set";x.PageName="shop";x.Pdf=false;}; var r=await Do("named","https://t.test/next",o); Is("my names",r.Folder.EndsWith("My set")&&string.Join("|",r.Pages.Select(p=>p.Html))=="shop 1.html|shop 2.html|shop 3.html|shop 4.html",r.Folder+string.Join("|",r.Pages.Select(p=>p.Html))); Is("my names joined",Html(r,0).Contains("href=\"shop%202.html\"")); r=await Do("named","https://t.test/next",o); Is("same name again",r.Folder.EndsWith("My set 2"),r.Folder); },
        async()=>{ var r=await Do("hash","https://t.test/next?page=2",x=>{x.FolderName="Set ##";x.PageName="p-###-end";x.Pdf=false;}); Is("a folder per page",string.Join("|",r.Pages.Select(p=>p.Html))=="Set 02\\p-002-end.html|Set 03\\p-003-end.html|Set 04\\p-004-end.html",Log(r)+string.Join("|",r.Pages.Select(p=>p.Html))); Is("joined across folders",Html(r,0).Contains("href=\"../Set%2003/p-003-end.html\"")); r=await Do("hash","https://t.test/next?page=2",x=>{x.FolderName="Set ##";x.PageName="p-###-end";x.Pdf=false;x.Max=1;}); Is("never overwrites",r.Pages[0].Html=="Set 02\\p-002-end 2.html",r.Pages[0].Html); },
        async()=>{ var r=await Do("nest","https://t.test/next",x=>x.Max=1); Is("one folder, files straight in it",Directory.GetDirectories(Path.Combine(root,"nest")).Length==1&&Directory.GetDirectories(r.Folder).Length==0);
            string first=r.Folder; r=await Do("nest","https://t.test/next",x=>{x.Max=1;x.Parent=first;}); Is("picked an earlier save as the place",Path.GetDirectoryName(r.Folder)==Path.Combine(root,"nest")&&Directory.GetDirectories(first).Length==0,r.Folder);
            r=await Do("nest","https://t.test/next",x=>{x.Max=1;x.FolderName="Mine";}); first=r.Folder; r=await Do("nest","https://t.test/next",x=>{x.Max=1;x.FolderName="Mine";x.Parent=first;}); Is("same for my own name",r.Folder==Path.Combine(root,"nest","Mine 2"),r.Folder);
            string plain=Path.Combine(root,"nest","FOC"); Directory.CreateDirectory(plain); r=await Do("nest","https://t.test/next",x=>{x.Max=1;x.Parent=plain;}); Is("an ordinary folder is left alone",Path.GetDirectoryName(r.Folder)==plain,r.Folder); },
        async()=>{ string plain=Path.Combine(root,"flat","Set","t.test - Old - 28 Dec 2026"); Action<Options> o=x=>{x.Max=2;x.Parent=plain;x.NewFolder=false;x.FolderName="Ignored ##";}; var r=await Do("flat","https://t.test/next",o);
            Is("no new folder",r.Folder==plain&&Directory.GetDirectories(plain).Length==0&&r.Pages.Count==2&&r.Pages.All(p=>File.Exists(Path.Combine(plain,p.Html))),Log(r)); Is("joined with no new folder",r.Pages[1].Html!=null&&Html(r,0).Contains("href=\""+Uri.EscapeDataString(r.Pages[1].Html)+"\""));
            var was=Directory.GetFiles(plain).ToDictionary(f=>f,f=>File.ReadAllText(f)); r=await Do("flat","https://t.test/next",o); Is("second save there leaves the first alone",Directory.GetFiles(plain).Length==was.Count*2&&was.All(k=>File.ReadAllText(k.Key)==k.Value),Log(r)); },
        async()=>{ var r=await Do("drop","https://t.test/drop",null); Is("drop-down",r.Pages.Count==3,Log(r)); },
        async()=>{ var r=await Do("count","https://t.test/count?page=1",null); Is("counts the address up",r.Pages.Count==3,Log(r)); },
        async()=>{ var r=await Do("fake","https://t.test/fake",x=>x.Max=3); Is("dead button, second choice",r.Pages.Count==3&&r.Pages[1].Url.EndsWith("/nums/page/2/"),Log(r)); },
        async()=>{ var r=await Do("swap","https://t.test/swap",null); Is("load more that swaps pages",r.Pages.Count==3&&Html(r,0).Contains("swap item 1<")&&Html(r,2).Contains("swap item 21<"),Log(r)); },
        async()=>{ var r=await Do("nums","https://t.test/nums",null); Is("numbers",r.Pages.Count==5&&r.Pages[4].Url.EndsWith("/page/5/"),Log(r)); },
        async()=>{ var r=await Do("limit","https://t.test/nums",o=>o.Max=2,null,async(f,x)=>{ Is("limit",x.Pages.Count==2&&x.CanGoOn,Log(x)); string was=x.Folder; await x.Run(true); Is("carry on",x.Pages.Count==4&&x.Folder==was&&x.Pages[3].Number==4,Log(x)); await x.Run(true); Is("carry on to the end",x.Pages.Count==5&&!x.CanGoOn,Log(x)); }); },
        async()=>{ var r=await Do("addr","https://t.test/gap",o=>{o.Way=Way.Numbers;o.Template="https://t.test/gap?p={page}";o.From=1;o.To=9;}); Is("address numbers stop at 404",r.Pages.Count==3&&r.Result=="That was the last page.",Log(r)); },
        async()=>{ var r=await Do("offset","https://t.test/offset",o=>{o.Way=Way.Numbers;o.Template="https://t.test/offset?start={page}";o.From=0;o.To=40;o.Step=10;}); Is("offset",r.Pages.Count==5&&r.Pages[4].Url.EndsWith("start=40"),Log(r)); },
        async()=>{ var r=await Do("repeat","https://t.test/repeat",null); Is("same page again stops",r.Pages.Count==3,Log(r)); },
        async()=>{ var r=await Do("circle","https://t.test/circle?p=1",null); Is("circle stops",r.Pages.Count==3,Log(r)); },
        async()=>{ var r=await Do("spa","https://t.test/spa",null); Is("same address app",r.Pages.Count==4,Log(r)); if(r.Pages.Count==4) Is("app content",Html(r,2).Contains("spa item 21<")&&!Html(r,2).Contains("spa item 11<")); },
        async()=>{ var r=await Do("more","https://t.test/more",null); Is("load more is one page",r.Pages.Count==1&&r.Result.Contains("one long page"),Log(r)); Is("load more has all",Html(r,0).Contains("more item 30<")&&Html(r,0).Contains("more item 1<")); },
        async()=>{ var r=await Do("sneaky","https://t.test/sneaky",null); Is("next that adds on",r.Pages.Count==1&&r.Result.Contains("one long page"),Log(r)); Is("sneaky has all",Html(r,0).Contains("sneaky item 120<")); Is("sneaky one file",Directory.GetFiles(r.Folder,"*.html").Length==1); },
        async()=>{ var r=await Do("busy","https://t.test/busy",null); Is("waits when busy",r.Pages.Count==3,Log(r)); },
        async()=>{ var r=await Do("dead","https://t.test/dead",null,null,async(f,x)=>{ Is("gives up when busy",x.Pages.Count==1&&x.CanGoOn&&x.Trouble,Log(x)); await f.Send("{\"do\":\"set\",\"signed\":true}"); await x.Run(true); Is("carries on after trouble",x.Pages.Count==3,Log(x)); }); },
        async()=>{ int asked=0; var r=await Do("human","https://t.test/human",null,async(f,x,w)=>{ asked++; await Task.Delay(300); await f.Send("{\"do\":\"set\",\"human\":true,\"open\":\"https://t.test/human?p=2\"}"); }); Is("human check waits",r.Pages.Count==3&&asked==1,asked+" "+Log(r)); },
        async()=>{ int asked=0; var r=await Do("member","https://t.test/member",null,async(f,x,w)=>{ asked++; await Task.Delay(300); await f.Send("{\"do\":\"set\",\"signed\":true,\"open\":\"https://t.test/home\"}"); }); Is("sign in waits and goes back",r.Pages.Count==3&&asked==1&&r.Pages[1].Url.EndsWith("p=2"),asked+" "+Log(r)); },
        async()=>{ var r=await Do("one","https://t.test/next",o=>{o.Way=Way.One;o.Pdf=false;o.Picture=true;}); Is("one page",r.Pages.Count==1&&r.Result=="Page saved."&&r.Pages[0].Pictures.Count==1&&r.Pages[0].Pdf==null,Log(r)); },
        async()=>{ var r=await Do("gal","https://t.test/gal",null); Is("1 2 Next in a gallery list",r.Pages.Count==2&&r.Pages[1].Url.EndsWith("/gal/2")&&!r.CanGoOn,Log(r)); },
        async()=>{ var r=await Do("same","https://t.test/same",null); Is("links to the same address",r.Pages.Count==3,Log(r)); },
        async()=>{ var r=await Do("li","https://t.test/li",null); Is("list items as buttons",r.Pages.Count==3,Log(r)); },
        async()=>{ var r=await Do("plain","https://t.test/plain",null); Is("no pagination",r.Pages.Count==1&&r.Result.StartsWith("Only one page was found."),Log(r)); },
        async()=>{ var r=await Do("pick","https://t.test/next",o=>{o.Way=Way.Pointed;o.Pointed="{\"path\":\"div.pagination > a\",\"text\":\"Next\",\"hint\":\"\",\"rel\":\"\",\"tag\":\"A\"}";}); Is("pointed",r.Pages.Count==4,Log(r)); },
        async()=>{ Runner x=null; var r=await Do("stop","https://t.test/nums",o=>{o.WaitSeconds=5;},null,null); Is("stop setup",r.Pages.Count==5); var f=new Fake(); await f.Go("https://t.test/nums"); x=new Runner(f,lib,new Options{Parent=Path.Combine(root,"stop"),WaitSeconds=3}); x.Added=s=>{ if(s.Number==2) x.AskStop(); }; await x.Run(false); Is("stop",x.Pages.Count==2&&x.CanGoOn&&x.Folder.EndsWith(" 2026 (2)"),Log(x)+x.Folder); f.End(); },
        async()=>{ var r=await Do("disk","https://t.test/next",o=>o.Parent=Path.DirectorySeparatorChar=='/'?"/proc/nothing":"Q:\\nothing"); Is("can't save",r.Pages.Count==0&&r.Trouble,Log(r)); },
    }.Select(f=>Guard(f))); }
    static async Task Guard(Func<Task> f){ try{ await f(); }catch(Exception e){ Is("threw",false,e.ToString()); } }
}
