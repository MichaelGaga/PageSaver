// Portable: what Page Saver keeps goes in a folder next to PageSaver.exe instead of your Windows profile, so the whole
// lot can go on a USB stick and be used on any PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

public static class Portable {
    public const string Data = "Page Saver data", Pages = "Saved pages"; const string Mark = "portable.txt", Left = "moved.txt";
    public static string Base;   // the folder PageSaver.exe is in, while it's portable. Otherwise null
    public static bool On { get { return Base != null; } }

    /// Where Page Saver keeps its things: next to the exe when they are there, otherwise in the Windows profile.
    public static string Find(string exe, string profile) {
        string at = Path.GetDirectoryName(exe), near = Path.Combine(at, Data);
        if (!File.Exists(Path.Combine(near, Mark))) return profile;
        Base = at; return near;
    }

    // ------------------------------------------------------------ paths that still work under another drive letter
    /// How a path is written down. What is next to the exe is written from there, as .\Saved pages\...
    public static string Pack(string path) { return Pack(path, Base); }
    static string Pack(string path, string at) {
        if (at == null || path == null) return path;
        string a = at.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        return (path + Path.DirectorySeparatorChar).StartsWith(a, StringComparison.OrdinalIgnoreCase) ? ".\\" + (path.Length < a.Length ? "" : path.Substring(a.Length).Replace(Path.DirectorySeparatorChar, '\\')) : path;
    }
    public static string Real(string path) { return Base != null && path != null && path.StartsWith(".\\") ? Path.Combine(Base, path.Substring(2).Replace('\\', Path.DirectorySeparatorChar)) : path; }
    /// A folder to save in. One that isn't on this PC becomes the folder next to the exe.
    public static string Folder(string path) { path = Real(path); return Base == null || path != "" && (Directory.Exists(path) || Pack(path) != path) ? path : Path.Combine(Base, Pages); }

    // ------------------------------------------------------------ names
    static string Code(string s) { using (var h = SHA256.Create()) return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(s.ToLowerInvariant())).Take(4).Select(b => b.ToString("x2"))); }
    /// A portable Page Saver and the PC's own can be open side by side, so they go by different names.
    public static string Own(string name) { return Base == null ? name : name + " " + Code(Base); }
    /// Windows locks sign-ins to the PC they were made on, so each PC gets its own set.
    public static string Browser(bool on) { return on ? "Browser " + Code(Environment.MachineName + "\\" + Environment.UserName) : "Browser"; }

    // ------------------------------------------------------------ moving in and out
    public static bool CanWrite(string folder) {
        try { string f = Path.Combine(folder, "Page Saver " + Guid.NewGuid().ToString("N") + ".tmp"); File.WriteAllText(f, "x"); File.Delete(f); return true; } catch (Exception) { return false; }
    }
    /// Takes everything along to the folder next to the exe (on), or from there to the Windows profile. All of it or nothing.
    /// False when some of the sign-ins couldn't come.
    public static bool Move(bool on, string from, string to, string at) {
        string part = to + ".part"; bool whole; Clear(part);
        try {
            Directory.CreateDirectory(part);
            Func<string, string> page = p => on ? Pack(p, at) : p, save = p => on && Pack(p, at) == p ? ".\\" + Pages : page(p);
            string file = Path.Combine(from, "settings.txt"); var lines = File.Exists(file) ? File.ReadAllLines(file, Encoding.UTF8).ToList() : new List<string>();
            string folder = lines.Where(l => l.StartsWith("folder=")).Select(l => l.Substring(7)).FirstOrDefault() ?? "";
            lines.RemoveAll(l => l.StartsWith("folder=") || l.StartsWith("scheduled="));
            if (on || folder != "") lines.Add("folder=" + save(Folder(folder)));
            File.WriteAllLines(Path.Combine(part, "settings.txt"), lines.ToArray(), new UTF8Encoding(false));
            var sites = new Watches(from).Read(all => all.Select(w => { var m = w.Pack(); m["parent"] = save(w.Opt.Parent); return (object)m; }).ToList());
            if (sites.Count > 0) File.WriteAllText(Path.Combine(part, "watching.txt"), Json.Write(sites), new UTF8Encoding(false));
            Library.Copy(from, part, page);
            whole = Tree(Path.Combine(from, Browser(!on)), Path.Combine(part, Browser(on)), Stopwatch.StartNew());
            if (on) File.WriteAllText(Path.Combine(part, Mark), "Page Saver keeps its settings, search list, checked sites and sign-ins in this folder.\r\nKeep it next to PageSaver.exe. To go back, untick Portable in Page Saver.\r\n");
            string before = to + " before"; bool was = Directory.Exists(to);
            if (was) { Clear(before); Directory.Move(to, before); }
            try { Directory.Move(part, to); } catch (Exception) { if (was) Directory.Move(before, to); throw; }
            if (was && File.Exists(Path.Combine(before, Left))) try { Clear(before); } catch (Exception) { }
        } catch (Exception) { try { Clear(part); } catch (Exception) { } throw; }
        if (on) Directory.CreateDirectory(Path.Combine(at, Pages)); else File.Move(Path.Combine(from, Mark), Path.Combine(from, Left));
        return whole;
    }
    static void Clear(string folder) { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

    static readonly string[] skip = { "Cache", "Code Cache", "GPUCache", "CacheStorage", "ScriptCache", "ShaderCache", "GrShaderCache", "GraphiteDawnCache", "DawnGraphiteCache", "DawnWebGPUCache", "DawnCache", "Crashpad", "component_crx_cache", "extensions_crx_cache" };   // the browser makes these again
    /// Copies the browser's folder. It lets go of its files a moment after it's closed, so this waits for them.
    static bool Tree(string from, string to, Stopwatch clock) {
        if (!Directory.Exists(from)) return true;
        bool whole = true; Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) {
            string name = Path.GetFileName(f); if (name == "lockfile") continue;
            while (true) try { File.Copy(f, Path.Combine(to, name), true); break; } catch (Exception e) {
                if (!(e is IOException || e is UnauthorizedAccessException) || (e.HResult & 0xFFFF) == 112) throw;   // 112: the disk is full
                if (e is FileNotFoundException) break;
                if (e is PathTooLongException || clock.Elapsed.TotalSeconds > 20) { whole = false; break; }
                Thread.Sleep(250);
            }
        }
        foreach (string d in Directory.GetDirectories(from)) if (!skip.Contains(Path.GetFileName(d))) try { whole &= Tree(d, Path.Combine(to, Path.GetFileName(d)), clock); } catch (PathTooLongException) { whole = false; }
        return whole;
    }
    /// Removes the folder next to the exe once its things are back on the PC. Only Page Saver's own files go.
    public static void Sweep(string at) {
        string d = Path.Combine(at, Data); if (On || !File.Exists(Path.Combine(d, Left)) || File.Exists(Path.Combine(d, Mark))) return;
        for (int i = 0; i < 40; i++) try {
            foreach (string f in Directory.GetFiles(d)) if (new[] { "settings.txt", "watching.txt", "watching.txt.old", "library.txt", "schedule.xml" }.Contains(Path.GetFileName(f))) File.Delete(f);
            foreach (string s in Directory.GetDirectories(d)) { string n = Path.GetFileName(s); if (n == "Parts" || n == "Update" || n.StartsWith("Browser ")) Directory.Delete(s, true); }
            if (Directory.GetDirectories(d).Length == 0 && Directory.GetFiles(d).Length == 1) Directory.Delete(d, true);
            return;
        } catch (IOException) { Thread.Sleep(500); } catch (UnauthorizedAccessException) { Thread.Sleep(500); }
    }
}
