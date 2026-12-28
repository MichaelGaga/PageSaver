// File names, reading JSON, and turning what the browser hands over into one HTML file that opens offline.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

/// Just enough JSON to talk to the page.
public static class Json {
    public static object Read(string s) { int i = 0; return Value(s ?? "null", ref i); }
    public static Dictionary<string, object> Map(string s) { return Read(s) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
    public static string Str(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }
    public static double Num(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) && v is double ? (double)v : 0; }
    public static bool Yes(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) && v is bool && (bool)v; }

    static void Space(string s, ref int i) { while (i < s.Length && s[i] <= ' ') i++; }
    [ThreadStatic] static int deep;
    static object Value(string s, ref int i) { if (deep > 200) throw new FormatException("Too many layers"); deep++; try { return Inner(s, ref i); } finally { deep--; } }
    static object Inner(string s, ref int i) {
        Space(s, ref i);
        if (i >= s.Length) return null;
        char c = s[i];
        if (c == '"') return Text(s, ref i);
        if (c == '{') {
            var m = new Dictionary<string, object>(); i++;
            while (true) {
                Space(s, ref i);
                if (i >= s.Length || s[i] == '}') { i++; return m; }
                if (s[i] == ',') { i++; continue; }
                string k = Text(s, ref i); Space(s, ref i); i++;   // the colon
                m[k] = Value(s, ref i);
            }
        }
        if (c == '[') {
            var l = new List<object>(); i++;
            while (true) {
                Space(s, ref i);
                if (i >= s.Length || s[i] == ']') { i++; return l; }
                if (s[i] == ',') { i++; continue; }
                l.Add(Value(s, ref i));
            }
        }
        int from = i;
        while (i < s.Length && ",]} \r\n\t".IndexOf(s[i]) < 0) i++;
        if (i == from) throw new FormatException("Not JSON");
        string w = s.Substring(from, i - from);
        if (w == "true") return true;
        if (w == "false") return false;
        if (w == "null" || w == "undefined") return null;
        return double.Parse(w, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
    static string Text(string s, ref int i) {
        var b = new StringBuilder(); i++;
        while (i < s.Length) {
            int run = i;
            while (i < s.Length && s[i] != '"' && s[i] != '\\') i++;
            b.Append(s, run, i - run);
            if (i >= s.Length || s[i] == '"') { i++; break; }
            char e = s[i + 1]; i += 2;
            if (e == 'u') { b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber)); i += 4; }
            else b.Append(e == 'n' ? '\n' : e == 'r' ? '\r' : e == 't' ? '\t' : e == 'b' ? '\b' : e == 'f' ? '\f' : e);
        }
        return b.ToString();
    }
    public static string Write(object v) { var b = new StringBuilder(); Write(v, b); return b.ToString(); }
    static void Write(object v, StringBuilder b) {
        if (v == null) b.Append("null");
        else if (v is string) b.Append(Quote((string)v));
        else if (v is bool) b.Append((bool)v ? "true" : "false");
        else if (v is double) b.Append(((double)v).ToString("R", CultureInfo.InvariantCulture));
        else if (v is Dictionary<string, object>) { int n = 0; b.Append('{'); foreach (var kv in (Dictionary<string, object>)v) { if (n++ > 0) b.Append(','); b.Append(Quote(kv.Key)).Append(':'); Write(kv.Value, b); } b.Append('}'); }
        else if (v is System.Collections.IEnumerable) { int n = 0; b.Append('['); foreach (object x in (System.Collections.IEnumerable)v) { if (n++ > 0) b.Append(','); Write(x, b); } b.Append(']'); }
        else b.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
    }
    public static string Quote(string s) {
        var b = new StringBuilder("\"");
        foreach (char c in s ?? "") {
            if (c == '"' || c == '\\') b.Append('\\').Append(c);
            else if (c < ' ' || c == '\u2028' || c == '\u2029' || c == '<') b.Append("\\u").Append(((int)c).ToString("x4"));
            else b.Append(c);
        }
        return b.Append('"').ToString();
    }
}

