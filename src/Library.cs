// Remembers the words of every saved page, so they can be searched. One line of JSON a page, kept with the settings.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

public class Library {
    public class Entry { public string File = "", Title = "", Url = "", Text = "", Snippet = ""; public DateTime When; public int Rank; }
    readonly string file; readonly object gate = new object();
    HashSet<string> known;
    const int Most = 200000;   // letters kept from one page
    public Library(string folder) { file = Path.Combine(folder, "library.txt"); }

    static string Own(string path) { return path == null ? null : path.Replace('/', Path.DirectorySeparatorChar); }   // C:/a and C:\a are the same page
    static string Line(string path, string title, string url, DateTime when, string text) {
        text = Regex.Replace(text ?? "", @"[ \t\u00a0]*[\r\n]\s*", "\n"); text = Regex.Replace(text, @"[ \t\u00a0]+", " ").Trim(); if (text.Length > Most) text = text.Substring(0, Most);
        return Json.Write(new Dictionary<string, object> { { "file", Portable.Pack(path) }, { "when", when.ToString("s", CultureInfo.InvariantCulture) }, { "title", title }, { "url", url }, { "text", text } });
    }
    static Entry Read(string line) {
        try {
            var m = Json.Map(line); var e = new Entry { File = Own(Portable.Real(Json.Str(m, "file"))), Title = Json.Str(m, "title"), Url = Json.Str(m, "url"), Text = Json.Str(m, "text") };
            DateTime.TryParse(Json.Str(m, "when"), CultureInfo.InvariantCulture, DateTimeStyles.None, out e.When);
            return e.File == "" ? null : e;
        } catch (Exception) { return null; }   // a line that was cut off
    }
    static string FileOf(string line) { int i = line.IndexOf("\",\"when\":", StringComparison.Ordinal); if (i < 0 || !line.StartsWith("{\"file\":", StringComparison.Ordinal)) return ""; try { return Own(Portable.Real(Json.Read(line.Substring(8, i - 7)) as string)) ?? ""; } catch (Exception) { return ""; } }
    IEnumerable<string> Lines() { return File.Exists(file) ? File.ReadLines(file, Encoding.UTF8) : new string[0]; }
    HashSet<string> Known() { return known ?? (known = new HashSet<string>(Lines().Select(FileOf), StringComparer.OrdinalIgnoreCase)); }

    public void Add(string path, string title, string url, DateTime when, string text) {
        path = Own(path); lock (gate) { Directory.CreateDirectory(Path.GetDirectoryName(file)); Known().Add(path); File.AppendAllText(file, Line(path, title, url, when, text) + "\n", new UTF8Encoding(false)); }
    }
    /// The page with this file name, or null when it isn't one of the saved pages.
    public Entry Get(string path) { path = Own(path); lock (gate) { string l = Known().Contains(path) ? Lines().LastOrDefault(x => string.Equals(FileOf(x), path, StringComparison.OrdinalIgnoreCase)) : null; return l == null ? null : Read(l); } }

    static readonly CompareInfo compare = CultureInfo.InvariantCulture.CompareInfo;
    static int Find(string s, string w, int from = 0) { return s.IndexOf(w, from, StringComparison.OrdinalIgnoreCase); }
    /// The words to look for. "Words in quotes" stay together.
    public static List<string> Words(string query) { return Regex.Matches(query ?? "", "\"([^\"]+)\"|([^\\s\"]+)").Cast<Match>().Select(m => (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim()).Where(w => w != "").Take(12).ToList(); }
    /// Pages that hold every word. "Words in quotes" have to stand together. Pages whose title matches come first, then the newest.
    public List<Entry> Search(string query, int max, out int total) {
        var words = Words(query);
        total = 0; var hits = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase); if (words.Count == 0) return new List<Entry>();
        var quick = words.Select(w => w.Any(c => c == '"' || c == '\\' || c < ' ' || c == '<' || c == ' ') ? null : w).ToList();
        lock (gate) foreach (string line in Lines()) {
            if (quick.Any(w => w != null && Find(line, w) < 0)) { continue; }
            var e = Read(line); if (e == null) continue;
            string flat = e.Text.Replace('\n', ' ');
            if (!words.All(w => Find(e.Title, w) >= 0 || Find(flat, w) >= 0 || Find(e.Url, w) >= 0)) { hits.Remove(e.File); continue; }
            e.Rank = words.Count(w => Find(e.Title, w) >= 0);
            int at = words.Select(w => Find(flat, w)).Where(i => i >= 0).DefaultIfEmpty(0).Min(), from = Math.Max(0, at - 60);
            if (from > 0) { int sp = flat.IndexOf(' ', from); if (sp > 0 && sp < at) from = sp + 1; }
            e.Snippet = (from > 0 ? "…" : "") + flat.Substring(from, Math.Min(240, flat.Length - from)); e.Text = "";
            hits[e.File] = e;
        }
        var all = hits.Values.OrderByDescending(e => e.Rank).ThenByDescending(e => e.When).ToList(); var found = new List<Entry>();
        foreach (var e in all) if (File.Exists(e.File)) { total++; if (found.Count < max) found.Add(e); }
        return found;
    }
    /// Copies the list to another folder, with every page's place written the way put says.
    public static void Copy(string from, string to, Func<string, string> put) {
        var l = new Library(from); if (!File.Exists(l.file)) return;
        File.WriteAllLines(Path.Combine(to, "library.txt"), l.Lines().Select(s => new { Line = s, File = FileOf(s) }).Where(x => x.File != "").Select(x => "{\"file\":" + Json.Quote(put(x.File)) + x.Line.Substring(x.Line.IndexOf("\",\"when\":", StringComparison.Ordinal) + 1)), new UTF8Encoding(false));
    }
    public int Count { get { lock (gate) return Known().Count(x => x != ""); } }

