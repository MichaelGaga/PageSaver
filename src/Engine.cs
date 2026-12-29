// The run itself: wait for a page, save it, find the way to the next one, repeat. Knows nothing about the window.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

/// What the run needs from a browser.
public interface IPage {
    bool Loading { get; }
    int Status { get; }        // the site's answer for the last page it opened, such as 200 or 404; 0 when unknown
    string Failure { get; }    // why the last page didn't open, or null
    string Address { get; }
    Task Go(string url);       // opens an address and waits until it has loaded or failed
    Task<string> Js(string code);
    Task<string> Snapshot();
    Task Pdf(string file);
    Task<List<byte[]>> Pictures(int width, int height);
    Task<List<byte[]>> Thumbs(List<int[]> boxes);   // a small picture of each place on the page (left, top, width, height), null where it can't
}

/// One thing a page lists, such as a product or a gallery.
public class Item {
    public string Name = "", Url = "", Price = "", Image = "", More = "", Missed;   // Missed says why its page wasn't saved
    public int Page, Number; public bool File; public byte[] Thumb; public Saved Saved;
}

public enum Way { Auto, Pointed, Numbers, One }

public class Options {
    public bool Html = true, Pdf = true, Picture;
    public Way Way = Way.Auto;
    public string Pointed = "";              // the button you pointed at, as JSON
    public string Template = ""; public int From = 1, To = 1, Step = 1;
    public int Max = 50, WaitSeconds = 2;
    public string Parent = "";               // where the new folder goes
    public bool NewFolder = true;            // false puts the files straight into Parent
    public string FolderName = "", PageName = "";   // yours, with # where the page number goes; empty uses the site's own
    public bool Items; public int MaxItems = 500;   // saves the page of every item on the list too
    public bool Sheet;                       // puts the items in an Excel file
    public HashSet<string> Seen;             // when set, only items that aren't in here are saved, and the list pages aren't
    public bool CaughtUp;                    // everything older is in Seen, so it can stop at the first page with nothing new
    public HashSet<int> LastPrint;           // for a page with no list: what it looked like last time
    public int PersonMinutes;                // how long to wait for someone to do a human check or sign-in; 0 waits as long as it takes
    public string Words = "";                // only items that hold these words are taken
    public List<Item> Chosen; public string Title = "";   // these items and nothing else, from a list that was read before, and what that list was called
    public bool Look;                        // reads the page and says what's on it, and saves nothing
    public Options Copy() { return (Options)MemberwiseClone(); }
}

public class Runner {
    enum Kind { End, Limit, Page, Final }   // Page is trouble with one page only, so an item can be passed over
    class Stop : Exception { public readonly bool More; public readonly Kind Kind; public Stop(string why, bool more, Kind kind) : base(why) { More = more; Kind = kind; } }

    readonly IPage page;
    readonly string lib;
    public readonly Options Opt;
    public string Folder, StartUrl = "", Site = "";
    public DateTime Started;
    public readonly List<Saved> Pages = new List<Saved>();       // the list pages
    public readonly List<Saved> ItemPages = new List<Saved>();   // the pages of the items on them
    public readonly List<Item> Items = new List<Item>();
    public List<Saved> All { get { return Pages.Concat(ItemPages).ToList(); } }
    public string SheetFile;
    public readonly HashSet<string> Skipped = new HashSet<string>();   // items without the words
    public Dictionary<string, object> WayOn = new Dictionary<string, object>(); public List<object> Buttons = new List<object>();   // what a look found
    public string ListTitle { get { return listTitle; } }
    public HashSet<int> NewPrint;            // for a page with no list, when it was looked at for changes
    public bool ReachedEnd;                  // saw every page and every item
    public string Count { get { return ItemPages.Count == 0 && Opt.Seen == null ? Many(Pages.Count, "page") : Pages.Count == 0 ? Many(ItemPages.Count, "item") : Many(Pages.Count, "page") + " and " + Many(ItemPages.Count, "item"); } }
    static string Many(int n, string what) { return n + " " + what + (n == 1 ? "" : "s"); }
    readonly List<string> visited = new List<string>();   // every list page it has been on
    readonly HashSet<string> had = new HashSet<string>();
    string key = "", lastList = ""; int itemAt, itemLimit, unseen; bool listOver, away, skipSign, inItems;
    readonly List<HashSet<int>> prints = new List<HashSet<int>>();
    string nextUrl; int limit, number, first = 1; bool loadedAll, moreIsNext, counting;

