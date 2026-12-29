// Sites that are checked again by themselves, to save only what's new.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

public class Watch {
    public int Id, Hours = 24, Fails; public string Url = "", Name = "", Result = "Not checked yet."; public DateTime Next, Last;   // times are UTC
    public bool CaughtUp; public Options Opt = new Options(); public List<string> Seen = new List<string>(); public List<int> Print;
    public string Every { get { return Hours == 1 ? "every hour" : Hours == 24 ? "every day" : Hours == 168 ? "every week" : "every " + Hours + " hours"; } }

    /// What to save now: everything on the first go, then only what isn't in Seen.
    public Options Now() {
        var o = Opt.Copy(); o.Items = true; o.CaughtUp = CaughtUp; o.PersonMinutes = 10;
        o.Seen = new HashSet<string>(Seen); o.LastPrint = Print == null ? null : new HashSet<int>(Print);
        return o;
    }
    /// Notes how a check went, and when the next one is.
    public void Done(Runner r, DateTime now) {
        var had = new HashSet<string>(Seen);
        foreach (var i in r.Items) if (i.Saved != null || i.File) { string k = Names.NoHash(i.Url).TrimEnd('/'); if (had.Add(k)) Seen.Add(k); }
        foreach (string k in r.Skipped) if (had.Add(k)) Seen.Add(k);   // without the words, so never wanted
        if (Seen.Count > 50000) Seen.RemoveRange(0, Seen.Count - 50000);
        if (r.NewPrint != null) Print = r.NewPrint.ToList();
        if (r.ReachedEnd) CaughtUp = true;
        int n = r.All.Count; Over(r.Trouble && n == 0 ? r.Result : n == 0 ? "Nothing new." : r.Count + " saved.", r.Trouble, now);
    }
    public void Over(string result, bool trouble, DateTime now) {
        Last = now; Result = result; Fails = trouble ? Fails + 1 : 0;
        if (Fails > 0 && Fails <= 3 && Hours > 1) Next = now.AddHours(1); else while (Next <= now) Next = Next.AddHours(Hours);   // a site that was down is tried again soon
    }

    static string T(DateTime d) { return d.ToString("s", CultureInfo.InvariantCulture); }
    static DateTime T(string s) { DateTime d; DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out d); return d; }
    public Dictionary<string, object> Pack() {
        var o = Opt;
        return new Dictionary<string, object> { { "id", Id }, { "url", Url }, { "name", Name }, { "hours", Hours }, { "fails", Fails }, { "result", Result }, { "next", T(Next) }, { "last", T(Last) }, { "caught_up", CaughtUp },
            { "html", o.Html }, { "pdf", o.Pdf }, { "picture", o.Picture }, { "sheet", o.Sheet }, { "way", o.Way.ToString() }, { "pointed", o.Pointed }, { "words", o.Words }, { "max", o.Max }, { "max_items", o.MaxItems }, { "wait", o.WaitSeconds }, { "parent", Portable.Pack(o.Parent) }, { "new_folder", o.NewFolder }, { "folder_name", o.FolderName }, { "page_name", o.PageName },
            { "print", Print }, { "seen", Seen } };
    }
    public static Watch Unpack(Dictionary<string, object> m) {
        Func<string, int> n = k => (int)Json.Num(m, k); object l; Way way; Enum.TryParse(Json.Str(m, "way"), out way);
        var w = new Watch { Id = n("id"), Url = Json.Str(m, "url"), Name = Json.Str(m, "name"), Hours = Math.Max(1, n("hours")), Fails = n("fails"), Result = Json.Str(m, "result"), Next = T(Json.Str(m, "next")), Last = T(Json.Str(m, "last")), CaughtUp = Json.Yes(m, "caught_up"),
            Opt = new Options { Html = Json.Yes(m, "html"), Pdf = Json.Yes(m, "pdf"), Picture = Json.Yes(m, "picture"), Sheet = Json.Yes(m, "sheet"), Way = way, Pointed = Json.Str(m, "pointed"), Words = Json.Str(m, "words"), Max = Math.Max(1, n("max")), MaxItems = Math.Max(1, n("max_items")), WaitSeconds = n("wait"), Parent = Json.Str(m, "parent"), NewFolder = Json.Yes(m, "new_folder"), FolderName = Json.Str(m, "folder_name"), PageName = Json.Str(m, "page_name") } };
        if (m.TryGetValue("seen", out l) && l is List<object>) w.Seen = ((List<object>)l).OfType<string>().ToList();
        if (m.TryGetValue("print", out l) && l is List<object>) w.Print = ((List<object>)l).OfType<double>().Select(d => (int)d).ToList();
        return w;
    }
}