public static class Names {
    /// Words that are safe as a Windows file or folder name.
    public static string Safe(string s, int max) {
        var b = new StringBuilder();
        foreach (char c in s ?? "") b.Append(c < ' ' || "\\/:*?\"<>|".IndexOf(c) >= 0 ? ' ' : c);
        s = Regex.Replace(b.ToString(), @"\s+", " ").Trim(' ', '.');
        if (s.Length > max) {
            s = s.Substring(0, max);
            if (char.IsHighSurrogate(s[s.Length - 1])) s = s.Substring(0, s.Length - 1);
            int cut = s.LastIndexOf(' ');
            if (cut > max * 0.6) s = s.Substring(0, cut);
            s = s.Trim(' ', '.', '-', ',');
        }
        if (Regex.IsMatch(s, @"^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", RegexOptions.IgnoreCase)) s = "_" + s;
        return s == "" ? "Page" : s;
    }
    public static string Host(string url) {
        Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return "";
        return u.Host.StartsWith("www.") ? u.Host.Substring(4) : u.Host;
    }
    /// Puts the page number where the # is: # gives 1, ## gives 01, ### gives 001. Without one it goes at the end.
    public static string Counted(string name, long n, bool addToEnd) {
        if (!name.Contains("#")) return addToEnd ? name.TrimEnd() + " " + n : name;
        return Regex.Replace(name, "#+", m => n.ToString(new string('0', m.Length)));
    }
    /// Where a new save goes. When the chosen place is itself an earlier save, that's the folder above it, so saves sit side by side and never inside each other.
    public static string Beside(string place, string folderName) {
        string mine = folderName.Trim() == "" || folderName.Contains("#") ? null : Safe(folderName, 100);
        while (true) {
            string p = place.TrimEnd('\\', '/'), name = Path.GetFileName(p), above = Path.GetDirectoryName(p);
            bool earlier = name != null && above != null && (Regex.IsMatch(name, @"^\S+\.\S+ - .+ - \d{1,2} [A-Z][a-z]{2} \d{4}( \(\d+\))?$") || mine != null && Regex.IsMatch(name, "^" + Regex.Escape(mine) + @"( \d+)?$", RegexOptions.IgnoreCase));
            if (!earlier) return place;
            place = above;
        }
    }
    /// A name that isn't taken yet: Set, Set 2, Set 3.
    public static string Free(string parent, string name, Func<string, bool> taken, bool brackets = false) {
        string p = name;
        for (int i = 2; taken(Path.Combine(parent, p)); i++) p = name + (brackets ? " (" + i + ")" : " " + i);
        return p;
    }
    /// What was typed in the address box, as an address. Empty when it can't be one.
    public static string Address(string s) {
        s = (s ?? "").Trim().Trim('"');
        if (s == "") return "";
        if (Regex.IsMatch(s, @"^[a-zA-Z]:\\") || s.StartsWith("file:")) { Uri f; return Uri.TryCreate(s, UriKind.Absolute, out f) ? f.AbsoluteUri : ""; }
        if (!Regex.IsMatch(s, @"^https?://", RegexOptions.IgnoreCase)) {
            if (Regex.IsMatch(s, @"^[a-z][a-z0-9+.-]*:(?!\d)", RegexOptions.IgnoreCase) || s.Contains(" ")) return "";
            s = (Regex.IsMatch(s, @"^(localhost|\d+\.\d+\.\d+\.\d+)([:/]|$)") ? "http://" : "https://") + s;
        }
        Uri u;
        return Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Host.Contains(".") || u.Host == "localhost") ? u.AbsoluteUri : "";
    }
    public static string NoHash(string u) { int i = (u ?? "").IndexOf('#'); return i < 0 ? u ?? "" : u.Substring(0, i); }
}

/// Turns the browser's own page snapshot (MHTML) into one ordinary HTML file with its pictures, styles and fonts inside.
public class OneFile {
    class Part { public string Type = "", Url = "", Id = "", Charset = ""; public byte[] Data; }
    readonly Dictionary<string, Part> parts = new Dictionary<string, Part>(StringComparer.Ordinal);
    Part first;

