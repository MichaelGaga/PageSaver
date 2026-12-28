// The web page in the window: Microsoft Edge's own engine, which comes with Windows 11.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

public class Browser : Panel, IPage {
    readonly WebView2 view = new WebView2();
    CoreWebView2Environment env;
    ulong current; bool file;
    TaskCompletionSource<bool> done;
    public bool Running;                         // while saving, pop-up messages from sites are answered for you
    public Action Changed = delegate { };        // address, loading or back button changed
    public Action Loaded = delegate { };

    public bool Loading { get; private set; }
    public int Status { get; private set; }
    public string Failure { get; private set; }
    public string Address { get { return view.CoreWebView2 == null ? "" : view.CoreWebView2.Source; } }
    public bool CanBack { get { return view.CoreWebView2 != null && view.CoreWebView2.CanGoBack; } }

    public Browser() { view.DefaultBackgroundColor = Color.White; Controls.Add(view); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (Width > 50 && Height > 50) view.SetBounds(0, 0, Width, Height); }   // keeps its size while the window is minimised

    /// False when this PC has no Edge WebView2.
    public async Task<bool> Begin(string dataFolder) {
        try {
            // keeps pages alive while the window is behind others or minimised
            var o = new CoreWebView2EnvironmentOptions("--disable-features=CalculateNativeWinOcclusion --disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-background-timer-throttling");
            env = await CoreWebView2Environment.CreateAsync(null, dataFolder, o);
            await view.EnsureCoreWebView2Async(env);
        } catch (WebView2RuntimeNotFoundException) { return false; }
        var c = view.CoreWebView2;
        c.Settings.AreDefaultScriptDialogsEnabled = false;
        c.NavigationStarting += (o, e) => { current = e.NavigationId; file = false; Loading = true; Failure = null; Status = 0; Changed(); };
        c.NavigationCompleted += (o, e) => {
            if (e.NavigationId != current) return;
            Loading = false; Status = e.HttpStatusCode;
            if (!e.IsSuccess && Status == 0 && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled) Failure = Words(e.WebErrorStatus);
            if (!e.IsSuccess && file) Failure = Runner.AFile;
            Finish(); Changed(); Loaded();
        };
        c.SourceChanged += delegate { Changed(); if (!Loading) Loaded(); };
        c.HistoryChanged += delegate { Changed(); };
        c.NewWindowRequested += (o, e) => {   // sign-in pop-ups keep their own small window, everything else opens here
            if (e.WindowFeatures.HasSize && !Running) return;
            e.Handled = true;
            if (e.Uri.StartsWith("http", StringComparison.OrdinalIgnoreCase)) c.Navigate(e.Uri);
        };
        c.ScriptDialogOpening += (o, e) => {
            if (Running || e.Kind == CoreWebView2ScriptDialogKind.Beforeunload) { if (e.Kind == CoreWebView2ScriptDialogKind.Alert || e.Kind == CoreWebView2ScriptDialogKind.Beforeunload) e.Accept(); return; }
            var wait = e.GetDeferral(); string text = e.Message; var kind = e.Kind;
            BeginInvoke((Action)delegate {
                using (wait) {
                    var r = MessageBox.Show(FindForm(), text, "Message from the page", kind == CoreWebView2ScriptDialogKind.Confirm ? MessageBoxButtons.OKCancel : MessageBoxButtons.OK);
                    if (r == DialogResult.OK && kind != CoreWebView2ScriptDialogKind.Prompt) e.Accept();
                }
            });
        };
        c.DownloadStarting += (o, e) => {   // an item that is a file is passed over, not downloaded
            if (!Running) return;
            e.Cancel = file = true; if (Failure != null) Failure = Runner.AFile;
        };
        c.ProcessFailed += (o, e) => { Loading = false; Failure = "the page crashed"; Finish(); Changed(); };
        return true;
    }
    static string Words(CoreWebView2WebErrorStatus s) {
        switch (s) {
            case CoreWebView2WebErrorStatus.HostNameNotResolved: return "that address wasn't found, or the internet is off";
            case CoreWebView2WebErrorStatus.Disconnected: return "the internet connection dropped";
            case CoreWebView2WebErrorStatus.Timeout: return "the site took too long to answer";
            case CoreWebView2WebErrorStatus.CannotConnect: case CoreWebView2WebErrorStatus.ServerUnreachable: return "the site can't be reached";
            case CoreWebView2WebErrorStatus.ConnectionAborted: case CoreWebView2WebErrorStatus.ConnectionReset: return "the site cut the connection";
            default: return s.ToString().StartsWith("Certificate") ? "the site's security certificate isn't right" : "the browser said " + s;
        }
    }
    void Finish() { var t = done; done = null; if (t != null) t.TrySetResult(true); }
    static async Task<T> Within<T>(Task<T> job, int seconds, string what) {
        if (await Task.WhenAny(job, Task.Delay(seconds * 1000)) != job) throw new TimeoutException(what + " took too long");
        return await job;
    }

