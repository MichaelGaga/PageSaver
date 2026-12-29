// New versions come from the releases on GitHub. Every push there that raises the version is tested, built and
// released by .github/workflows/release.yml, and Page Saver looks for itself. The same way Next Room does it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

public static class Updates {
    public static readonly string From =
#if TEST
        Environment.GetEnvironmentVariable("PAGESAVER_UPDATES") ??
#endif
        "https://github.com/MichaelGaga/PageSaver/releases";
    public const string Started = "Page Saver started";   // a new version signals this once its window is up
    public class Release { public string Version, Sum; }   // Sum is the SHA-256 of PageSaver.exe

    public static string Mine { get { var v = Assembly.GetExecutingAssembly().GetName().Version; return v.Major + "." + v.Minor; } }
    /// 2.1 becomes 2001, so versions can be compared.
    public static int Number(string v) { var p = v.Split('.'); return int.Parse(p[0]) * 1000 + int.Parse(p[1]); }
    public static Release Read(string json) {
        var m = Json.Map(json); var r = new Release { Version = Json.Str(m, "Version"), Sum = Json.Str(m, "Sum") };
        if (!Regex.IsMatch(r.Version, @"^\d{1,3}\.\d{1,3}\z") || !Regex.IsMatch(r.Sum, @"^[0-9a-f]{64}\z")) throw new FormatException("latest.json isn't right");
        return r;
    }

    static byte[] Get(string url, int most) {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;   // TLS 1.2, which GitHub needs and older .NET doesn't pick by itself
        var q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = q.ReadWriteTimeout = 60000; q.UserAgent = "PageSaver/" + Mine;
        using (var a = q.GetResponse()) using (var s = a.GetResponseStream()) using (var m = new MemoryStream()) {
            var b = new byte[65536]; int n;
            while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > most) throw new IOException("That's too big."); }
            return m.ToArray();
        }
    }
    /// The newest version there is.
    public static Release Newest() { return Read(Encoding.UTF8.GetString(Get(From + "/latest/download/latest.json", 65536))); }
    static string Sum(byte[] b) { using (var h = SHA256.Create()) return string.Concat(h.ComputeHash(b).Select(x => x.ToString("x2"))); }
    /// Downloads it. The file is only there when it's exactly what the release says.
    public static void Fetch(Release r, string to) {
        try { if (Sum(File.ReadAllBytes(to)) == r.Sum) return; } catch (IOException) { }   // it's here from last time
        byte[] b = Get(From + "/download/v" + r.Version + "/PageSaver.exe", 200000000);
        if (Sum(b) != r.Sum) throw new IOException("The download came out wrong.");
        Directory.CreateDirectory(Path.GetDirectoryName(to)); Whole(to, b);
    }
    static void Whole(string to, byte[] b) { using (var f = new FileStream(to, FileMode.Create)) { f.Write(b, 0, b.Length); f.Flush(true); } }

    /// Puts the new version where this one is. Windows lets a program that's running be renamed, just not written to.
    /// Gives the name the old one has now.
    public static string Swap(string file, string me) {
        Whole(me + ".new", File.ReadAllBytes(file));
        string old = me + ".old";
        try {
            for (int i = 2; ; i++) try { File.Delete(old); break; } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException) || i > 20) throw; old = me + ".old" + i; }   // one that an AI app still has running
            File.Move(me, old);
        } catch (Exception) { File.Delete(me + ".new"); throw; }
        try { File.Move(me + ".new", me); } catch (Exception) { File.Move(old, me); throw; }
        return old;
    }
    /// Keeps trying for a while: a virus checker can hold on to a new program for some seconds.
    static T Tried<T>(int seconds, Func<T> what) {
        for (int i = 0; ; i++) try { return what(); } catch (Exception e) { if (i >= seconds * 4 || !(e is IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception)) throw; Thread.Sleep(250); }
    }
    /// Puts the old version back where it was and starts it. When it can't get its place back, it starts from where it is.
    public static void Back(string old, string me, string how) {
        try {
            Tried(20, () => { if (File.Exists(me)) try { File.Delete(me); } catch (Exception) { File.Move(me, me + ".old" + DateTime.Now.Ticks % 100000); } return 0; });   // what can't be deleted can often still be renamed
            Tried(20, () => { File.Move(old, me); return 0; });
        } catch (Exception) { if (!File.Exists(old)) throw; me = old; }
        Tried(20, () => Process.Start(new ProcessStartInfo(me, how) { UseShellExecute = false })).Dispose();
    }
    /// Starts the new version and waits until its window is up. False when it never came.
    public static bool Start(string exe, int seconds, string how) {
        using (var up = new EventWaitHandle(false, EventResetMode.ManualReset, Started)) {
            up.Reset();
            Process begun; try { begun = Tried(5, () => Process.Start(new ProcessStartInfo(exe, "--updated" + how) { UseShellExecute = false })); } catch (Exception) { return false; }   // not a program that this PC can run
            using (var p = begun) {
                for (int i = 0; i < seconds * 4; i++) { if (up.WaitOne(250)) return true; if (p.HasExited) return false; }
                try { p.Kill(); p.WaitForExit(5000); } catch (Exception) { }
                return false;
            }
        }
    }
    public static void Signal() { EventWaitHandle up; try { if (EventWaitHandle.TryOpenExisting(Started, out up)) using (up) up.Set(); } catch (Exception) { } }
    /// Removes what the last update left behind, once it isn't running any more.
    public static void Tidy(string me) {
        for (int i = 0; i < 40; i++) {
            bool left = false;
            foreach (string f in Directory.GetFiles(Path.GetDirectoryName(me), Path.GetFileName(me) + ".*")) if (Regex.IsMatch(f, @"\.(old\d*|new)\z")) try { File.Delete(f); } catch (Exception) { left = true; }
            if (!left) return; Thread.Sleep(500);
        }
    }
}