    /// Takes in pages that were saved before there was a search, or that were moved here. Says how many it found.
    public int Scan(string folder, Func<bool> stop) {
        folder = Own(folder); int added = 0; var todo = new Queue<KeyValuePair<string, int>>(); todo.Enqueue(new KeyValuePair<string, int>(folder, 0)); int looked = 0;
        while (todo.Count > 0 && !stop() && looked < 50000) {
            var d = todo.Dequeue();
            try {
                foreach (string f in Directory.EnumerateFiles(d.Key, "*.html")) {
                    if (stop() || ++looked > 50000) return added;
                    if (((int)File.GetAttributes(f) & 0x441000) != 0) continue;   // OneDrive keeps it online only, and reading it would download it
                    lock (gate) if (Known().Contains(f)) continue;
                    var e = Old(f); if (e == null) continue;
                    Add(f, e.Title, e.Url, e.When, e.Text); added++;
                }
                if (d.Value < 4) foreach (string s in Directory.EnumerateDirectories(d.Key)) if ((File.GetAttributes(s) & (FileAttributes.ReparsePoint | FileAttributes.System)) == 0) todo.Enqueue(new KeyValuePair<string, int>(s, d.Value + 1));
            } catch (IOException) { } catch (UnauthorizedAccessException) { }   // not ours to read
        }
        return added;
    }
    /// Reads a page that Page Saver made earlier. Null for any other page.
    static Entry Old(string f) {
        var head = new char[4000]; int n;
        using (var r = new StreamReader(f, Encoding.UTF8)) n = r.ReadBlock(head, 0, head.Length);
        var m = Regex.Match(new string(head, 0, n), "<!-- Saved with Page Saver on (\\d{1,2} \\w+ \\d{4}) from (.*?) -->"); if (!m.Success) return null;
        string s = File.ReadAllText(f, Encoding.UTF8); var t = Regex.Match(s, "<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        var e = new Entry { File = f, Url = m.Groups[2].Value.Replace("- -", "--"), Title = t.Success ? WebUtility.HtmlDecode(t.Groups[1].Value).Trim() : Path.GetFileNameWithoutExtension(f), When = File.GetLastWriteTime(f) };
        s = Regex.Replace(s, "<(style|title|script|textarea)\\b.*?</\\1\\s*>|<!--.*?-->", " ", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        s = Regex.Replace(s, "</?(p|div|li|tr|h\\d|br|section|article|ul|table|td|dd|dt)\\b[^>]*>", "\n", RegexOptions.IgnoreCase);
        e.Text = WebUtility.HtmlDecode(Regex.Replace(s, "<[^>]*>", " "));
        return e;
    }
    /// Forgets the words of pages that were deleted. Pages on a drive that isn't plugged in are kept.
    public void Clean() {
        lock (gate) {
            if (!File.Exists(file)) return;
            Func<string, bool> gone = f => { try { return f == "" || !File.Exists(f) && Directory.Exists(Path.GetPathRoot(f)); } catch (ArgumentException) { return true; } };
            var dead = new HashSet<string>(Known().Where(gone), StringComparer.OrdinalIgnoreCase); if (dead.Count == 0) return;
            string temp = file + ".part";
            File.WriteAllLines(temp, Lines().Where(l => !dead.Contains(FileOf(l))), new UTF8Encoding(false));
            File.Delete(file); File.Move(temp, file); known = null;
        }
    }
}