    public async Task Go(string url) {
        Finish();
        var t = done = new TaskCompletionSource<bool>();
        Loading = true; Failure = null; Status = 0;
        try { view.CoreWebView2.Navigate(url); } catch (ArgumentException) { Loading = false; done = null; Failure = "that isn't a web address"; return; }
        if (await Task.WhenAny(t.Task, Task.Delay(60000)) != t.Task) {   // some pages never say they've finished
            done = null; view.CoreWebView2.Stop(); Loading = false;
        }
        if (Failure != null && Running && !file) await Task.Delay(500);   // a file is known to be one only just after
    }
    public void Open(string url) { try { view.CoreWebView2.Navigate(url); } catch (ArgumentException) { } }
    public void Back() { if (CanBack) view.CoreWebView2.GoBack(); }
    public void FocusPage() { view.Focus(); }
    public void Again() { view.CoreWebView2.Reload(); }

    public Task<string> Js(string code) { return Within(view.CoreWebView2.ExecuteScriptAsync(code), 30, "The page"); }
    Task<string> Tool(string method, string args, int seconds) { return Within(view.CoreWebView2.CallDevToolsProtocolMethodAsync(method, args), seconds, "Saving"); }
    public async Task<string> Snapshot() {
        string r = await Tool("Page.captureSnapshot", "{\"format\":\"mhtml\"}", 90);
        return await Task.Run(() => Json.Str(Json.Map(r), "data"));
    }
    public async Task Pdf(string file) {
        var s = env.CreatePrintSettings();
        s.ShouldPrintBackgrounds = true; s.ShouldPrintHeaderAndFooter = false;
        s.PageWidth = 8.27; s.PageHeight = 11.69;   // A4
        s.MarginTop = s.MarginBottom = s.MarginLeft = s.MarginRight = 0.4;
        if (!await Within(view.CoreWebView2.PrintToPdfAsync(file, s), 120, "The PDF")) throw new IOException("the PDF couldn't be written");
    }
    public async Task<List<byte[]>> Pictures(int width, int height) {
        const int tall = 8000;   // very tall pages come out as several pictures
        var all = new List<byte[]>();
        for (int y = 0; y < Math.Max(1, height) && all.Count < 40; y += tall) {
            string r = await Tool("Page.captureScreenshot", "{\"format\":\"png\",\"captureBeyondViewport\":true,\"clip\":{\"x\":0,\"y\":" + y + ",\"width\":" + Math.Max(1, width) + ",\"height\":" + Math.Min(tall, Math.Max(1, height - y)) + ",\"scale\":1}}", 60);
            all.Add(await Task.Run(() => Convert.FromBase64String(Json.Str(Json.Map(r), "data"))));
        }
        return all;
    }
    /// Takes the page in strips and cuts the small pictures out, so any kind of picture works.
    public async Task<List<byte[]>> Thumbs(List<int[]> boxes) {
        const int tall = 3000;
        var all = boxes.Select(b => (byte[])null).ToList();
        var real = boxes.Where(b => b != null && b[2] > 0 && b[3] > 0).ToList(); if (real.Count == 0) return all;
        int width = Math.Min(6000, real.Max(b => b[0] + b[2])), end = Math.Min(400000, real.Max(b => b[1] + b[3]));
        for (int y = Math.Max(0, real.Min(b => b[1])); y < end; y += tall) {
            var here = Enumerable.Range(0, boxes.Count).Where(i => boxes[i] != null && boxes[i][2] > 0 && boxes[i][3] > 0 && boxes[i][1] >= y && boxes[i][1] < y + tall).ToList();
            if (here.Count == 0) continue;
            int high = Math.Min(tall * 2, here.Max(i => boxes[i][1] + boxes[i][3]) - y), top = y;
            string r = await Tool("Page.captureScreenshot", "{\"format\":\"jpeg\",\"quality\":85,\"captureBeyondViewport\":true,\"clip\":{\"x\":0,\"y\":" + top + ",\"width\":" + width + ",\"height\":" + high + ",\"scale\":1}}", 60);
            await Task.Run(() => {
                using (var m = new MemoryStream(Convert.FromBase64String(Json.Str(Json.Map(r), "data")))) using (var strip = new Bitmap(m)) {
                    double k = strip.Width / (double)width;   // screens set to 125% or 150% give more dots
                    foreach (int i in here) all[i] = Cut(strip, boxes[i], top, k);
                }
            });
        }
        return all;
    }
    static byte[] Cut(Bitmap strip, int[] b, int top, double k) {
        var from = Rectangle.Intersect(new Rectangle((int)(b[0] * k), (int)((b[1] - top) * k), (int)(b[2] * k), (int)(b[3] * k)), new Rectangle(0, 0, strip.Width, strip.Height));
        if (from.Width < 4 || from.Height < 4) return null;
        double fit = Math.Min(1, Math.Min(288.0 / from.Width, 222.0 / from.Height));
        using (var small = new Bitmap(Math.Max(1, (int)(from.Width * fit)), Math.Max(1, (int)(from.Height * fit)), PixelFormat.Format24bppRgb)) using (var o = new MemoryStream()) {
            using (var g = Graphics.FromImage(small)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(strip, new Rectangle(0, 0, small.Width, small.Height), from, GraphicsUnit.Pixel); }
            small.Save(o, ImageFormat.Jpeg); return o.ToArray();
        }
    }
}
