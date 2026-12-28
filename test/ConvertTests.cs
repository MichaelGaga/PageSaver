using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
static class T {
    static int ok,bad; static void Is(string n,bool g,string more=""){ if(g) ok++; else {bad++; Console.WriteLine("BAD "+n+" "+more);} }
    static readonly string big=Convert.ToBase64String(new byte[6000]), png="iVBORw0KGgo=";
    static string Part(string type,string loc,string enc,string body,string id=null){ return "------X--\r\nContent-Type: "+type+"\r\n"+(id==null?"":"Content-ID: <"+id+">\r\n")+"Content-Transfer-Encoding: "+enc+"\r\nContent-Location: "+loc+"\r\n\r\n"+body+"\r\n"; }
    static string Qp(string s){ return s.Replace("=","=3D"); }
    static string M(params string[] p){ return "From: <Saved by Blink>\r\nMIME-Version: 1.0\r\nContent-Type: multipart/related;\r\n\ttype=\"text/html\";\r\n\tboundary=\"----X--\"\r\n\r\n\r\n"+string.Concat(p)+"------X----\r\n"; }
    static void Main(){
        string page="<!DOCTYPE html><html lang=\"en\"><head><meta http-equiv=\"Content-Type\" content=\"text/html; charset=UTF-8\"><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'\"><title>A &amp; B</title>"
          +"<link rel=\"stylesheet\" type=\"text/css\" href=\"cid:css-1@mhtml.blink\"><link rel=\"stylesheet\" href=\"https://x.y/s/main.css\" media=\"screen\"><link rel=\"preload\" href=\"https://x.y/a.js\"><link rel=\"icon\" href=\"https://x.y/i.png\"></head>"
          +"<body onload=\"evil()\" style=\"background: url(&quot;https://x.y/big.png&quot;);\"><img src=\"https://x.y/i.png\" srcset=\"https://x.y/i.png 1x, https://x.y/i2.png 2x\" sizes=\"100vw\" loading=\"lazy\" alt=\"a > b\">"
          +"<picture><source srcset=\"https://x.y/p.webp 300w, https://x.y/p2.webp 900w\" type=\"image/webp\"><img src=\"https://x.y/none.jpg\"></picture>"
          +"<a href=\"https://x.y/list?page=1#top\">Top</a><a href=\"/other?a=1&amp;b=2\">Other</a><a href=\"javascript:void(0)\">J</a>"
          +"<iframe src=\"cid:frame-2@mhtml.blink\" width=\"300\"></iframe><div><template shadowmode=\"open\"><p>Shadow</p></template></div>"
          +"<svg><use xlink:href=\"#ic\"></use></svg><script>alert(1)</script><noscript>no</noscript><textarea>a < b</textarea><p>caf=C3=A9 1 < 2</p></body></html>";
        string h=OneFile.Convert(M(
          Part("text/html","https://x.y/list?page=1","quoted-printable",Qp(page).Replace("caf=3DC3=3DA9","caf=C3=A9").Replace("lang=3D\"en\"","la=\r\nng=3D\"en\""),"frame-1@mhtml.blink"),
          Part("text/html","https://x.y/inner","quoted-printable",Qp("<html><head></head><body><img src=\"https://x.y/i.png\">Inner</body></html>"),"frame-2@mhtml.blink"),
          Part("text/css","cid:css-1@mhtml.blink","quoted-printable","@charset \"utf-8\";\r\n.a { background: url(\"https://x.y/big.png\"); } .b { background: url(big.png) }"),
          Part("text/css","https://x.y/s/main.css","quoted-printable","@charset \"utf-8\";\r\n@import url(\"more.css\"); @font-face { font-family: F; src: url(\"../f.woff2\") format(\"woff2\"); } .c { background: url('../big.png') } .d { background: url(\"https://z.z/away.png\") }"),
          Part("text/css","https://x.y/s/more.css","quoted-printable",".e { background: url(\"../i.png\") }"),
          Part("image/png","https://x.y/big.png","base64",big.Substring(0,76)+"\r\n"+big.Substring(76)), Part("image/png","https://x.y/i.png","base64",png), Part("image/webp","https://x.y/p2.webp","base64",png), Part("font/woff2","https://x.y/f.woff2","base64",big)),"Saved -- note");
        Is("doctype first",h.StartsWith("<!DOCTYPE html>")); Is("note",h.Contains("<!-- Saved - - note -->")); Is("one charset each for page and frame",h.Split(new[]{"charset"},StringSplitOptions.None).Length==3); Is("no csp",!h.Contains("Content-Security"));
        Is("no scripts",!h.Contains("<script")&&!h.Contains("evil")&&!h.Contains("<noscript")&&!h.Contains("</noscript")); Is("no cid",!h.Contains("cid:"));
        Is("quoted printable",h.Contains("<html lang=\"en\">")&&h.Contains("café 1 < 2"),h); Is("img",h.Contains("<img src=\"data:image/png;base64,"+png+"\" alt=\"a &gt; b\">"),h); Is("picture",h.Contains("<picture><img src=\"data:image/webp;base64,"+png+"\"></picture>"));
        Is("jump",h.Contains("<a href=\"#top\">")); Is("link kept",h.Contains("href=\"https://x.y/other?a=1&amp;b=2\"")); Is("js link",h.Contains("<a href=\"#\">J"));
        Is("frame",h.Contains("srcdoc=\"")&&h.Contains("Inner&lt;/body&gt;")&&h.Contains("width=\"300\"")); Is("shadow",h.Contains("shadowrootmode=\"open\""));
        Is("shared picture once",h.Split(new[]{"data:image/png;base64,"+big},StringSplitOptions.None).Length==2&&h.Contains(".b { background: var(--saved-picture-1) }"),""+h.Split(new[]{big},StringSplitOptions.None).Length);
        Is("font",h.Contains("url(\"data:font/woff2;base64,")); Is("away kept",h.Contains("https://z.z/away.png")); Is("import",h.Contains("@import url(\"data:text/css;base64,")); Is("media",h.Contains("<style media=\"screen\">")); Is("preload gone",!h.Contains("a.js")); Is("textarea",h.Contains("a < b</textarea>")); Is("svg use",h.Contains("xlink:href=\"#ic\""));
        Is("no slot left",!h.Contains("\u0001"));
        string w=OneFile.Convert(M(Part("text/html","https://x.y/","quoted-printable","<html><head><meta http-equiv=3D\"Content-Type\" content=3D\"text/html; charset=3Diso-8859-1\"></head><body>caf=E9</body></html>")),""); Is("old charset",w.Contains("café")&&w.Contains("charset=\"utf-8\""),w);
        string pl=OneFile.Plain("<!DOCTYPE html><html><head></head><body><img src=\"/a.png\"></body></html>","https://x.y/d/","n"); Is("plain",pl.Contains("src=\"https://x.y/a.png\""),pl);
        bool threw=false; try{ OneFile.Convert("nonsense",""); }catch(FormatException){threw=true;} Is("bad snapshot",threw);
        Is("names",Names.Safe("a/b:c*?\"<>| d.",50)=="a b c d"&&Names.Safe("CON",9)=="_CON"&&Names.Safe("",9)=="Page"&&Names.Safe(new string('x',80),60).Length==60);
        Is("address",Names.Address("example.com")=="https://example.com/"&&Names.Address("http://a.b/c")=="http://a.b/c"&&Names.Address("hello there")==""&&Names.Address("javascript:alert(1)")==""&&Names.Address("hello")==""&&Names.Address("site.com:8080/x")=="https://site.com:8080/x",Names.Address("site.com:8080/x"));
        Is("json",Json.Str(Json.Map("{\"a\":\"x\\u00e9\\n\\\"\",\"b\":[1,-2.5,true,null]}"),"a")=="xé\n\""&&Json.Read("null")==null&&(double)Json.Read("-12")==-12);
        // big page speed
        var sb=new StringBuilder("<html><head></head><body>"); for(int i=0;i<60000;i++) sb.Append("<div class=\"c\" style=\"color: red;\"><a href=\"https://x.y/i").Append(i).Append("\"><img src=\"https://x.y/i.png\"></a></div>"); 
        var t=System.Diagnostics.Stopwatch.StartNew(); OneFile.Convert(M(Part("text/html","https://x.y/","8bit",sb.ToString()),Part("image/png","https://x.y/i.png","base64",png)),""); Is("speed",t.ElapsedMilliseconds<8000,t.ElapsedMilliseconds+"ms");
        Console.WriteLine(ok+" pass, "+bad+" fail, big page "+t.ElapsedMilliseconds+" ms"); Environment.Exit(bad>0?1:0);
    }
}