    // The window sets these to follow along, and calls the four below them.
    public Action<string> Say = delegate { };
    public Action<string> NeedYou = delegate { };   // null when it's sorted
    public Action<Saved> Added = delegate { };
    bool stop, paused, carryOn;
    public bool Paused { get { return paused; } set { paused = value; } }
    public void AskStop() { stop = true; }
    public void CarryOn() { carryOn = true; }
    public string At = ""; public bool Going { get { return visited.Count > 0 || Opt.Chosen != null || Opt.Way == Way.Numbers; } }   // where it was when it ended, and whether it had begun
    /// The browser has been somewhere else since, so it goes back to the list before carrying on.
    public void Leave() { away = true; }
    public string Result = ""; public bool CanGoOn, Trouble;
    public static double Speed = 1;   // tests run faster

    public Runner(IPage page, string lib, Options opt) { this.page = page; this.lib = lib; Opt = opt; }

    // ------------------------------------------------------------ talking to the page
    async Task Wait(int ms) {
        double left = ms / Speed;
        do {
            if (stop) throw new Stop("Stopped.", true, Kind.Final);
            int step = (int)Math.Max(1, Math.Min(100, left));
            await Task.Delay(step);
            if (!paused) left -= step;
        } while (left > 0 || paused);
    }
    public static async Task<object> Ask(IPage page, string lib, string call) {
        for (int i = 0; ; i++) {
            string r = null;
            try {
                r = await page.Js("(function(){return window.__pageSaver&&document.body?window.__pageSaver." + call + ":'__none'})()");
                if (r == "\"__none\"") { await page.Js(lib + "\n;0"); r = await page.Js("(function(){return window.__pageSaver&&document.body?window.__pageSaver." + call + ":'__none'})()"); }
            } catch (Exception) { if (i >= 20) throw; }   // the page was changing just then
            if (r != null && r != "\"__none\"" && r != "") return Json.Read(r);
            if (i >= 20) return null;
            await Task.Delay((int)(300 / Speed));
        }
    }
    Task<object> Ask(string call) { return Ask(page, lib, call); }
    async Task<Dictionary<string, object>> AskMap(string call) { return await Ask(call) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
    async Task<HashSet<int>> Print() {
        var l = await Ask("print()") as List<object> ?? new List<object>();
        return new HashSet<int>(l.OfType<double>().Select(d => (int)d));
    }
    static int Differ(HashSet<int> a, HashSet<int> b) { return a.Count + b.Count - 2 * a.Count(b.Contains); }
    static int New(HashSet<int> before, HashSet<int> now) { return now.Count(x => !before.Contains(x)); }

    /// Waits until the page has loaded and stopped filling itself in.
    async Task Settle() {
        double nodes = -1, text = -1; int still = 0;
        for (int i = 0; i < 90 && still < 4; i++) {
            await Wait(250);
            if (page.Loading && i < 80) { still = 0; continue; }
            var p = await AskMap("pulse()");
            bool same = Json.Num(p, "nodes") == nodes && Json.Num(p, "text") == text && (Json.Yes(p, "ready") || i > 40);
            still = same ? still + 1 : 0;
            nodes = Json.Num(p, "nodes"); text = Json.Num(p, "text");
        }
    }
    /// Settles, then deals with whatever is in the way: a human check, a sign-in, a busy site or a missing page.
    public const string AFile = "it's a file, not a page";
    async Task Ready(bool arrived) {
        for (int busy = 0; ; ) {
            await Settle();
            if (await Ask("block()") as string == "human") {
                await Person("human", "This site wants to check you're human. Do the check in the page and I'll carry on by myself.");
                continue;
            }
            if (!arrived) return;
            int s = page.Status; string bad = page.Failure;
            if (bad == AFile) { Trouble = !inItems; throw new Stop(inItems ? "It's a file, not a page." : "The next page wouldn't open: " + bad + ".", true, Kind.Page); }
            if (bad != null || s == 429 || s >= 500) {
                if (++busy > 3) { Trouble = true; throw new Stop(bad != null ? "The next page wouldn't open: " + bad : "The site is too busy or is turning visits away (error " + s + ").", true, Kind.Page); }
                int wait = bad != null ? 10 * busy : 30 * busy;
                Say((bad != null ? "The page didn't open" : "The site says slow down") + ". Trying again in " + wait + " seconds");
                await Wait(wait * 1000);
                await page.Go(nextUrl ?? page.Address);
                continue;
            }
            if (s == 404 || s == 410) throw new Stop(inItems ? "The page is gone." : "That was the last page.", false, inItems ? Kind.Page : Kind.End);
            if (s == 401 || s == 403) { Trouble = true; throw new Stop("The site wouldn't show the " + (inItems ? "" : "next ") + "page (error " + s + ").", true, Kind.Page); }
            if (inItems && (skipSign || Json.Num(await AskMap("pulse()"), "text") > 1500)) return;   // a sign-in box beside a page you can read
            if (await Ask("block()") as string == "signin" && new[] { "none", "guess" }.Contains(Json.Str(await AskMap("find()"), "kind"))) {
                string want = nextUrl;
                await Person("signin", "This site wants you to sign in. Do it in the page and I'll carry on by myself.");
                if (inItems) skipSign = true;
                await Settle();
                if (want != null && Names.NoHash(page.Address) != Names.NoHash(want)) { await page.Go(want); continue; }
            }
            return;
        }
    }
    async Task Person(string kind, string words) {
        carryOn = false; bool late = false; var began = DateTime.UtcNow;
        NeedYou(words);
        try {
            while (!carryOn && !late && (page.Loading || await Ask("block()") as string == kind)) { await Wait(1000); late = Opt.PersonMinutes > 0 && (DateTime.UtcNow - began).TotalMinutes * Speed > Opt.PersonMinutes; }
        } finally { NeedYou(null); }
        if (late) { Trouble = true; throw new Stop(kind == "human" ? "This site wants to check you're human, and nobody was there to do it." : "This site wants you to sign in, and nobody was there to do it.", true, Kind.Final); }
        if (carryOn && kind == "human") { carryOn = false; if (await Ask("block()") as string == kind) { Trouble = true; throw new Stop("The site's human check is still showing.", true, Kind.Final); } }
    }

    // ------------------------------------------------------------ one page
    /// Scrolls down so pictures that wait to be seen get loaded. With grow, keeps going while the page adds more.
    async Task<bool> Fill(bool grow) {
        await Ask("wake()");
        double first = Json.Num(await AskMap("info()"), "height"), height = first; int rounds = 1; bool grew = false;
        for (int i = 0; i < 4000; i++) {
            var d = await AskMap("down()");
            await Wait(120);
            if (!grow && Json.Num(d, "at") > first * 1.5 + 2000) break;
            if (!Json.Yes(d, "end")) continue;
            if (!grow) break;
            if (rounds >= limit) break;
            double was = Json.Num(d, "height"); bool more = false;
            for (int t = 0; t < 12 && !more; t++) {
                await Wait(300);
                if (t == 5) await Ask("bottom()");
                more = Json.Num(await AskMap("pulse()"), "height") > was + 200 || await ScrollHeight() > was + 200;
            }
            if (!more) break;
            grew = true; rounds++;
            Say("This page keeps loading as it scrolls. Part " + rounds + " loaded");
            if (Opt.WaitSeconds > 0) await Wait(Opt.WaitSeconds * 500);
            await Ask("wake()");
        }
        await Ask("top()");
        for (int i = 0; i < 32 && Json.Num(await AskMap("pulse()"), "waiting") > 0; i++) await Wait(250);
        await Wait(200);
        return grew;
    }
    async Task<double> ScrollHeight() { var o = await Ask("bottom()"); return o is double ? (double)o : 0; }

    /// Makes the folder, the first time there is something to put in it.
    void Place(string siteTitle) {
        if (Folder != null) return;
        Started = DateTime.Now;
        string place = Opt.NewFolder ? Names.Beside(Opt.Parent, Opt.FolderName) : Opt.Parent, made = place;
        if (Opt.NewFolder && !Opt.FolderName.Contains("#")) {   // with a #, each page gets a folder of its own
            string title = Names.Safe(Regex.Replace(siteTitle, @"[\s,|(\[–-]*\bpage\s*\d+(\s*of\s*\d+)?[\])]*", "", RegexOptions.IgnoreCase), 50);
            string folder = Opt.FolderName.Trim() != "" ? Names.Safe(Opt.FolderName, 100) : Names.Safe(Site + " - " + title, 90) + " - " + Day(Started, "d MMM yyyy");
            made = Path.Combine(place, Names.Free(place, folder, x => Directory.Exists(x) || File.Exists(x), Opt.FolderName.Trim() == ""));
        }
        Directory.CreateDirectory(made); Folder = made;
    }
    static string Day(DateTime d, string how) { return d.ToString(how, System.Globalization.CultureInfo.InvariantCulture); }
    string listTitle = "";
    /// Notes where the run started, on its first page.
    async Task Begin(Dictionary<string, object> info) {
        if (Site != "") return;
        Site = Names.Host(page.Address); if (Site == "") Site = "Saved pages";
        listTitle = Json.Str(info, "title");
        first = Opt.Way == Way.Numbers && Opt.Step == 1 ? Opt.From : (int)Json.Num(new Dictionary<string, object> { { "n", await Ask("at()") } }, "n");
    }

    /// Takes what's wanted from the list page that is open: the page itself, and the items on it.
    async Task Take() {
        await Ask("hide()");
        var info = await AskMap("info()");
        await Begin(info);
        var print = await Print();
        int n = first + number;
        if (Opt.Seen != null) {   // only what's new
            Say("Looking for new items on page " + n);
            int before = unseen, listed = await Gather(n);
            if (listed == 0 && visited.Count == 0) {   // no list here, so the page itself is what may have changed
                NewPrint = print;
                bool same = Opt.LastPrint != null && Differ(Opt.LastPrint, print) <= Math.Max(2, print.Count / 50);
                if (!same) await SaveList(info, n);
                visited.Add(page.Address); listOver = true;
                throw new Stop(same ? "Nothing changed on this page." : Opt.LastPrint == null ? "Page saved." : "This page changed, so it's saved again.", false, Kind.End);
            }
            Went(print); Added(null);
            if (unseen == before && Opt.CaughtUp) throw new Stop(Items.Count == 0 ? "Nothing new." : "The rest was saved before.", false, Kind.End);
            return;
        }
        await SaveList(info, n);
        if (Opt.Items || Opt.Sheet) await Gather(n);
        Went(print); Added(Pages[Pages.Count - 1]);
    }
    void Went(HashSet<int> print) { prints.Add(print); visited.Add(lastList = page.Address); number++; nextUrl = null; }
    async Task SaveList(Dictionary<string, object> info, int n) {
        var p = new Saved { Number = n };
        Say("Saving page " + n);
        string title = Json.Str(info, "title"); if (title == "") title = "Page " + n;
        await Store(p, info, n, Opt.PageName.Trim() != "" ? Names.Safe(Names.Counted(Opt.PageName.Trim(), n, Opt.Way != Way.One), 100) : n.ToString("000") + " - " + Names.Safe(title, 60));
        Pages.Add(p);
    }

    /// Reads the items on the page and keeps the ones it doesn't have. Says how many the page lists.
    async Task<int> Gather(int n) {
        var m = await AskMap("items(" + Json.Quote(key) + ")");
        object o; m.TryGetValue("items", out o); var list = (o as List<object> ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();
        if (key == "") key = Json.Str(m, "key");
        var added = new List<Item>(); var words = Library.Words(Opt.Words); var boxes = new List<int[]>();
        foreach (var d in list) {
            string url = Json.Str(d, "url"), k = Names.NoHash(url).TrimEnd('/');
            if (k == "" || !had.Add(k) || Opt.Seen != null && Opt.Seen.Contains(k)) continue;
            unseen++;
            if (words.Count > 0) { string all = Json.Str(d, "name") + "\n" + Json.Str(d, "price") + "\n" + Json.Str(d, "more"); if (words.Any(w => all.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0)) { Skipped.Add(k); continue; } }
            added.Add(new Item { Name = Json.Str(d, "name"), Url = url, Price = Json.Str(d, "price"), Image = Json.Str(d, "image"), More = Json.Str(d, "more"), File = Json.Yes(d, "file"), Page = n, Number = Items.Count + added.Count + 1 });
            object b; d.TryGetValue("box", out b); var box = b as List<object>;
            boxes.Add(box == null || box.Count < 4 ? null : box.Select(x => x is double ? (int)Math.Max(0, Math.Min(1e8, (double)x)) : 0).ToArray());
        }
        if (Opt.Sheet && added.Count > 0 && Items.Count < 3000) try {   // past that many, Excel gets slow
            var pics = await page.Thumbs(boxes);
            for (int i = 0; i < added.Count && i < pics.Count; i++) added[i].Thumb = pics[i];
        } catch (Exception) { }   // the list still has the picture's address
        Items.AddRange(added);
        return list.Count;
    }

    /// Writes the open page to disk in the forms you ticked.
    async Task Store(Saved p, Dictionary<string, object> info, int listPage, string name) {
        p.Title = Json.Str(info, "title"); p.Url = page.Address; p.Text = await Ask("text()") as string ?? "";
        if (p.Title == "") p.Title = "Page " + p.Number;
        try {
            Place(listTitle);
            string sub = "";
            if (Opt.NewFolder && Opt.FolderName.Contains("#")) sub = Names.Safe(Names.Counted(Opt.FolderName, listPage, false), 100) + "\\";
            if (sub != "") Directory.CreateDirectory(In(sub));
            name = sub + Names.Free(In(sub), name, x => File.Exists(x + ".html") || File.Exists(x + ".pdf") || File.Exists(x + ".png") || File.Exists(x + " (part 1).png"));   // never over an older save
            if (Opt.Html) {
                string note = "Saved with Page Saver on " + Day(DateTime.Now, "d MMMM yyyy") + " from " + p.Url;
                string snap = null, html = null;
                try { snap = await page.Snapshot(); } catch (Exception) { }
                if (snap != null) try { html = await Task.Run(() => OneFile.Convert(snap, note)); } catch (Exception) { }
                if (html == null) {
                    string code = Json.Read(await page.Js("document.documentElement.outerHTML")) as string ?? "", at = p.Url;
                    html = await Task.Run(() => OneFile.Plain("<!DOCTYPE html>" + code, at, note));
                }
                p.Html = name + ".html";
                string text = html;
                await Task.Run(() => File.WriteAllText(In(p.Html), text, new UTF8Encoding(false)));
            }
            if (Opt.Pdf) { p.Pdf = name + ".pdf"; await page.Pdf(In(p.Pdf)); }
            if (Opt.Picture) {
                var pics = await page.Pictures((int)Json.Num(info, "width"), (int)Json.Num(info, "height"));
                for (int i = 0; i < pics.Count; i++) {
                    string f = name + (pics.Count > 1 ? " (part " + (i + 1) + ")" : "") + ".png"; byte[] data = pics[i];
                    await Task.Run(() => File.WriteAllBytes(In(f), data));
                    p.Pictures.Add(f);
                }
            }
        } catch (Exception e) {
            if (e is Stop) throw;
            Trouble = true;
            throw new Stop("Couldn't save page " + p.Number + ": " + e.Message, true, Kind.Final);
        }
    }

    /// Opens every item that was found and saves its page.
    async Task SaveItems() {
        inItems = true; string keep = nextUrl; int row = 0;
        try {
            for (; itemAt < Items.Count; itemAt++) {
                var it = Items[itemAt];
                if (it.File) { it.Missed = "It's a file, not a page."; continue; }
                var list = Pages.FirstOrDefault(p => Same(p.Url, it.Url)); if (list != null) { it.Saved = list; continue; }
                if (ItemPages.Count >= itemLimit) throw new Stop("Stopped at your limit of " + Many(itemLimit, "item") + ".", true, Kind.Limit);
                if (Opt.WaitSeconds > 0) await Wait(Opt.WaitSeconds * 1000);
                Say("Item " + (itemAt + 1) + " of " + Items.Count + ": " + (it.Name.Length > 60 ? it.Name.Substring(0, 60) + "…" : it.Name));
                away = true; nextUrl = it.Url;
                try {
                    string was = page.Address;
                    await page.Go(it.Url); await Ready(true);
                    if (Same(page.Address, was) && !Same(was, it.Url)) throw new Stop("It didn't open as a page.", true, Kind.Page);   // a download, usually
                    await Fill(false); await Ask("hide()");
                    var p = new Saved { Number = it.Number, Item = true };
                    var info = await AskMap("info()");
                    string title = Names.Safe(it.Name != "" ? it.Name : Json.Str(info, "title"), 60);
                    await Store(p, info, it.Page, Opt.Seen != null && !Opt.NewFolder ? Day(DateTime.Now, "d MMM yyyy") + " - " + title : "Item " + it.Number.ToString("000") + " - " + title);
                    it.Saved = p; it.Missed = null; ItemPages.Add(p); row = 0; Added(p);
                } catch (Stop s) {
                    if (s.Kind != Kind.Page) throw;
                    Trouble = false; it.Missed = s.Message;
                    if (++row >= 5) { Trouble = true; itemAt -= 4; throw new Stop("Five items in a row wouldn't open. The last one: " + s.Message, true, Kind.Final); }
                }
            }
        } finally { inItems = false; nextUrl = keep; }
    }
    static bool Same(string a, string b) { return Names.NoHash(a).TrimEnd('/') == Names.NoHash(b).TrimEnd('/'); }
    /// Goes back to the list after saving items, to carry on from there.
    async Task Back() {
        away = false;
        if (nextUrl != null || Opt.Way == Way.Numbers || visited.Count == 0) return;
        Say("Going back to the list"); await page.Go(lastList); await Ready(false); await Fill(false);
        var now = await Print(); var was = prints[prints.Count - 1];
        if (was.Count(now.Contains) < was.Count * 0.6) throw new Stop("This site can't be picked up in the middle of its list. Save it again with a bigger limit.", false, Kind.End);
    }
    public string In(string file) { return Path.Combine(Folder, file.Replace('\\', Path.DirectorySeparatorChar)); }

    // ------------------------------------------------------------ moving on
    Task<Dictionary<string, object>> FindWay() { return AskMap(Opt.Way == Way.Pointed ? "findPicked(" + Opt.Pointed + ")" : "find()"); }

    /// Presses a load more button until there's no more, or enough. False when the button swaps the page instead of adding to it.
    async Task<bool> LoadMore() {
        for (int part = 2; part <= limit; part++) {
            var w = await FindWay();
            if (Json.Str(w, "kind") != "more" && !(loadedAll && Json.Str(w, "kind") == "next")) return true;
            var before = await Print(); string old = page.Address;
            await Ask("go(true)");
            bool more = false;
            for (int i = 0; i < 60 && !more; i++) { await Wait(250); if (page.Loading) continue; more = New(before, await Print()) >= 3; }
            if (!more) return true;
            await Settle();
            if (part == 2) { var now = await Print(); if (before.Count(now.Contains) < before.Count * 0.8 && now.Count < before.Count * 1.4) return false; }
            Say("Pressed " + Json.Str(w, "text") + ". Part " + part + " loaded");
            if (Opt.WaitSeconds > 0) await Wait(Opt.WaitSeconds * 1000);
        }
        return true;
    }

    /// Goes to the next page. False when there isn't one.
    async Task<bool> Next() {
        if (Opt.Way == Way.One) return false;
        if (nextUrl != null) { await page.Go(nextUrl); await Ready(true); return Fresh(await Print()); }   // carrying on after trouble
        if (Opt.Way == Way.Numbers) {
            long n = Opt.From + (long)visited.Count * Opt.Step;
            if (n > Opt.To) return false;
            Say("Opening page " + n);
            nextUrl = Opt.Template.Replace("{page}", n.ToString());
            await page.Go(nextUrl); await Ready(true);
            return Fresh(await Print());
        }
        for (int tries = 0; tries < 3; tries++) {   // when one way leads nowhere, the next best is tried
            var w = await FindWay();
            string kind = Json.Str(w, "kind"), href = Json.Str(w, "href"), old = page.Address;
            if (kind == "none" || kind == "end" || kind == "" || kind == "more" && !moreIsNext) return false;
            if (kind == "guess") { if (visited.Count > 1 && !counting) return false; counting = true; }   // only when the site never had a button
            if (href != "" && Names.NoHash(href) != Names.NoHash(old) && visited.Any(p => Names.NoHash(p) == Names.NoHash(href))) {   // goes round in a circle
                if (kind == "head" || kind == "guess" || Opt.Way == Way.Pointed) return false;
                await Ask("dud()"); continue;
            }
            Say("Going to page " + (first + number));
            var before = await Print();
            nextUrl = href == "" || Names.NoHash(href) == Names.NoHash(old) ? null : href;
            if (kind == "head" || kind == "guess") await page.Go(href);
            else {
                await Ask("go(false)");
                if (!await Moved(before, old)) {
                    if (nextUrl != null) await page.Go(nextUrl);   // the link did nothing, so open its address
                    else { if (Opt.Way == Way.Pointed) return false; await Ask("dud()"); continue; }
                }
            }
            await Ready(true);
            var after = await Print();
            int kept = before.Count(after.Contains);
            if (kind == "guess" && (after.Count < before.Count * 0.4 || kept < Math.Min(8, before.Count * 0.1))) return false;   // counted past the end, or it wasn't a page number
            if (nextUrl == null && visited.Count == 1 && page.Address == old && kept >= before.Count * 0.985 && after.Count > before.Count + 3) {
                // the button added to the page instead of changing it, so this is one long page
                loadedAll = true; await LoadMore(); await Fill(false);
                Forget(); await Take();
                return false;
            }
            return Fresh(after);
        }
        return false;
    }
    /// True once the page has changed after a press.
    async Task<bool> Moved(HashSet<int> before, string old) {
        bool loaded = false; int same = 0;
        for (int i = 0; i < 48; i++) {
            await Wait(250);
            if (page.Loading) { i = Math.Min(i, 20); loaded = true; continue; }
            if (page.Address != old) return true;
            if (New(before, await Print()) >= (i < 20 ? 3 : 1)) return true;
            if (loaded && ++same > 12) return false;   // it only opened the same page again
        }
        return false;
    }
    bool Fresh(HashSet<int> now) {
        foreach (var p in prints) if (Differ(p, now) <= 1) return false;
        return true;
    }
    void Forget() {   // page 1 is about to be saved again, with everything on it
        foreach (var p in Pages) foreach (string f in new[] { p.Html, p.Pdf }.Concat(p.Pictures)) if (f != null) try { File.Delete(In(f)); } catch (IOException) { }
        Pages.Clear(); prints.Clear(); visited.Clear(); Items.Clear(); had.Clear(); Skipped.Clear(); number = 0;
    }

    // ------------------------------------------------------------ the whole run
    /// Runs until the last page, the limit, or Stop. With more, carries on in the same folder after an earlier run.
    public async Task Run(bool more) {
        carryOn = Trouble = CanGoOn = ReachedEnd = false; Result = "";
        limit = more ? visited.Count + Opt.Max : Opt.Max; itemLimit = ItemPages.Count + Opt.MaxItems;
        try {
            if (Opt.Look) { await LookAt(); ReachedEnd = true; return; }
            if (Opt.Chosen != null && !listOver) {
                Items.AddRange(Opt.Chosen.Select(i => new Item { Name = i.Name, Url = i.Url, Price = i.Price, Image = i.Image, More = i.More, File = i.File, Page = i.Page, Number = i.Number, Thumb = i.Thumb }));
                Site = Names.Host(Items[0].Url); listTitle = Opt.Title; listOver = true;
            }
            if (!listOver) try { Result = await List(more); listOver = true; } catch (Stop s) {
                if (s.Kind != Kind.End && s.Kind != Kind.Limit) throw;
                Result = s.Message; CanGoOn = s.More; listOver = !s.More;
            }
            if (Opt.Items && itemAt < Items.Count) { await SaveItems(); }
            if (Result == "") Result = "That was everything.";
            ReachedEnd = true;
            int missed = Items.Count(i => i.Missed != null);
            if ((Opt.Items || Opt.Sheet) && Items.Count == 0 && Skipped.Count > 0 && Opt.Seen == null) Result += " None of the " + Many(Skipped.Count, "item") + " had those words.";
            else if (Opt.Items && Items.Count == 0 && Opt.Seen == null && Pages.Count > 0) Result += " I couldn't find a list of items on " + (Pages.Count == 1 ? "this page." : "these pages.");
            else if (missed > 0) Result += " " + Many(missed, "item") + " couldn't be saved.";
        } catch (Stop s) { Result = s.Message; CanGoOn = s.More || !listOver; } catch (Exception e) { Result = "Something went wrong: " + e.Message; Trouble = CanGoOn = true; }
        finally { At = page == null ? "" : page.Address; stop = paused = false; }
        if (All.Count > 1 && Opt.Html) try { await Task.Run(() => Links.Join(Folder, All)); } catch (IOException) { }
        if (Opt.Sheet && Items.Count > 0) try { Place(listTitle); await Task.Run(() => WriteSheet()); } catch (Exception e) { Result += " The Excel list couldn't be written: " + e.Message; Trouble = true; }
    }
    /// Reads the page without saving it: the items, the way on it would take, and what else can be pressed.
    async Task LookAt() {
        Say("Looking at the page"); await Ready(false); StartUrl = page.Address;
        WayOn = await FindWay(); Buttons = await Ask("buttons()") as List<object> ?? new List<object>();
        await Fill(false); await Begin(await AskMap("info()"));
        await Gather(first); Result = "Looked at the page. Nothing was saved.";
    }
    void WriteSheet() {
        for (int i = 0; ; i++) {
            if (SheetFile == null || i > 0) SheetFile = Path.Combine(Folder, Names.Free(Folder, "Excel list", x => File.Exists(x + ".xlsx")) + ".xlsx");
            try { global::Sheet.Write(SheetFile, Site, Items); return; } catch (IOException) { if (i > 2 || !File.Exists(SheetFile)) throw; }   // it's open in Excel, so this one gets a new name
        }
    }
    /// Goes through the list pages, and says how it ended.
    async Task<string> List(bool more) {
        if (away) await Back();
        if (!more || visited.Count == 0) {
            if (Opt.Way == Way.Numbers) { limit = int.MaxValue; if (!await Next()) throw new Stop("There was nothing to save.", false, Kind.End); await Fill(false); await Take(); }
            else {
                Say("Waiting for the page to finish loading"); await Ready(false);
                var w = Opt.Way == Way.One ? new Dictionary<string, object>() : await FindWay();
                string kind = Json.Str(w, "kind");
                StartUrl = page.Address;
                if (kind == "more") {
                    if (await LoadMore()) loadedAll = true;
                    else { moreIsNext = true; await page.Go(StartUrl); await Ready(false); }   // it swaps pages, so start over and save each one
                }
                if (await Fill(kind == "none" && Opt.Way == Way.Auto)) loadedAll = true;
                await Take();
                if (loadedAll) return "Everything it loaded is saved as one long page.";
            }
        } else if (Opt.Way == Way.Numbers) limit = int.MaxValue;
        while (Opt.Way != Way.One) {
            if (visited.Count >= limit) throw new Stop("Stopped at your limit of " + Many(limit, "page") + ".", true, Kind.Limit);
            if (Opt.WaitSeconds > 0) await Wait(Opt.WaitSeconds * 1000);
            if (!await Next()) break;
            await Fill(false);
            await Take();
        }
        return Opt.Way == Way.One ? "Page saved." : visited.Count == 1 && Opt.Way == Way.Pointed && !loadedAll ? "Your button didn't lead to another page, so one page was saved." : loadedAll ? "Everything it loaded is saved as one long page." : visited.Count == 1 && Opt.Seen == null ? "Only one page was found. If you can see a Next button, save again with I'll point at the button." : "That was the last page.";
    }
}