public class Watches {
    readonly string file; readonly List<Watch> all = new List<Watch>();
    public Action Changed = delegate { };
    public Watches(string folder) {
        file = Path.Combine(folder, "watching.txt");
        foreach (string f in new[] { file, file + ".old" }) try {   // the one before, in case the PC went off while writing
            if (!File.Exists(f)) continue;
            foreach (var w in (Json.Read(File.ReadAllText(f, Encoding.UTF8)) as List<object>).OfType<Dictionary<string, object>>()) { var x = Watch.Unpack(w); x.Opt.Parent = Portable.Folder(x.Opt.Parent); all.Add(x); }
            return;
        } catch (Exception) { all.Clear(); }
    }
    void Save() {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file + ".part", Json.Write(all.Select(w => (object)w.Pack()).ToList()), new UTF8Encoding(false));
        if (File.Exists(file)) { File.Delete(file + ".old"); File.Move(file, file + ".old"); }
        File.Move(file + ".part", file);
    }
    public T Read<T>(Func<List<Watch>, T> f) { lock (all) return f(all); }
    public void Edit(Action change) { lock (all) { change(); Save(); } Changed(); }
    public Watch Add(string url, string name, int hours, Options o, DateTime now) {
        var w = new Watch { Url = url, Name = name, Hours = hours, Opt = o.Copy(), Next = now };
        Edit(() => { if (all.Count >= 200) throw new ArgumentException("200 sites are already being checked."); w.Id = all.Select(x => x.Id).DefaultIfEmpty(0).Max() + 1; all.Add(w); });
        return w;
    }
    public bool Remove(int id) { bool was = false; Edit(() => was = all.RemoveAll(w => w.Id == id) > 0); return was; }
    public Watch Find(int id) { lock (all) return all.FirstOrDefault(w => w.Id == id); }
    public List<Watch> Due(DateTime now) { lock (all) return all.Where(w => w.Next <= now).OrderBy(w => w.Next).ToList(); }
    public int Count { get { lock (all) return all.Count; } }
}

/// Asks Windows to start Page Saver once an hour while there are sites to check. It closes again by itself.
public static class Schedule {
    const string Name = "Page Saver";
    public static string Plan(string exe, string user, DateTime from) {
        Func<string, string> x = s => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n<RegistrationInfo><Description>Checks the sites you picked in Page Saver for anything new.</Description></RegistrationInfo>\r\n"
            + "<Triggers><TimeTrigger><Repetition><Interval>PT1H</Interval><StopAtDurationEnd>false</StopAtDurationEnd></Repetition><StartBoundary>" + from.ToString("s", CultureInfo.InvariantCulture) + "</StartBoundary><Enabled>true</Enabled></TimeTrigger></Triggers>\r\n"
            + "<Principals><Principal id=\"Author\"><UserId>" + x(user) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n"
            + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><Hidden>false</Hidden><RunOnlyIfIdle>false</RunOnlyIfIdle><WakeToRun>false</WakeToRun><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>6</Priority></Settings>\r\n"
            + "<Actions Context=\"Author\"><Exec><Command>" + x(exe) + "</Command><Arguments>--due</Arguments></Exec></Actions>\r\n</Task>";
    }
    /// True when Windows took it.
    public static bool Set(bool on, string exe, string folder) {
        try {
            string file = Path.Combine(folder, "schedule.xml");
            if (on) { Directory.CreateDirectory(folder); File.WriteAllText(file, Plan(exe, Environment.UserDomainName + "\\" + Environment.UserName, DateTime.Now.AddMinutes(5)), Encoding.Unicode); }
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), on ? "/create /tn \"" + Name + "\" /xml \"" + file + "\" /f" : "/delete /tn \"" + Name + "\" /f") { UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(i)) return p.WaitForExit(20000) && p.ExitCode == 0;
        } catch (Exception) { return false; }
    }
}