    public static string Convert(string mhtml, string note) {
        var o = new OneFile();
        o.Load(mhtml);
        if (o.first == null) throw new FormatException("The page snapshot was empty");
        return o.Document(o.first, note, 0);
    }
    /// Used when no snapshot can be made: the page's own code, with links pointing at the real site.
    public static string Plain(string html, string url, string note) {
        var o = new OneFile();
        o.first = new Part { Type = "text/html", Url = url, Data = Encoding.UTF8.GetBytes(html), Charset = "utf-8" };
        return o.Document(o.first, note, 0);
    }

    // ------------------------------------------------------------ taking the snapshot apart
    void Load(string s) {
        int end = HeadEnd(s, 0);
        var m = Regex.Match(s.Substring(0, end), "boundary=\"?([^\"\\r\\n;]+)", RegexOptions.IgnoreCase);
        if (!m.Success) throw new FormatException("Not a page snapshot");
        string line = "--" + m.Groups[1].Value;
        int at = s.IndexOf(line, end, StringComparison.Ordinal);
        while (at >= 0) {
            int start = at + line.Length;
            if (start + 1 < s.Length && s[start] == '-' && s[start + 1] == '-') break;
            start = s.IndexOf('\n', start) + 1;
            int next = s.IndexOf("\n" + line, start, StringComparison.Ordinal);
            if (next < 0) next = s.Length;
            Add(s, start, next);
            at = next >= s.Length ? -1 : next + 1;
        }
    }
    static int HeadEnd(string s, int from) {
        int a = s.IndexOf("\r\n\r\n", from, StringComparison.Ordinal), b = s.IndexOf("\n\n", from, StringComparison.Ordinal);
        return a >= 0 && (b < 0 || a < b) ? a + 4 : b >= 0 ? b + 2 : s.Length;
    }
    void Add(string s, int start, int end) {
        int body = Math.Min(HeadEnd(s, start), end);
        string head = Regex.Replace(s.Substring(start, body - start), "\r?\n[ \t]+", " ");
        var p = new Part(); string code = "";
        foreach (string h in head.Split('\n')) {
            int c = h.IndexOf(':'); if (c < 0) continue;
            string k = h.Substring(0, c).Trim().ToLowerInvariant(), v = h.Substring(c + 1).Trim();
            if (k == "content-type") {
                p.Type = v.Split(';')[0].Trim().ToLowerInvariant();
                var cs = Regex.Match(v, "charset=\"?([^\";]+)", RegexOptions.IgnoreCase); if (cs.Success) p.Charset = cs.Groups[1].Value;
            } else if (k == "content-location") p.Url = v;
            else if (k == "content-id") p.Id = "cid:" + v.Trim('<', '>');
            else if (k == "content-transfer-encoding") code = v.ToLowerInvariant();
        }
        if (end > body && s[end - 1] == '\r') end--;
        p.Data = code == "base64" ? Base64(s, body, end) : code == "quoted-printable" ? Quoted(s, body, end) : Encoding.UTF8.GetBytes(s.Substring(body, end - body));
        if (first == null && p.Type == "text/html") first = p;
        if (p.Url != "" && !parts.ContainsKey(Names.NoHash(p.Url))) parts[Names.NoHash(p.Url)] = p;
        if (p.Id != "") parts[p.Id] = p;
    }
    static byte[] Base64(string s, int a, int b) { try { return System.Convert.FromBase64String(s.Substring(a, b - a)); } catch (FormatException) { return new byte[0]; } }
    static byte[] Quoted(string s, int a, int b) {
        var o = new MemoryStream(b - a);
        for (int i = a; i < b; i++) {
            char c = s[i];
            if (c == '=') {
                if (i + 1 < b && s[i + 1] == '\n') { i++; continue; }
                if (i + 2 < b && s[i + 1] == '\r' && s[i + 2] == '\n') { i += 2; continue; }
                int h = i + 2 < b ? Hex(s[i + 1]) * 16 + Hex(s[i + 2]) : -1;
                if (h >= 0) { o.WriteByte((byte)h); i += 2; continue; }
            }
            if (c < 128) o.WriteByte((byte)c); else { var u = Encoding.UTF8.GetBytes(c.ToString()); o.Write(u, 0, u.Length); }
        }
        return o.ToArray();
    }
    static int Hex(char c) { return c >= '0' && c <= '9' ? c - '0' : c >= 'A' && c <= 'F' ? c - 'A' + 10 : c >= 'a' && c <= 'f' ? c - 'a' + 10 : -1000; }
    static string Decode(Part p) {
        string cs = p.Charset;
        if (cs == "") {
            string top = Encoding.ASCII.GetString(p.Data, 0, Math.Min(p.Data.Length, 3000));
            var m = Regex.Match(top, p.Type == "text/css" ? "^@charset \"([^\"]+)\"" : "<meta[^>]+charset=[\"']?([\\w-]+)", RegexOptions.IgnoreCase);
            if (m.Success) cs = m.Groups[1].Value;
        }
        Encoding e = Encoding.UTF8;
        if (cs != "" && !cs.ToLowerInvariant().StartsWith("utf-8")) try { e = Encoding.GetEncoding(cs); } catch (Exception) { }
        return e.GetString(p.Data).TrimStart('\ufeff');
    }

