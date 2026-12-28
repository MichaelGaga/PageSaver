// One small Microsoft file has to be a real file on disk before a web page can show.
using System;
using System.IO;
using System.Linq;
using Microsoft.Web.WebView2.Core;

static class Parts {
    public static void Unpack() {
        string dir = Path.Combine(Settings.Folder, "Parts"), file = Path.Combine(dir, "WebView2Loader.dll");
        byte[] data;
        using (var s = Ui.Asset("WebView2Loader.dll")) using (var m = new MemoryStream()) { s.CopyTo(m); data = m.ToArray(); }
        try {
            Directory.CreateDirectory(dir);
            if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(data)) File.WriteAllBytes(file, data);
        } catch (IOException) { }   // another copy of the app is using it
        Load(dir);
    }
    static void Load(string dir) { CoreWebView2Environment.SetLoaderDllFolderPath(dir); }
}