    // ------------------------------------------------------------ putting it together as one page
    class Page { public string Base; public Dictionary<string, int> Uses = new Dictionary<string, int>(); public Dictionary<string, string> Shared = new Dictionary<string, string>(); }

    Part Find(string url, string from) {
        if (string.IsNullOrEmpty(url)) return null;
        url = url.Trim();
        Part p;
        if (parts.TryGetValue(Names.NoHash(url), out p)) return p;
        string full = Full(url, from);
        return parts.TryGetValue(Names.NoHash(full), out p) ? p : null;
    }
    static string Full(string url, string from) {
        url = (url ?? "").Trim();
        if (url == "" || Regex.IsMatch(url, @"^[a-z][a-z0-9+.-]*:", RegexOptions.IgnoreCase)) return url;
        Uri b, u;
        return Uri.TryCreate(from, UriKind.Absolute, out b) && Uri.TryCreate(b, url, out u) ? u.AbsoluteUri : url;
    }
    static string Data(Part p) { return "data:" + (p.Type == "" ? "application/octet-stream" : p.Type) + ";base64," + System.Convert.ToBase64String(p.Data); }
    static string Esc(string s) { return s.Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;"); }
    static string Unesc(string s) { return s.IndexOf('&') < 0 ? s : System.Net.WebUtility.HtmlDecode(s); }

    static readonly Regex cssUrl = new Regex(@"(@import\s+)?url\(\s*(?:""((?:[^""\\]|\\.)*)""|'((?:[^'\\]|\\.)*)'|([^)""'\s]*))\s*\)|@import\s+(?:""([^""]*)""|'([^']*)')|@font-face|\}", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    string Css(string css, string from, Page page, int depth) {
        bool font = false;
        css = Regex.Replace(css, "^\\s*@charset\\s+\"[^\"]*\";?", "", RegexOptions.IgnoreCase);
        return cssUrl.Replace(css, m => {
            if (m.Value == "}") { font = false; return "}"; }
            if (m.Value.Length == 10 && m.Value[1] != 'i') { font = true; return m.Value; }
            string u = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Success ? m.Groups[4].Value : m.Groups[5].Success ? m.Groups[5].Value : m.Groups[6].Value;
            u = Regex.Replace(u, @"\\([0-9a-fA-F]{1,6})\s?", x => char.ConvertFromUtf32(Math.Min(0xd7ff, System.Convert.ToInt32(x.Groups[1].Value, 16)))).Replace("\\", "");
            bool import = m.Groups[1].Success || m.Groups[5].Success || m.Groups[6].Success;
            if (u == "" || u.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || u[0] == '#') return m.Value;
            var p = Find(u, from);
            if (p == null) return (import ? "@import " : "") + "url(\"" + Full(u, from).Replace("\"", "%22") + "\")";
            if (import) {
                if (depth > 5) return "";
                string inner = Css(Decode(p), p.Url.StartsWith("cid:") ? from : p.Url, new Page { Base = page.Base }, depth + 1);
                return "@import url(\"data:text/css;base64," + System.Convert.ToBase64String(Encoding.UTF8.GetBytes(inner)) + "\")";
            }
            int hash = u.IndexOf('#');
            if (font || depth > 0 || hash >= 0 || p.Data.Length < 3000 || !p.Type.StartsWith("image/")) return "url(\"" + Data(p) + (hash >= 0 ? u.Substring(hash) : "") + "\")";
            string key = Names.NoHash(p.Url), name;   // a picture many rules share is kept once
            if (!page.Shared.TryGetValue(key, out name)) page.Shared[key] = name = "--saved-picture-" + (page.Shared.Count + 1);
            return "var(" + name + ")";
        });
    }

    static readonly Regex attr = new Regex(@"([^\s=""'<>/]+)(?:\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s""'>]+)))?", RegexOptions.Compiled);
    static readonly HashSet<string> rawTags = new HashSet<string> { "script", "style", "textarea", "title", "noscript", "xmp" };

    string Document(Part doc, string note, int depth) {
        string s = Decode(doc), url = doc.Url.StartsWith("cid:") ? "" : doc.Url;
        var page = new Page { Base = url };
        var bm = Regex.Match(s.Substring(0, Math.Min(s.Length, 200000)), "<base\\s[^>]*href=\"([^\"]+)\"", RegexOptions.IgnoreCase);
        if (bm.Success) page.Base = Full(Unesc(bm.Groups[1].Value), url);
        var o = new StringBuilder(s.Length * 2);
        const string slot = "\u0001styles\u0001";
        bool placed = false; string pictureSource = null; int inPicture = 0;
        string top = "<meta charset=\"utf-8\">" + slot;

        int i = 0;
        while (i < s.Length) {
            int lt = s.IndexOf('<', i);
            if (lt < 0) { o.Append(s, i, s.Length - i); break; }
            o.Append(s, i, lt - i);
            if (string.CompareOrdinal(s, lt, "<!--", 0, 4) == 0) { int e = s.IndexOf("-->", lt + 4, StringComparison.Ordinal); i = e < 0 ? s.Length : e + 3; continue; }
            if (lt + 1 < s.Length && s[lt + 1] == '!') { int e = s.IndexOf('>', lt); if (e < 0) e = s.Length - 1; o.Append(s, lt, e + 1 - lt); i = e + 1; continue; }
            if (lt + 1 >= s.Length || !(char.IsLetter(s[lt + 1]) || s[lt + 1] == '/')) { o.Append('<'); i = lt + 1; continue; }
            int gt = TagEnd(s, lt + 1);
            string tag = s.Substring(lt, gt + 1 - lt);
            i = gt + 1;
            if (tag[1] == '/') {
                if (Regex.IsMatch(tag, "^</picture", RegexOptions.IgnoreCase) && inPicture > 0) { inPicture--; pictureSource = null; }
                if (!Regex.IsMatch(tag, "^</(base|script|noscript)\\b", RegexOptions.IgnoreCase)) o.Append(tag);
                continue;
            }
            int ne = 1; while (ne < tag.Length && !char.IsWhiteSpace(tag[ne]) && tag[ne] != '>' && tag[ne] != '/') ne++;
            string name = tag.Substring(1, ne - 1), low = name.ToLowerInvariant();

            string raw = null;
            if (rawTags.Contains(low) && !tag.EndsWith("/>")) {
                int e = s.IndexOf("</" + name, i, StringComparison.OrdinalIgnoreCase); if (e < 0) e = s.Length;
                raw = s.Substring(i, e - i); i = e;
            }
            if (low == "script" || low == "noscript" || low == "base") { continue; }

            var a = new List<KeyValuePair<string, string>>();
            foreach (Match m in attr.Matches(tag, ne)) {
                string k = m.Groups[1].Value;
                string v = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Success ? m.Groups[4].Value : null;
                if (k.StartsWith("on", StringComparison.OrdinalIgnoreCase) || k == "nonce" || k == "integrity" || k == "crossorigin") continue;
                a.Add(new KeyValuePair<string, string>(k, v == null ? null : Unesc(v)));
            }
            string rel = Get(a, "rel") ?? "", equiv = (Get(a, "http-equiv") ?? "").ToLowerInvariant();
            if (low == "meta" && (Get(a, "charset") != null || equiv == "content-type" || equiv == "content-security-policy" || equiv == "refresh")) continue;
            if (low == "link") {
                string href = Get(a, "href") ?? "", lr = " " + rel.ToLowerInvariant() + " ";
                if (Regex.IsMatch(lr, " (preload|modulepreload|prefetch|preconnect|dns-prefetch|prerender|manifest|serviceworker) ")) continue;
                if (lr.Contains(" stylesheet ")) {
                    if (lr.Contains(" alternate ") ) continue;
                    var css = Find(href, page.Base);
                    if (css != null) {
                        string media = Get(a, "media");
                        o.Append("<style").Append(string.IsNullOrEmpty(media) ? "" : " media=\"" + Esc(media) + "\"").Append('>')
                            .Append(Css(Decode(css), css.Url.StartsWith("cid:") ? page.Base : css.Url, page, 0).Replace("</", "<\\/")).Append("</style>");
                        continue;
                    }
                }
            }
            if (low == "picture") { inPicture++; pictureSource = null; }
            if (low == "source" && inPicture > 0) { if (pictureSource == null) pictureSource = Present(Get(a, "srcset"), page.Base); continue; }
            if (low == "img") {
                string found = Present(Get(a, "srcset"), page.Base), src = Get(a, "src");
                if (Find(src, page.Base) == null) src = found ?? (inPicture > 0 ? pictureSource : null) ?? src;
                else if (found != null) src = found;
                Drop(a, "srcset"); Drop(a, "sizes"); Drop(a, "loading"); Drop(a, "src");
                if (src != null) a.Insert(0, new KeyValuePair<string, string>("src", src));
            }
            if (low == "iframe" || low == "frame") {
                var f = Find(Get(a, "src"), page.Base);
                Drop(a, "srcdoc"); Drop(a, "loading");
                if (f != null && f.Type.StartsWith("text/html") && depth < 5) {
                    Drop(a, "src");
                    string inner = Document(f, "", depth + 1);
                    a.Add(low == "iframe" ? new KeyValuePair<string, string>("srcdoc", inner)
                        : new KeyValuePair<string, string>("src", "data:text/html;charset=utf-8;base64," + System.Convert.ToBase64String(Encoding.UTF8.GetBytes(inner))));
                }
            }
            if (low == "template") for (int x = 0; x < a.Count; x++) if (a[x].Key == "shadowmode") a[x] = new KeyValuePair<string, string>("shadowrootmode", a[x].Value);

            o.Append('<').Append(name);
            foreach (var kv in a) {
                string k = kv.Key.ToLowerInvariant(), v = kv.Value;
                if (v != null && v != "") {
                    if (k == "style") v = Css(v, page.Base, page, 0);
                    else if (k == "src" || k == "poster" || k == "background" || k == "data" || (k == "href" || k == "xlink:href") && low != "a" && low != "area") {
                        var p = v.StartsWith("data:") ? null : Find(v, page.Base);
                        int hash = v.IndexOf('#');
                        v = v[0] == '#' ? v : p != null && !p.Type.StartsWith("text/html") ? Data(p) + (hash > 0 ? v.Substring(hash) : "") : Full(v, page.Base);
                    } else if (k == "href") {
                        if (v.TrimStart().StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)) v = "#";
                        else {
                            v = v[0] == '#' ? v : Full(v, page.Base);
                            int hash = v.IndexOf('#');
                            if (hash > 0 && v.Substring(0, hash) == Names.NoHash(url)) v = v.Substring(hash);   // a jump inside this page
                        }
                    } else if (k == "action" || k == "formaction") v = Full(v, page.Base);
                    else if (k == "srcset") continue;
                }
                o.Append(' ').Append(kv.Key);
                if (v != null) o.Append("=\"").Append(Esc(v)).Append('"');
            }
            o.Append(tag.EndsWith("/>") ? "/>" : ">");
            if (raw != null) o.Append(low == "style" ? Css(raw, page.Base, page, 0) : raw);
            if (!placed && low == "head") { o.Append(top); placed = true; }
        }
        string all = o.ToString();
        if (!placed) {
            var h = Regex.Match(all, "<html[^>]*>|<!doctype[^>]*>", RegexOptions.IgnoreCase | RegexOptions.RightToLeft);
            all = h.Success ? all.Insert(h.Index + h.Length, "<head>" + top + "</head>") : top + all;
        }
        var share = new StringBuilder();
        if (page.Shared.Count > 0) {
            share.Append("<style>:root,:host{");
            foreach (var kv in page.Shared) share.Append(kv.Value).Append(":url(\"").Append(Data(parts[kv.Key])).Append("\");");
            share.Append("}</style>");
        }
        int si = all.IndexOf(slot, StringComparison.Ordinal);
        all = all.Substring(0, si) + share + all.Substring(si + slot.Length);
        if (string.IsNullOrEmpty(note)) return all;
        int d = 0;   // the note goes after the doctype, or old browsers change how the page looks
        var dt = Regex.Match(all, @"^\s*<!doctype[^>]*>", RegexOptions.IgnoreCase); if (dt.Success) d = dt.Length;
        return all.Insert(d, "\r\n<!-- " + note.Replace("--", "- -") + " -->\r\n");
    }
    static int TagEnd(string s, int i) {
        char q = '\0';
        for (; i < s.Length; i++) {
            char c = s[i];
            if (q != '\0') { if (c == q) q = '\0'; }
            else if ((c == '"' || c == '\'') && s[i - 1] == '=') q = c;
            else if (c == '>') return i;
        }
        return s.Length - 1;
    }
    static string Get(List<KeyValuePair<string, string>> a, string k) { foreach (var x in a) if (string.Equals(x.Key, k, StringComparison.OrdinalIgnoreCase)) return x.Value ?? ""; return null; }
    static void Drop(List<KeyValuePair<string, string>> a, string k) { a.RemoveAll(x => string.Equals(x.Key, k, StringComparison.OrdinalIgnoreCase)); }
    /// The size from a srcset that the browser really loaded.
    string Present(string srcset, string from) {
        if (string.IsNullOrEmpty(srcset)) return null;
        foreach (Match m in Regex.Matches(srcset, @"\s*([^\s]+?)(?:\s+[\d.]+[wxh])*\s*(?:,\s|,(?=\S)|$)")) if (Find(m.Groups[1].Value, from) != null) return m.Groups[1].Value;
        return null;
    }
}

/// One saved page.
public class Saved { public bool Item; public int Number; public string Title = "", Url = "", Text = "", Html, Pdf; public List<string> Pictures = new List<string>(); }

public static class Links {
    /// Makes Next and the page numbers inside the saved pages open the saved copies.
    public static void Join(string folder, List<Saved> pages) {
        var map = new Dictionary<string, string>();
        var twice = new HashSet<string>();
        foreach (var p in pages) {
            if (p.Html == null) continue;
            string k = Key(p.Url);
            if (map.ContainsKey(k)) twice.Add(k); else map[k] = p.Html;
        }
        foreach (string k in twice) map.Remove(k);   // sites that keep one address for every page
        if (map.Count < 2) return;
        foreach (var p in pages) {
            if (p.Html == null) continue;
            string file = Path.Combine(folder, p.Html.Replace('\\', Path.DirectorySeparatorChar)), s = File.ReadAllText(file, Encoding.UTF8);
            var b = new StringBuilder(s.Length); int from = 0, at; bool changed = false;
            while ((at = s.IndexOf(" href=\"http", from, StringComparison.Ordinal)) >= 0) {
                int a = at + 7, z = s.IndexOf('"', a); if (z < 0) break;
                b.Append(s, from, a - from);
                string to;
                if (z - a < 2000 && map.TryGetValue(Key(System.Net.WebUtility.HtmlDecode(s.Substring(a, z - a))), out to)) { b.Append(Way(p.Html, to)); changed = true; }
                else b.Append(s, a, z - a);
                from = z;
            }
            if (changed) File.WriteAllText(file, b.Append(s, from, s.Length - from).ToString(), new UTF8Encoding(false));
        }
    }
    /// The link from one saved page to another, which may sit in a folder beside it.
    static string Way(string from, string to) {
        string[] f = from.Split('\\'), t = to.Split('\\');
        if (f.Length == t.Length && f.Take(f.Length - 1).SequenceEqual(t.Take(t.Length - 1))) return Uri.EscapeDataString(t[t.Length - 1]);
        return string.Concat(Enumerable.Repeat("../", f.Length - 1)) + string.Join("/", t.Select(Uri.EscapeDataString));
    }
    static string Key(string u) { return Names.NoHash(u).TrimEnd('/'); }
}
