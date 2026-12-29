// The window.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("Page Saver")]
[assembly: AssemblyProduct("Page Saver")]
[assembly: AssemblyDescription("Page Saver")]
[assembly: AssemblyCompany("Mike's Modding Workshop")]
[assembly: AssemblyCopyright("Mike's Modding Workshop")]
[assembly: AssemblyVersion("2.5.0.0")]
[assembly: AssemblyFileVersion("2.5.0.0")]

public class PageSaver : Form {
    readonly Browser web = new Browser();
    readonly string lib;
    readonly Panel tabs, setup, run, link, queue, news, search;
    readonly TextBox address, template, from, to, step, max, maxItems, wait, folderName, pageName, many, query;
    readonly Words blank, found, folder, note, big, small, sample, linkState, linkNote, queueNote, newsNote, searchNote;
    readonly Sign foundSign; readonly Panel foot; readonly Panel[] sides; readonly Words[] limits; readonly List<Spot> spots = new List<Spot>();
    readonly RadioButton auto, point, numbers, one; readonly RadioButton[] often;
    readonly Tick html, pdf, picture, allow, eachNew, items, sheet;
    readonly FlatBtn open, back, again, help, act, change, start, pause, stop, carry, openPages, openSheet, openFolder, fresh, connect, update, queueStart, watchAdd, watchNow, watchStop, hitOpen, hitShow;
    readonly FlatBtn[] tab; readonly CardList queueList, watchList, hits;
    readonly PageList list;
    readonly Guide guide, whatsNew;
    readonly Dictionary<string, string> settings = Settings.Load();
    Runner runner;
    readonly Jobs jobs = new Jobs();
    readonly Actions actions;
    readonly Watches watches = new Watches(Settings.Folder);
    readonly Library library = new Library(Settings.Folder);
    readonly Timer clock = new Timer { Interval = 30000 }, typing = new Timer { Interval = 300 };
    Server server;
    Job job;
    DonePopup popup;
    readonly bool quiet, first; bool due;   // due: Windows started it to check sites, so it stays out of the way and closes by itself
    string pointed = "", parent; volatile bool newFolder = true;
    bool busy, picking, ready, closing;
    Tick toTray, portable; NotifyIcon icon; bool away, leaving; Rectangle home; FormWindowState shape; DateTime rested = DateTime.UtcNow;   // away: closed to the tray, still running. rested: when it last had something to do
    int look; bool wanted;   // wanted: the button beside what was found is showing

    static T Put<T>(Control p, string text, double x, double y, double w, double h) where T : Control, new() {
        T c = new T();
        c.Text = text; c.SetBounds(Ui.S(x), Ui.S(y), Ui.S(w), Ui.S(h));
        p.Controls.Add(c);
        return c;
    }
    /// A control's place as it was drawn, from the top of the window.
    class Spot { public Control What; public double X, Y, W, H; }
    T At<T>(Control p, string text, double x, double y, double w, double h) where T : Control, new() { var c = Put<T>(p, text, x, 0, w, h); spots.Add(new Spot { What = c, X = x, Y = y, W = w, H = h }); return c; }
    void Line(Panel p, double y) { var l = At<Panel>(p, "", 0, y, Side, 1); l.BackColor = Ui.Ink; }
    Words Step(Panel p, string n, double y) { var w = At<Words>(p, n, 20, y, 24, 24); w.BackColor = Ui.Ink; w.ForeColor = Ui.White; w.Centered = true; w.Font = Ui.Body(13, true); return w; }
    Words Head(Panel p, string text, double y) { return Head(At<Words>(p, text, 54, y, 346, 24)); }
    static Words Head(Words w) { w.Font = Ui.Body(16, true); return w; }
    static Words Little(Words w) { w.Font = Ui.Body(13); return w; }
    static Words Bold(Words w) { w.Font = Ui.Body(15, true); return w; }
    TextBox Small(Control p, string name, double x, double y, double w, double h = 36) { var f = At<Field>(p, "", x, y, w, h); f.Tight = w < 100; f.Box.AccessibleName = name; return f.Box; }

    // Empty space that may shrink when the window is lower than it was drawn: from, to, and what has to stay.
    static readonly double[] soft = { 62, 74, 6, 112, 124, 6, 125, 139, 7, 163, 175, 6, 197, 211, 5, 228, 237, 4, 259, 273, 7, 274, 288, 7, 312, 324, 6, 461, 475, 7, 528, 543, 8, 544, 558, 7, 582, 594, 6, 632, 644, 5, 666, 678, 5, 734, 742, 3, 828, 842, 8, 880, 894, 8 };
    const double Around = 7;   // what the four ways to the next page can give up together
    /// Puts everything on the right in its place. Everything stays in sight, however low the window is.
    void Arrange() {
        if (sides == null || WindowState == FormWindowState.Minimized) return;
        double spare = Around; for (int i = 0; i < soft.Length; i += 3) spare += soft[i + 1] - soft[i] - soft[i + 2];
        double k = Math.Max(0, Math.Min(1, (Ui.S(High) - ClientSize.Height) / (Ui.S(1000) / 1000.0) / spare));
        Func<double, double> map = y => { double less = y >= 461 ? Around : 0; for (int i = 0; i < soft.Length; i += 3) if (y >= soft[i + 1]) less += soft[i + 1] - soft[i] - soft[i + 2]; return y - less * k; };
        // the line under the way that's picked, and what goes with it
        double[] full = auto.Checked ? new[] { 0, 51, 83, 115, 22.0 } : point.Checked ? new[] { 0, 32, 83, 115, 54.0 } : numbers.Checked ? new[] { 0, 26, 52, 115, 79.0 } : new[] { 0, 32, 64, 96, 118.0 };
        double[] tight = auto.Checked ? new[] { 0, 49, 79, 108, 22.0 } : point.Checked ? new[] { 0, 30, 79, 108, 52.0 } : numbers.Checked ? new[] { 0, 24, 48, 109, 73.0 } : new[] { 0, 30, 60, 90, 112.0 };
        double top = map(324); Func<int, double> way = i => top + full[i] + (tight[i] - full[i]) * k;
        Func<Control, double, double> own = (c, y) => c == auto ? way(0) : c == point ? way(1) : c == numbers ? way(2) : c == one ? way(3) : c == found ? way(4) : c == foundSign ? way(4) + 2 : c == act ? way(point.Checked ? 1 : 0) + 3 : c == template.Parent ? way(4) : map(y);
        int left = ClientSize.Width - Ui.S(Side), down = Ui.S(map(125)), low = ClientSize.Height - Ui.S(38 + 14 - 6 * k), end = low - Ui.S(14 - 6 * k);
        SuspendLayout();
        tabs.SetBounds(left, Ui.S(62), Ui.S(Side), down - Ui.S(62)); foot.SetBounds(left, low, Ui.S(Side), Ui.S(38));
        foreach (var p in sides) p.SetBounds(left, down, Ui.S(Side), end - down);
        bool signed = foundSign.Text != "";
        foreach (var s in spots) {
            double x = s.X, w = s.W; int n = Array.IndexOf(limits, s.What as Words);
            if (s.What == found) { x = signed ? 70 : 52; w = (wanted ? 310 : 400) - x; }
            if (numbers.Checked) { if (n == 0 || s.What == wait.Parent) w = 68; if (n == 2 || s.What == maxItems.Parent) { x = 332; w = n == 2 ? 82 : 68; } if (n > 2) { x = 98 + (n - 3) * 78; w = 68; } }
            int y = Ui.S(own(s.What, s.Y)) - (s.What.Parent == tabs ? Ui.S(62) : down);
            s.What.SetBounds(Ui.S(x), y, Ui.S(w), s.H == 1 ? Math.Max(1, Ui.S(1)) : Ui.S(s.H));
        }
        ResumeLayout();
    }

    const int Side = 420, Wide = 1356, High = 894;   // the panel on the right, and the window it was drawn for

    protected override bool ShowWithoutActivation { get { return quiet || due || away; } }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; if (away) p.ExStyle |= 0x80; return p; } }   // not on the taskbar   // opened by an AI, so it doesn't take the keyboard

    public PageSaver(bool quiet, bool due, bool first, bool away) {
        this.away = away;
        this.quiet = quiet; this.due = due; this.first = first; if (due) WindowState = FormWindowState.Minimized;
        using (var s = new StreamReader(Ui.Asset("page.js"), Encoding.UTF8)) lib = s.ReadToEnd();
        Text = "Page Saver"; BackColor = Ui.Accent; ForeColor = Ui.Ink; Font = Ui.Body(15);
        AutoScaleMode = AutoScaleMode.None; StartPosition = away ? FormStartPosition.Manual : FormStartPosition.CenterScreen; if (away) Location = Far; DoubleBuffered = true;
        using (var s = Ui.Asset("icon.ico")) Icon = new Icon(s);
        ClientSize = new Size(Ui.S(Wide), Ui.S(High));
        AnchorStyles T = AnchorStyles.Top, B = AnchorStyles.Bottom, L = AnchorStyles.Left, R = AnchorStyles.Right;

        // ------------------------------------------------ top strip
        const int Strip = 62, Page = Wide - Side - 14;
        var band = Put<Band>(this, "", 0, 0, Wide, Strip); band.Anchor = T | L | R;
        back = Dark(Put<FlatBtn>(band, "Back", 246, 12, 66, 38)); again = Dark(Put<FlatBtn>(band, "Reload", 322, 12, 78, 38));
        var af = Put<Field>(band, "", 410, 12, Wide - Side - 410 - 82, 38); af.Anchor = T | L | R; address = af.Box; address.AccessibleName = "Web address";
        open = Dark(Put<FlatBtn>(band, "Open", Wide - Side - 72, 12, 72, 38)); open.Filled = true; open.Anchor = T | R;
        connect = Dark(Put<FlatBtn>(band, "API and AI", 0, 12, 100, 38)); help = Dark(Put<FlatBtn>(band, "Guide", 0, 12, 72, 38)); update = Dark(Put<FlatBtn>(band, "Version " + Updates.Mine, 0, 12, 103, 38));
        Action ends = () => {   // the last three keep to the right, and the version button grows when it has more to say
            int gap = Ui.S(10), w = Math.Max(Ui.S(103), TextRenderer.MeasureText(update.Text, update.Font, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(16)), x = band.Width - Ui.S(20) - w;
            update.SetBounds(x, update.Top, w, update.Height); help.Left = x -= gap + help.Width; connect.Left = x - gap - connect.Width;
        };
        update.TextChanged += delegate { ends(); }; band.Resize += delegate { ends(); }; ends();

        // ------------------------------------------------ the page
        web.SetBounds(Ui.S(14), Ui.S(Strip + 14), Ui.S(Page), Ui.S(High - Strip - 28)); web.Anchor = T | B | L | R;
        Controls.Add(web);
        blank = Put<Words>(this, "Type a web address at the top and press Open.", 14, Strip + 14, Page, High - Strip - 28);
        blank.Anchor = T | B | L | R; blank.BackColor = Ui.White; blank.ForeColor = Ui.Grey; blank.Centered = true; blank.Font = Ui.Body(18); blank.BringToFront();

        // ------------------------------------------------ the tabs
        tabs = Put<Panel>(this, "", Wide - Side, Strip, Side, 63); tabs.Anchor = T | R;
        tab = new[] { At<FlatBtn>(tabs, "Save", 20, 74, 82, 38), At<FlatBtn>(tabs, "Queue", 108, 74, 83, 38), At<FlatBtn>(tabs, "What's new", 197, 74, 115, 38), At<FlatBtn>(tabs, "Search", 318, 74, 82, 38) };
        for (int i = 0; i < tab.Length; i++) { int k = i; tab[i].Font = Ui.Body(14, true); tab[i].Click += delegate { Go(k); }; }
        Line(tabs, 124);
        const int Down = 125, Tall = 703;   // Tall: the room between the tabs and the bottom row
        Func<Panel> side = () => { var p = Put<Panel>(this, "", Wide - Side, Down, Side, Tall); p.Visible = false; return p; };

        // ------------------------------------------------ setting up
        setup = side(); setup.Visible = true;
        var one0 = Step(setup, "1", 139); Head(setup, "Save each page as", 139);
        html = At<Tick>(setup, "HTML", 20, 175, 116, 22); pdf = At<Tick>(setup, "PDF", 150, 175, 116, 22); picture = At<Tick>(setup, "Picture", 280, 175, 120, 22);
        Little(At<Words>(setup, "Also collect", 20, 211, 380, 17));
        items = At<Tick>(setup, "Every item's page", 20, 237, 210, 22); sheet = At<Tick>(setup, "Excel list", 246, 237, 154, 22);
        Line(setup, 273);

        var two = Step(setup, "2", 288); Head(setup, "Getting to the next page", 288);
        auto = At<Choice>(setup, "Find it for me", 20, 324, 290, 22);
        point = At<Choice>(setup, "I'll point at the button", 20, 375, 290, 22);
        numbers = At<Choice>(setup, "Page numbers in the address", 20, 407, 380, 22);
        one = At<Choice>(setup, "Just save this page", 20, 439, 380, 22);
        foundSign = At<Sign>(setup, "", 52, 348, 14, 14); found = Little(At<Words>(setup, "", 52, 346, 348, 17));
        act = At<FlatBtn>(setup, "Show me", 318, 328, 82, 34); act.Font = Ui.Body(14, true);
        template = Small(setup, "Address with {page} where the number goes", 20, 403, 380, 32);
        limits = new[] { "Wait (sec)", "Stop after pages", "Stop after items", "From", "To", "Count by" }.Select((t, i) => Little(At<Words>(setup, t, 20 + i % 3 * 130, 475, 120, 17))).ToArray();
        wait = Small(setup, "Seconds to wait between pages", 20, 492, 120); max = Small(setup, "Most pages to save", 150, 492, 120); maxItems = Small(setup, "Most items to save", 280, 492, 120);
        from = Small(setup, "From page", 98, 492, 68); to = Small(setup, "To page", 176, 492, 68); step = Small(setup, "Count by", 254, 492, 68);
        Line(setup, 543);

        var four = Step(setup, "3", 558); Head(setup, "Save into", 558);
        folder = At<Words>(setup, "", 20, 594, 288, 36); folder.Boxed = true; folder.BackColor = Ui.White; folder.Font = Ui.Body(16); folder.PathText = true;
        change = At<FlatBtn>(setup, "Change", 318, 594, 82, 38); change.Font = Ui.Body(14, true);
        eachNew = At<Tick>(setup, "New folder each time", 20, 644, 380, 22);
        var five = Bold(At<Words>(setup, "Folder name", 20, 678, 184, 20)); Bold(At<Words>(setup, "Page name", 216, 678, 184, 20));
        folderName = Small(setup, "Folder name", 20, 698, 184); pageName = Small(setup, "Page name", 216, 698, 184);
        sample = Little(At<Words>(setup, "", 20, 742, 380, 35)); sample.Wrap = true;
        note = Little(At<Words>(setup, "", 20, 742, 380, 35)); note.Wrap = true; note.Visible = false; note.BringToFront();
        note.TextChanged += delegate { note.Visible = note.Text != ""; };   // it takes the place of the line under the names
        start = At<FlatBtn>(setup, "Start saving", 20, 778, 380, 50); start.Filled = true; start.Font = Ui.Body(18, true);

        // ------------------------------------------------ under every tab
        foot = Put<Panel>(this, "", Wide - Side, 842, Side, 38);
        toTray = Put<Tick>(foot, "Close to tray", 20, 8, 126, 22); toTray.Checked = Setting("tray", "1") == "1";
        toTray.CheckedChanged += delegate { settings["tray"] = toTray.Checked ? "1" : "0"; Settings.Save(settings); };
        portable = Put<Tick>(foot, "Portable", 153, 8, 120, 22); portable.Checked = Portable.On;
        portable.CheckedChanged += delegate { if (portable.Checked != Portable.On) MoveHouse(portable.Checked); };
        var quit = Put<FlatBtn>(foot, "Quit", 339, 0, 61, 38); quit.Font = Ui.Body(14, true); quit.Click += delegate { Quit(); };

        // ------------------------------------------------ saving, and what was saved
        run = side();
        big = Put<Words>(run, "", 20, 12, 380, 36); big.Font = Ui.Body(24, true);
        small = Put<Words>(run, "", 20, 52, 380, 84); small.Wrap = true;
        list = Put<PageList>(run, "", 20, 144, 380, Tall - 144 - 114); list.Anchor = T | B | L | R;
        pause = Put<FlatBtn>(run, "Pause", 20, Tall - 100, 185, 44); stop = Put<FlatBtn>(run, "Stop", 215, Tall - 100, 185, 44); stop.Filled = true;
        carry = Put<FlatBtn>(run, "Carry on", 20, Tall - 46, 380, 44);
        openPages = Put<FlatBtn>(run, "Open the first page", 20, Tall - 100, 240, 44); openPages.Filled = true;
        openSheet = Put<FlatBtn>(run, "Excel list", 150, Tall - 100, 120, 44);
        openFolder = Put<FlatBtn>(run, "Folder", 270, Tall - 100, 130, 44);
        fresh = Put<FlatBtn>(run, "Save something else", 20, Tall - 46, 240, 44);
        foreach (Control c in new Control[] { pause, stop, carry, openPages, openSheet, openFolder, fresh }) { c.Anchor = B | L; c.Visible = false; }

        // ------------------------------------------------ many sites
        queue = side();
        Head(Put<Words>(queue, "Web addresses, one on each line", 20, 14, 380, 24));
        var paper = Put<Paper>(queue, "", 20, 46, 380, 190); many = paper.Box; many.AccessibleName = "Web addresses, one on each line";
        var q2 = Little(Put<Words>(queue, "Each one is saved with what's ticked under Save, and gets its own folder.", 20, 244, 380, 36)); q2.Wrap = true;
        queueStart = Put<FlatBtn>(queue, "Save them all", 20, 288, 380, 50); queueStart.Filled = true; queueStart.Font = Ui.Body(18, true);
        queueNote = Little(Put<Words>(queue, "", 20, 346, 380, 36)); queueNote.Wrap = true;
        queueList = Put<CardList>(queue, "", 20, 390, 380, Tall - 390); queueList.Lines = 2; queueList.Anchor = T | B | L | R; queueList.AccessibleName = "Sites in the queue";

        // ------------------------------------------------ sites that are checked by themselves
        news = side();
        Head(Put<Words>(news, "Check a site again by itself", 20, 14, 380, 24));
        var n2 = Little(Put<Words>(news, "The first time it saves everything, then only new items. " + (Portable.On ? "It checks while Page Saver is open or by the clock." : "It checks even when Page Saver is closed."), 20, 42, 380, 36)); n2.Wrap = true;
        often = new RadioButton[] { Put<Choice>(news, "Every hour", 20, 90, 180, 22), Put<Choice>(news, "Every 6 hours", 215, 90, 185, 22), Put<Choice>(news, "Every day", 20, 122, 180, 22), Put<Choice>(news, "Every week", 215, 122, 185, 22) };
        often[0].Tag = 1; often[1].Tag = 6; often[2].Tag = 24; often[3].Tag = 168; often[2].Checked = true;
        watchAdd = Put<FlatBtn>(news, "Check the page that's open", 20, 160, 380, 50); watchAdd.Filled = true; watchAdd.Font = Ui.Body(18, true);
        newsNote = Little(Put<Words>(news, "", 20, 218, 380, 36)); newsNote.Wrap = true;
        watchList = Put<CardList>(news, "", 20, 262, 380, Tall - 262 - 54); watchList.Lines = 2; watchList.Anchor = T | B | L | R; watchList.AccessibleName = "Sites that are checked";
        watchNow = Put<FlatBtn>(news, "Check now", 20, Tall - 44, 185, 44); watchStop = Put<FlatBtn>(news, "Stop checking", 215, Tall - 44, 185, 44); watchNow.Anchor = watchStop.Anchor = B | L;

        // ------------------------------------------------ searching what was saved
        search = side();
        Head(Put<Words>(search, "Search every page you've saved", 20, 14, 380, 24));
        var qf = Put<Field>(search, "", 20, 46, 380, 38); query = qf.Box; query.AccessibleName = "Words to look for";
        searchNote = Little(Put<Words>(search, "", 20, 92, 380, 54)); searchNote.Wrap = true;
        hitOpen = Put<FlatBtn>(search, "Open the page", 20, 154, 380, 50); hitOpen.Filled = true; hitOpen.Font = Ui.Body(18, true); hitShow = Put<FlatBtn>(search, "Show it in its folder", 20, 214, 380, 44);
        hits = Put<CardList>(this, "", 14, Strip + 14, Page, High - Strip - 28); hits.Lines = 2; hits.Anchor = T | B | L | R; hits.Visible = false; hits.AccessibleName = "Pages that were found";

        // ------------------------------------------------ other programs and AIs
        link = side();
        Head(Put<Words>(link, "API and AI", 20, 14, 380, 24));
        var lt = Little(Put<Words>(link, "Other programs and AIs on this PC can tell Page Saver what to save.", 20, 42, 380, 36)); lt.Wrap = true;
        allow = Put<Tick>(link, "Let them use it", 20, 90, 380, 22);
        linkState = Little(Put<Words>(link, "", 20, 118, 380, 36)); linkState.Wrap = true;
        Put<Panel>(link, "", 0, 164, Side, 1).BackColor = Ui.Ink;
        Bold(Put<Words>(link, "For an AI", 20, 180, 380, 20));
        var forCode = Put<FlatBtn>(link, "Copy for Claude Code", 20, 206, 380, 38); var forDesk = Put<FlatBtn>(link, "Copy for Claude Desktop", 20, 254, 380, 38);
        Bold(Put<Words>(link, "For your own programs", 20, 308, 380, 20));
        var forApi = Put<FlatBtn>(link, "Copy an API example", 20, 334, 380, 38);
        var forKey = Put<FlatBtn>(link, "Copy the key", 20, 382, 185, 38); var newKey = Put<FlatBtn>(link, "Make a new key", 215, 382, 185, 38);
        linkNote = Little(Put<Words>(link, "", 20, 430, 380, 72)); linkNote.Wrap = true;
        var linkDone = Put<FlatBtn>(link, "Back to saving", 20, 510, 380, 50); linkDone.Filled = true; linkDone.Font = Ui.Body(18, true);

        sides = new[] { setup, run, queue, news, search, link };
        MinimumSize = SizeFromClientSize(new Size(Ui.S(Ui.LeastWide), Ui.S(Ui.LeastHigh)));

        // ------------------------------------------------ what was used last time
        html.Checked = Setting("html", "1") == "1"; pdf.Checked = Setting("pdf", "1") == "1"; picture.Checked = Setting("picture", "0") == "1";
        items.Checked = Setting("items", "0") == "1"; sheet.Checked = Setting("sheet", "0") == "1"; maxItems.Text = Setting("maxitems", "500");
        max.Text = Setting("max", "50"); wait.Text = Setting("wait", "2"); from.Text = "1"; to.Text = "10"; step.Text = "1";
        parent = Portable.Folder(Setting("folder", Portable.On ? "" : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Page Saver")));
        eachNew.Checked = newFolder = Setting("newfolder", "1") == "1";
        if (newFolder) parent = Names.Beside(parent, "");
        folderName.Enabled = newFolder; folder.Text = parent; address.Text = Setting("address", "");
        if (Setting("key", "") == "") settings["key"] = Server.NewKey();
        allow.Checked = Setting("api", "1") == "1";
        actions = new Actions(jobs, () => parent, () => newFolder, watches, library, f => (string)Invoke((Func<string>)delegate { parent = f; Placed(); settings["folder"] = Portable.Pack(parent); Settings.Save(settings); return parent; }));
        jobs.Arrived = () => { try { BeginInvoke((Action)NextJob); } catch (InvalidOperationException) { } };
        jobs.StopRunning = j => { try { BeginInvoke((Action)delegate { if (busy && job == j) runner.AskStop(); else Sites(); }); } catch (InvalidOperationException) { } };
        jobs.PauseRunning = (j, on) => { try { BeginInvoke((Action)delegate { if (busy && lastJob == j && job == j && runner.Paused != on) Pause(on); }); } catch (InvalidOperationException) { } };
        auto.Checked = true;

        EventHandler way = (o, e) => { if (((RadioButton)o).Checked) WayChanged(); };
        foreach (var r in new[] { auto, point, numbers, one }) r.CheckedChanged += way;
        back.Click += delegate { web.Back(); };
        again.Click += delegate { web.Again(); };
        open.Click += delegate { OpenPage(); };
        address.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; OpenPage(); } };
        address.Enter += delegate { BeginInvoke((Action)address.SelectAll); };
        act.Click += delegate { if (point.Checked) PointAt(); else ShowFound(); };
        change.Click += delegate { ChooseFolder(); };
        start.Click += delegate { StartRun(false); };
        carry.Click += delegate { if (busy) runner.CarryOn(); else StartRun(true); };
        pause.Click += delegate { Pause(!runner.Paused); };
        items.CheckedChanged += delegate { WayChanged(); };
        stop.Click += delegate { if (job != null && job.Group > 0) jobs.Hold(job.Group, true); stop.Enabled = pause.Enabled = false; Tell("Stopping", "Finishing the page it's on.", Ui.Ink); runner.AskStop(); };
        openPages.Click += delegate { OpenSaved(runner.All[0]); };
        openSheet.Click += delegate { Launch(runner.SheetFile); };
        openFolder.Click += delegate { Launch(runner.Folder); };
        fresh.Click += delegate { after = false; Go(0); Look(); };
        eachNew.CheckedChanged += delegate { newFolder = eachNew.Checked; folderName.Enabled = newFolder; Placed(); Sample(); };
        folderName.TextChanged += delegate { Sample(); }; pageName.TextChanged += delegate { Sample(); };
        connect.Click += delegate { linkNote.Text = ""; Go(link.Visible ? 0 : 4); };
        linkDone.Click += delegate { Go(0); };
        queueStart.Click += delegate { StartQueue(); };
        queueList.Chosen = i => { var j = Queued()[i]; if (j.Folder != "") Launch(j.Folder); else if (j.Over) { address.Text = j.Url; if (!busy) { after = false; Go(0); OpenPage(); } } };
        watchAdd.Click += delegate { AddWatch(); };
        watchNow.Click += delegate { var w = Watched(); if (w != null) { jobs.Add(w.Url, null, 0, w); Sites(); } };
        watchStop.Click += delegate { var w = Watched(); if (w != null && MessageBox.Show(this, "Stop checking " + w.Name + "?\n\nWhat it saved stays.", "Page Saver", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) watches.Remove(w.Id); };
        watchList.Chosen = i => { var w = watches.Read(all => i < all.Count ? all[i] : null); if (w != null && !busy) { address.Text = w.Url; after = false; Go(0); OpenPage(); } };
        watchList.Picked = () => { watchNow.Enabled = watchStop.Enabled = watchList.At >= 0; };
        watches.Changed = () => { try { BeginInvoke((Action)delegate { Sites(); Plan(); }); } catch (InvalidOperationException) { } };
        query.TextChanged += delegate { typing.Stop(); typing.Start(); };
        query.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; typing.Stop(); Find(); } else if (e.KeyCode == Keys.Down && hits.Rows.Count > 0) { e.SuppressKeyPress = true; hits.Focus(); hits.Rows[0].Selected = true; } };
        typing.Tick += delegate { typing.Stop(); Find(); };
        hits.Chosen = i => { if (i < finds.Count) Launch(finds[i].File); };
        hits.Picked = () => { hitOpen.Enabled = hitShow.Enabled = hits.At >= 0; };
        hitOpen.Click += delegate { if (hits.At >= 0) Launch(finds[hits.At].File); };
        hitShow.Click += delegate { if (hits.At >= 0) try { Process.Start("explorer.exe", "/select,\"" + finds[hits.At].File + "\""); } catch (Exception) { } };
        clock.Tick += delegate { CheckDue(); Freshen(); };
        update.Click += delegate { if (newer != null) { if (busy) { pressed = true; update.Text = "After this save"; } else PutIn(); } else LookForUpdate(true); };
        allow.CheckedChanged += delegate { settings["api"] = allow.Checked ? "1" : "0"; Settings.Save(settings); Serve(); };
        forCode.Click += delegate { Give("claude mcp add --transport http --scope user page-saver " + Here + "/mcp --header \"Authorization: Bearer " + settings["key"] + "\"", "Copied. Paste it into a terminal and press Enter. Page Saver has to be open when Claude Code uses it."); };
        forDesk.Click += delegate { Give("{\r\n  \"mcpServers\": {\r\n    \"page-saver\": { \"command\": " + Json.Quote(Settings.Exe) + ", \"args\": [\"--mcp\"] }\r\n  }\r\n}", "Copied. In Claude Desktop open Settings, Developer, Edit Config, paste it in that file, save, and restart Claude Desktop. It opens Page Saver by itself."); };
        forApi.Click += delegate { Give("Invoke-RestMethod " + Here + "/save -Method Post -ContentType 'application/json' -Headers @{ Authorization = 'Bearer " + settings["key"] + "' } -Body '{\"url\":\"https://example.com/list\",\"max_pages\":5,\"folder_name\":\"My set\",\"page_name\":\"page #\",\"wait\":60}'", "Copied, for PowerShell. Any language works: send JSON to " + Here + "/save. Opening " + Here + "/ with the key lists every call."); };
        forKey.Click += delegate { Give(settings["key"], "Copied. Anyone with this key on this PC can use Page Saver, so keep it to yourself."); };
        newKey.Click += delegate { settings["key"] = Server.NewKey(); Settings.Save(settings); linkNote.Text = "Done. The old key stopped working, so copy the set-up again where you used it."; };
        list.Chosen = OpenSaved;

        web.Changed = delegate {
            if (!address.Focused || busy) address.Text = web.Address == "about:blank" ? address.Text : web.Address;
            back.Enabled = !busy && web.CanBack; again.Enabled = !busy && shown;
            again.Text = web.Loading ? "Loading" : "Reload";
        };
        web.Loaded = delegate { if (!busy) { picking = false; Look(); } };

        guide = new Guide(this, new[] {
            new Guide.Step { Target = af, Last = open, Title = "Open a page", Text = "Type or paste a web address. If the site needs you signed in, sign in on the page here first." },
            new Guide.Step { Target = one0, Last = picture, Title = "Pick what to save", Text = "HTML is the page as one file that opens offline. PDF is for printing or sending. Picture is one long screenshot." },
            new Guide.Step { Target = items, Last = sheet, Title = "Get what's on the list too", Text = "Every item's page opens each thing on the list and saves it too. Excel list puts names, links, prices and pictures in one file." },
            new Guide.Step { Target = two, Last = maxItems.Parent, Title = "How it gets to the next page", Text = "It looks for a Next button, page numbers or Load more by itself. If it picks the wrong one, point at the right one." },
            new Guide.Step { Target = four, Last = eachNew, Title = "Where it goes", Text = "Pick the folder here. Untick New folder each time and the pages go straight into it." },
            new Guide.Step { Target = five, Last = pageName, Title = "Name them", Text = "The page number goes up by itself. Put # where you want it, or ### for 001. A # in the folder name gives every page its own folder." },
            new Guide.Step { Target = start, Before = () => Go(0), Title = "Start saving", Text = "It saves the page you're on, then every page after it, until the last one or your limit." },
            new Guide.Step { Target = tab[1], Title = "Many sites at once", Text = "Paste as many addresses as you like, and it works through them all.", Before = () => Go(1) },
            new Guide.Step { Target = tab[2], Title = "Only what's new", Text = "Open a page and add it here. Page Saver checks it by itself and saves only the new items.", Before = () => Go(2) },
            new Guide.Step { Target = tab[3], Title = "Search your saves", Text = "Type a word to find it in any page you've saved.", Before = () => Go(3) },
        }, delegate { Go(0); settings["guide"] = settings["guide2"] = "seen"; Settings.Save(settings); address.Focus(); });
        whatsNew = new Guide(this, new[] {
            new Guide.Step { Target = items, Last = sheet, Title = "New: items and Excel", Text = "Every item's page opens each thing on the list and saves it too. Excel list puts names, links, prices and pictures in one file.", Before = () => Go(0) },
            new Guide.Step { Target = tab[1], Title = "New: Queue", Text = "Paste as many addresses as you like, and it works through them all.", Before = () => Go(1) },
            new Guide.Step { Target = tab[2], Title = "New: What's new", Text = "Open a page and add it here. Page Saver checks it by itself and saves only the new items.", Before = () => Go(2) },
            new Guide.Step { Target = tab[3], Title = "New: Search", Text = "Type a word to find it in any page you've saved.", Before = () => Go(3) },
        }, delegate { settings["guide2"] = "seen"; Settings.Save(settings); Go(0); address.Focus(); });
        help.Click += delegate { if (!busy) { after = false; Go(0); guide.Start(); } };
        HandleCreated += delegate { Ui.DarkTitleBar(this); }; Resize += delegate { Arrange(); };
        FormClosed += delegate { if (newer != null && !putting) try { Updates.Swap(UpdateFile, Settings.Exe); } catch (Exception) { } };   // the next start is the new version
        SizeChanged += delegate { if (due && WindowState != FormWindowState.Minimized && IsHandleCreated && Visible) { due = false; if (icon != null) icon.Visible = true; } };   // you opened it, so it stays
        Shown += delegate { Begin(); };
        if (first) {
            var menu = new ContextMenuStrip(); var show = menu.Items.Add("Open Page Saver", null, delegate { ShowUp(); }); show.Font = new Font(show.Font, FontStyle.Bold);
            menu.Items.Add(new ToolStripSeparator()); menu.Items.Add("Quit", null, delegate { Quit(); });
            icon = new NotifyIcon { Icon = new Icon(Icon, SystemInformation.SmallIconSize), Text = "Page Saver", ContextMenuStrip = menu, Visible = !due };
            icon.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) ShowUp(); };
            Disposed += delegate { icon.Visible = false; icon.Dispose(); };
            Program.Called = quitting => { try { BeginInvoke((Action)delegate { if (closing || putting) return; if (quitting && !busy) { leaving = true; Close(); } else ShowUp(); }); } catch (InvalidOperationException) { } };
        }
        FormClosing += (o, e) => {
            if (!due && !putting) Remember();
            if (e.CloseReason == CloseReason.UserClosing && icon != null && toTray.Checked && !due && !putting && !closing && !leaving) { e.Cancel = true; HideAway(); return; }
            if (!busy || closing) return;
            if (putting) { e.Cancel = true; return; }
            if (e.CloseReason == CloseReason.WindowsShutDown) return;
            e.Cancel = true; leaving = false;
            if (MessageBox.Show(this, "It's still saving pages. Stop and close?\n\nThe pages saved so far are kept.", "Page Saver", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) { closing = true; runner.AskStop(); }
        };
        WayChanged(); Sample(); Go(0); Sites(); hits.Picked();
    }
    // ------------------------------------------------------------ closed to the tray
    static readonly Point Far = new Point(-32000, -32000);   // hidden windows stop drawing web pages, so it goes off the screen instead
    void HideAway() {
        if (away) return;
        shape = WindowState == FormWindowState.Minimized ? FormWindowState.Normal : WindowState; home = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        away = true; Ui.Aside(this, true, () => { WindowState = FormWindowState.Normal; Location = Far; });
        if (Setting("told", "") != "") return;
        settings["told"] = "1"; Settings.Save(settings);
        PopUp("Still running", "Page Saver is by the clock. Click it to open it again, or right-click it to quit.", false, null, null, null);
    }
    void ShowUp() {
        if (away) {
            if (home.IsEmpty) { var a = Screen.PrimaryScreen.WorkingArea; home = new Rectangle(a.X + Math.Max(0, (a.Width - Width) / 2), a.Y + Math.Max(0, (a.Height - Height) / 2), Width, Height); }
            else if (!Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(home))) home.Location = Screen.PrimaryScreen.WorkingArea.Location;   // that screen is gone
            away = false; Ui.Aside(this, false, () => { Bounds = home; WindowState = shape; });
        } else if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Ui.SetForegroundWindow(Handle); Activate();
    }
    void Quit() { leaving = true; Close(); }
    /// While it's in the tray with nothing to do, a new version goes in by itself.
    void Freshen() { if (away && newer != null && !busy && !putting && !closing && popup == null && (DateTime.UtcNow - rested).TotalMinutes >= Quiet && jobs.Read(all => all.All(j => j.Over))) PutIn(); }
#if TEST
    const double Quiet = 0.1;
#else
    const double Quiet = 10;   // programs may still be reading what was saved
#endif

    static FlatBtn Dark(FlatBtn b) { b.Line = Ui.White; b.Back = Ui.Dark; b.Font = Ui.Body(14, true); return b; }
    protected override void OnLoad(EventArgs e) {
        base.OnLoad(e);
        var area = Screen.FromControl(this).WorkingArea;   // small laptop screens
        if (Height > area.Height || Width > area.Width) {
            MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
            if (away) Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            else Bounds = new Rectangle(Math.Max(area.X, Left), area.Y, Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        }
    }

    // ------------------------------------------------------------ small helpers
    string Setting(string k, string other) { string v; return settings.TryGetValue(k, out v) && v != "" ? v : other; }
    void Remember() {
        settings["html"] = html.Checked ? "1" : "0"; settings["pdf"] = pdf.Checked ? "1" : "0"; settings["picture"] = picture.Checked ? "1" : "0";
        settings["items"] = items.Checked ? "1" : "0"; settings["sheet"] = sheet.Checked ? "1" : "0"; settings["maxitems"] = maxItems.Text;
        settings["max"] = max.Text; settings["wait"] = wait.Text; settings["folder"] = Portable.Pack(parent); settings["newfolder"] = newFolder ? "1" : "0"; settings["address"] = shown && web.Address.StartsWith("http") ? Names.NoHash(web.Address) : address.Text;
        Settings.Save(settings);
    }
    bool after; int at;   // after: the last save is still showing under Save
    /// Shows a tab: 0 Save, 1 Queue, 2 What's new, 3 Search, 4 API and AI.
    void Go(int to) {
        at = to; var p = new[] { busy || after ? run : setup, queue, news, search, link }[to];
        p.Visible = true; foreach (var x in new[] { setup, run, queue, news, search, link }) if (x != p) x.Visible = false;
        for (int i = 0; i < tab.Length; i++) { tab[i].Filled = i == to; tab[i].Invalidate(); }
        hits.Visible = to == 3; if (to == 3) { hits.BringToFront(); query.Focus(); if (!scanned) TakeIn(); Find(); }
        if (to == 1 && !busy) many.Focus();
        if (to == 1 || to == 2) Sites();
    }
    void OpenSaved(Saved p) { OpenSaved(runner, p); }
    void OpenSaved(Runner r, Saved p) { string f = Actions.Best(p); if (f != null) Launch(r.In(f)); else if (r.SheetFile != null) Launch(r.SheetFile); }
    /// Shows what the files will be called, as you type.
    void Sample() {
        string f = newFolder ? folderName.Text.Trim() : "", p = pageName.Text.Trim();
        if (f == "" && p == "") { sample.Text = "The page number goes where you put #."; return; }
        Func<int, string> name = n => (f.Contains("#") ? Names.Safe(Names.Counted(f, n, false), 100) + "\\" : "") + (p == "" ? n.ToString("000") + " - site's title" : Names.Safe(Names.Counted(p, n, true), 100));
        sample.Text = (f == "" || f.Contains("#") ? "" : Names.Safe(f, 100) + "\\") + name(1) + ", then " + name(2);
    }

    // ------------------------------------------------------------ other programs and AIs
    string Here { get { return "http://127.0.0.1:" + Setting("port", Server.Usual.ToString()); } }
    void Give(string text, string say) {
        try { Clipboard.SetText(text); linkNote.Text = say; linkNote.ForeColor = Ui.Good; } catch (Exception) { linkNote.Text = "Windows didn't let me copy. Try again."; linkNote.ForeColor = Ui.Bad; }
    }
    void Serve() {
        if (server != null) { server.Stop(); server = null; }
        if (!allow.Checked) { linkState.Text = "Off. Nothing can reach it."; linkState.ForeColor = Ui.Ink; return; }
        int port; if (!int.TryParse(Setting("port", ""), out port)) port = Server.Usual;
        Server s;
        for (int i = 0; ; i++) try { s = new Server(actions, port + i, () => settings["key"]); s.Start(); if (i > 0) settings["port"] = (port + i).ToString(); break; } catch (System.Net.Sockets.SocketException) { if (!Portable.On || i > 8) { s = null; break; } }   // this PC's own Page Saver may be open too
        if (s != null) { server = s; linkState.Text = "On. Only programs on this PC that have your key can use it."; linkState.ForeColor = Ui.Good; }
        else { linkState.Text = "Not on. Another Page Saver, or another program, is using its place."; linkState.ForeColor = Ui.Bad; }
    }
    void Pause(bool on) {
        if (on && job != null && job.StopAsked) return;   // told to stop in the meantime
        runner.Paused = on; pause.Text = on ? "Go on" : "Pause"; if (on) Tell("Paused", "Press Go on when you're ready.", Ui.Ink);
        var j = job; if (j != null) { jobs.Set(j, () => { if (j.State == "saving" || j.State == "paused") { j.State = on ? "paused" : "saving"; j.Message = on ? "Paused." : "Carrying on."; } }); Sites(); }
    }
    async void NextJob() {
        if (busy || closing || putting || !ready && !broken) return;
        var j = jobs.Take();
        if (j == null) { Finished(); if (pressed) PutIn(); return; }
        if (broken) { jobs.Set(j, () => { j.State = "problem"; j.Message = "Page Saver can't show web pages on this PC. Open it to see why."; }); if (!due) jobs.Arrived(); else Close(); return; }
        busy = web.Running = true; job = j; look++; if (picking) StopPicking();   // a site's own messages are answered from the first page on
        if (j.Watch != null || j.Opt.Look) {
            if (kept == null) kept = new Kept { Runner = runner, After = after, Address = shown ? web.Address : null };   // your own page comes back afterwards
            if (j.Watch != null) jobs.Set(j, () => j.Opt = j.Watch.Now());
        }
        Sites();
        string why = null; bool more = j.More && j.Runner != null; var r0 = j.Runner; j.More = false;
        if (more) { if (lastRunner != r0 || web.Address != r0.At) r0.Leave(); runner = r0; ShowPage(); list.Set(r0.All); }
        try { if (more ? !r0.Going : j.Opt.Way != Way.Numbers && j.Opt.Chosen == null) { ShowPage(); await web.Go(j.Url); why = web.Failure; } } catch (Exception e) { why = e.Message; }
        busy = web.Running = false;
        if (closing) { Close(); return; }
        if (why != null) {
            jobs.Set(j, () => { j.State = "problem"; j.Message = "The page wouldn't open: " + why; }); job = null;
            if (j.Watch != null) watches.Edit(() => j.Watch.Over("The page wouldn't open: " + why, true, DateTime.UtcNow)); Ended(j, null);
            jobs.Arrived(); return;
        }
        Launch(more ? null : j.Opt, more);
    }
    class Kept { public Runner Runner; public bool After; public string Address; }
    Kept kept; readonly List<KeyValuePair<Job, Runner>> gone = new List<KeyValuePair<Job, Runner>>();   // sites that are over, for one pop-up at the end
    void Ended(Job j, Runner r) { if (j.Group > 0 || j.Watch != null) gone.Add(new KeyValuePair<Job, Runner>(j, r)); Sites(); }
    /// Nothing is waiting any more.
    void Finished() {
        if (kept != null) {
            var k = kept; kept = null; runner = k.Runner; after = k.After && runner != null;
            if (runner != null) { list.Set(runner.All); Tell(runner.Count + " saved", runner.Result, runner.Trouble ? Ui.Bad : Ui.Good); }
            if (k.Address != null && k.Address.StartsWith("http")) web.Open(k.Address);
            Buttons(); if (at == 0) Go(0);
        }
        if (gone.Count > 0) {
            var many = gone.Where(g => g.Key.Group > 0).ToList(); var checks = gone.Where(g => g.Key.Watch != null).ToList(); gone.Clear();
            if (many.Count > 0) {
                int sites = many.Count(g => g.Value != null && g.Value.All.Count > 0), bad = many.Count(g => g.Value == null || g.Value.Trouble);
                int pages = many.Sum(g => g.Value == null ? 0 : g.Value.Pages.Count), things = many.Sum(g => g.Value == null ? 0 : g.Value.ItemPages.Count);
                queueNote.Text = sites + " of " + many.Count + " sites saved, " + pages + " pages" + (things > 0 ? " and " + things + " items" : "") + "." + (bad > 0 ? " " + bad + (bad == 1 ? " needs a look." : " need a look.") : ""); queueNote.ForeColor = bad > 0 ? Ui.Bad : Ui.Good;
                PopUp(sites + (sites == 1 ? " site saved" : " sites saved"), queueNote.Text, bad > 0, "See the list", () => { ShowUp(); Go(1); }, () => Launch(parent));
            } else {
                var fresh = checks.Where(g => g.Value != null && g.Value.All.Count > 0).ToList(); var stuck = checks.Where(g => g.Key.Watch.Fails == 4).ToList();   // it has tried a few times by now
                if (fresh.Count > 0) {
                    int n = fresh.Sum(g => g.Value.All.Count); var r = fresh[0].Value;
                    PopUp(n + (n == 1 ? " new save" : " new saves"), string.Join(", ", fresh.Select(g => g.Value.All.Count + " from " + g.Key.Watch.Name)) + ".", false, "Open the first one", () => OpenSaved(r, r.All[0]), () => Launch(fresh.Count == 1 ? r.Folder : parent));
                } else if (stuck.Count > 0) PopUp("Couldn't check a site", stuck[0].Key.Watch.Name + ": " + stuck[0].Key.Watch.Result, true, null, null, null);
            }
        }
        Sites();
        if (due && popup == null) Close();
    }

    void Launch(string path) {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception e) { MessageBox.Show(this, "Windows couldn't open it: " + e.Message, "Page Saver", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    void Warn(string text) { note.ForeColor = Ui.Bad; note.Text = text; }
    void Tell(string head, string more, Color c) { big.Text = head; big.ForeColor = c; small.Text = more; }
    static bool Number(TextBox t, int low, int high, out int n) { return int.TryParse(t.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= low && n <= high; }

    async void Begin() {
        Ui.Hint(address, "Type or paste a web address"); Ui.Hint(template, "https://site.com/list?page={page}"); Ui.Hint(folderName, "Site's name"); Ui.Hint(pageName, "Site's name");
        if (!due && !away) { if (Setting("guide", "") != "seen") guide.Start(); else if (Setting("guide2", "") != "seen") whatsNew.Start(); else address.Focus(); }
        try {
            Serve(); Settings.Save(settings);
            ready = await web.Begin(Path.Combine(Settings.Folder, Portable.Browser(Portable.On)));
            if (!ready && !due && MessageBox.Show(this, "This PC is missing Microsoft Edge WebView2, the part that shows web pages. It's free from Microsoft.\n\nOpen the download page now?", "Page Saver", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                Launch("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
        } catch (Exception e) { if (!due) MessageBox.Show(this, "The web page part didn't start: " + e.Message, "Page Saver", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        if (ready && !busy && opening) OpenPage();
        broken = !ready; Updates.Signal();
        if (due) LookForUpdate(false); else KeepUp();
        if (first && ready) { Plan(); clock.Start(); CheckDue(); }
        NextJob();
        if (!due) { await Task.Delay(4000); if (!closing && !IsDisposed) TakeIn(); }
    }

    // ------------------------------------------------------------ updates
    Updates.Release newer; bool pressed, putting, looking;   // newer: a version that is downloaded and ready to go in
    static string UpdateFile { get { return Path.Combine(Settings.Folder, "Update", "PageSaver.exe"); } }
    /// Says what an update brought, then looks for the next one now and then.
    async void KeepUp() {
        string was = Setting("version", ""); settings["version"] = Updates.Mine; Settings.Save(settings);
        var t1 = Task.Run(() => { Updates.Tidy(Settings.Exe); Portable.Sweep(Path.GetDirectoryName(Settings.Exe)); });
        if (was != "" && was != Updates.Mine && Setting("badupdate", "") == "") { string notes; using (var s = new StreamReader(Ui.Asset("release-notes.md"), Encoding.UTF8)) notes = (s.ReadLine() ?? "").TrimStart('-', ' '); PopUp("Updated to " + Updates.Mine, notes, false, null, null, null); }
        if (Program.WentBack) PopUp("Still on " + Updates.Mine, "The new version didn't start on this PC, so the old one is back.", true, null, null, null);
        if (Program.Moved != null) PopUp(Portable.On ? "Portable now" : "Back on this PC", Program.Moved, false, null, null, null);
        await Task.Delay(20000);
        while (!closing && !IsDisposed) { LookForUpdate(false); await Task.Delay(3600000); }
    }
    async void LookForUpdate(bool asked) {
        if (looking || newer != null) return; looking = true;
        if (asked) update.Text = "Looking…";
        string say = "Version " + Updates.Mine, then = say;
        try {
            var r = await Task.Run(() => Updates.Newest());
            if (Updates.Number(r.Version) <= Updates.Number(Updates.Mine)) say = "Up to date";
            else if (asked || Setting("badupdate", "") != r.Version) {
                if (asked) update.Text = "Getting " + r.Version;
                await Task.Run(() => Updates.Fetch(r, UpdateFile)); newer = r; say = "Update to " + r.Version;
            }
        } catch (Exception) { say = "Can't reach it"; }   // no internet, usually
        looking = false; if (IsDisposed) return;
        if (newer != null) { update.Filled = true; update.Text = say; update.Invalidate(); return; }
        if (!asked) return;
        update.Text = say; await Task.Delay(4000); if (!IsDisposed && newer == null && !looking) update.Text = then;
    }
    /// Puts the new version in and starts it. When it doesn't start, the old one comes back.
    async void PutIn() {
        putting = true; pressed = false; Remember(); string me = Settings.Exe, old, v = newer.Version;
        try { old = Updates.Swap(UpdateFile, me); }
        catch (Exception e) { putting = false; MessageBox.Show(this, "The update couldn't be put in: " + e.Message, "Page Saver", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        busy = true; clock.Stop(); if (popup != null) popup.Close();
        if (server != null) { server.Stop(); server = null; }
        if (icon != null) icon.Visible = false;
        Hide(); web.Dispose(); Program.LetGo();   // the new one needs the web page part, the API's place and the name
        if (!await Task.Run(() => Updates.Start(me, 45, away ? " --tray" : ""))) {
            try { settings["badupdate"] = v; Settings.Save(settings); } catch (Exception) { }
            string how = "--wentback" + (away ? " --tray" : ""); await Task.Run(() => { try { Updates.Back(old, me, how); } catch (Exception) { } });
        }
        busy = false; closing = true; Close(); Application.Exit();
    }

    // ------------------------------------------------------------ portable
    /// Takes everything along to the folder next to the exe, or back to this PC, and opens again from there.
    async void MoveHouse(bool on) {
        string me = Settings.Exe, at = Path.GetDirectoryName(me), to = on ? Path.Combine(at, Portable.Data) : Settings.Profile, no = null; System.Threading.Mutex other;
        if (busy || putting || jobs.Read(all => all.Any(j => !j.Over))) no = "It's saving something now. Do this when it's done.";
        else if (on && (at + "\\").StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) no = "Page Saver is running from a zip or a temporary folder. Put PageSaver.exe in a folder of its own first, then tick Portable there.";
        else if (on && !Portable.CanWrite(at)) no = "Page Saver isn't allowed to save in the folder it's in:\n" + at + "\n\nPut PageSaver.exe in another folder or on a USB stick, then tick Portable there.";
        else if (!on && System.Threading.Mutex.TryOpenExisting(Program.Alone, out other)) { other.Dispose(); no = "This PC's own Page Saver is open too. Quit that one first."; }
        if (no != null) MessageBox.Show(this, no, "Page Saver", MessageBoxButtons.OK, MessageBoxIcon.Information);
        else if (MessageBox.Show(this, on
            ? "Keep everything next to Page Saver?\n\nYour settings, search list, checked sites and sign-ins are copied to a folder next to it, in\n" + at + "\nand new pages are saved there too. Take all of it with you and it works on any PC.\n\nOn another PC you sign in to your sites once more. Sites are only checked while Page Saver is open or by the clock. Press Quit before you pull out a USB stick."
            : "Go back to keeping everything on this PC?\n\nYour settings, search list, checked sites and sign-ins move to your Windows profile here. The pages you saved stay where they are." + (File.Exists(Path.Combine(to, "settings.txt")) ? "\n\nThey take the place of the ones this PC has now." : ""), "Page Saver", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) no = "";
        if (no != null) { portable.Checked = Portable.On; return; }
        putting = busy = true; clock.Stop(); if (popup != null) popup.Close(); Remember();
        if (server != null) { server.Stop(); server = null; }
        foreach (Control c in Controls) if (c != blank) c.Enabled = false;
        blank.Text = on ? "Copying everything next to Page Saver…" : "Moving everything to this PC…"; blank.Visible = true; blank.BringToFront(); web.Dispose();
        bool done = true, whole = true;
        try {
            if (Setting("scheduled", "") != "") { await Task.Run(() => Schedule.Set(false, me, Settings.Folder)); settings["scheduled"] = ""; Settings.Save(settings); }
            whole = await Task.Run(() => Portable.Move(on, Settings.Folder, to, at));
        } catch (Exception e) { done = false; MessageBox.Show(this, "That didn't work, so everything is still where it was: " + e.Message, "Page Saver", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        if (icon != null) icon.Visible = false;
        Hide(); Program.LetGo();
        if (!await Task.Run(() => Updates.Start(me, 120, done ? " --moved" + (whole ? "" : " --signin") : ""))) try { Process.Start(new ProcessStartInfo(me) { UseShellExecute = false }).Dispose(); } catch (Exception) { }
        busy = false; closing = true; Close(); Application.Exit();
    }

    // ------------------------------------------------------------ sites that are checked by themselves
    /// Starts the checks whose time has come, unless you are busy in the window.
    void CheckDue() {
        if (!first || closing || putting) return;
        var now = DateTime.UtcNow; var list = watches.Due(now); if (list.Count == 0) return;
        if (!due && ActiveForm != null && Idle() < 120) return;
        foreach (var w in list) jobs.Add(w.Url, null, 0, w);
        Sites();
    }
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);
    static double Idle() { var i = new LastInput { Size = 8 }; try { return GetLastInputInfo(ref i) ? (uint)(Environment.TickCount - (int)i.Time) / 1000.0 : 0; } catch (Exception) { return 0; } }
    /// Keeps Windows' own schedule in step with the list.
    async void Plan() {
        if (!first) return;
        bool on = watches.Count > 0 && !Portable.On; string want = on ? Settings.Exe : ""; if (Setting("scheduled", "") == want) return;
        bool ok = await Task.Run(() => Schedule.Set(on, Settings.Exe, Settings.Folder));
        settings["scheduled"] = ok ? want : ""; Settings.Save(settings);
        if (on && !ok) { newsNote.Text = "Windows didn't take the schedule, so sites are checked only while Page Saver is open."; newsNote.ForeColor = Ui.Bad; }
    }
    Watch Watched() { int i = watchList.At; return watches.Read(all => i >= 0 && i < all.Count ? all[i] : null); }
    async void AddWatch() {
        if (busy) { Say(newsNote, "It's saving something now. Add this when it's done.", true); return; }
        if (!shown || !web.Address.StartsWith("http")) { Say(newsNote, "Open the page with the list on it first.", true); return; }
        if (popup != null) popup.Close();
        string url = web.Address, name = "";
        if (watches.Read(all => all.Any(w => Names.NoHash(w.Url) == Names.NoHash(url)))) { Say(newsNote, "That page is already on the list.", true); return; }
        var o = Read(true); if (o == null) { Say(newsNote, note.Text, true); return; }
        if (!o.Html && !o.Pdf && !o.Picture) { Say(newsNote, "Tick HTML, PDF or Picture under Save first.", true); return; }
        try { var i = await Runner.Ask(web, lib, "info()") as Dictionary<string, object>; if (i != null) name = Json.Str(i, "title"); } catch (Exception) { }
        string site = Names.Host(url); name = name == "" ? site : name.IndexOf(site, StringComparison.OrdinalIgnoreCase) >= 0 ? name : site + ": " + name;
        Remember(); int hours = (int)often.First(x => x.Checked).Tag;
        try { var w = watches.Add(url, name, hours, o, DateTime.UtcNow); jobs.Add(url, null, 0, w); } catch (ArgumentException e) { Say(newsNote, e.Message, true); return; }
        Say(newsNote, "Added. It's saving everything now, and after that only what's new, " + (hours == 1 ? "every hour." : hours == 6 ? "every 6 hours." : hours == 24 ? "every day." : "every week."), false);
    }
    static void Say(Words w, string text, bool bad) { w.Text = text; w.ForeColor = bad ? Ui.Bad : Ui.Good; }
    static string When(DateTime utc) {
        var t = utc.ToLocalTime(); var day = t.Date == DateTime.Today ? "today" : t.Date == DateTime.Today.AddDays(1) ? "tomorrow" : t.Date == DateTime.Today.AddDays(-1) ? "yesterday" : t.ToString("d MMMM", CultureInfo.InvariantCulture);
        return day + " at " + t.ToString("t");
    }

    // ------------------------------------------------------------ many sites
    int group;
    List<Job> Queued() { return jobs.Read(all => all.Where(j => j.Group > 0 && j.Group == group).ToList()); }
    /// Refreshes the queue and the list of checked sites.
    void Sites() {
        if (IsDisposed) return;
        queueList.Set(Queued().Select(j => new[] { Short(j.Url), j.State == "waiting" ? "Waiting" : j.State == "saving" ? "Saving. " + Done(j) : j.State == "needs_person" ? "Needs you" : Done(j) + " " + j.Message, j.State == "problem" || j.State == "needs_person" ? "bad" : "" }).ToList(), true);
        var on = jobs.Read(all => all.Where(j => j.Watch != null && !j.Over).ToDictionary(j => j.Watch.Id, j => j.State));
        watchList.Set(watches.Read(all => all.Select(w => { string st; on.TryGetValue(w.Id, out st);
            return new[] { w.Name, (st == "waiting" ? "Waiting to check. " : st != null ? "Checking now. " : (w.Last == default(DateTime) ? "" : w.Result + " Checked " + When(w.Last) + ". ") + "Next " + When(w.Next) + ".") + " " + char.ToUpper(w.Every[0]) + w.Every.Substring(1) + ".", st == null && w.Fails > 0 ? "bad" : "" }; }).ToList()), true);
    }
    static string Done(Job j) { int p = j.Pages.Count, i = j.ItemPages.Count; return p + i == 0 ? "" : p + (p == 1 ? " page" : " pages") + (i > 0 ? ", " + i + (i == 1 ? " item" : " items") : "") + "."; }
    static string Short(string url) { return System.Text.RegularExpressions.Regex.Replace(url, "^https?://(www\\.)?", "").TrimEnd('/'); }
    void StartQueue() {
        if (popup != null) popup.Close();
        var good = new List<string>(); var bad = new List<string>();
        foreach (string w in many.Text.Split(new[] { '\r', '\n', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries)) {
            string u = Names.Address(w.Trim(',', ';', '"', '<', '>')); if (u.StartsWith("http")) { if (!good.Contains(u)) good.Add(u); } else bad.Add(w);
        }
        if (good.Count == 0) { Say(queueNote, bad.Count > 0 ? "Those aren't web addresses." : "Paste some web addresses first.", true); many.Focus(); return; }
        var o = Read(true); if (o == null) { Say(queueNote, note.Text, true); return; }
        o.PersonMinutes = good.Count > 1 ? 10 : 0;   // a check nobody does doesn't hold up the rest
        Remember(); if (Queued().All(j => j.Over)) group++;
        try { foreach (string u in good) jobs.Add(u, o.Copy(), group); } catch (ArgumentException e) { Say(queueNote, e.Message, true); return; }
        many.Text = string.Join("\r\n", bad); Say(queueNote, bad.Count == 0 ? "" : bad.Count + (bad.Count == 1 ? " line isn't a web address, so it's" : " lines aren't web addresses, so they're") + " still in the box.", true);
        Sites();
    }

    // ------------------------------------------------------------ searching what was saved
    List<Library.Entry> finds = new List<Library.Entry>(); int asked; bool scanned; string scannedAt = "";
    async void Find() {
        int mine = ++asked, total = 0; string q = query.Text.Trim();
        if (q == "") { finds.Clear(); hits.Set(new List<string[]>(), false); int n = 0; try { n = await Task.Run(() => library.Count); } catch (Exception) { } if (mine == asked) Say(searchNote, n == 0 ? "Pages you save can be found here." : n.ToString("N0") + (n == 1 ? " page" : " pages") + " to look through. Type a word, or \"words in quotes\" to keep them together.", false); searchNote.ForeColor = Ui.Ink; return; }
        List<Library.Entry> got; try { got = await Task.Run(() => library.Search(q, 300, out total)); } catch (Exception e) { if (mine == asked) Say(searchNote, "The search didn't work: " + e.Message, true); return; }
        if (mine != asked || IsDisposed) return;
        finds = got; hits.Set(got.Select(e => new[] { e.Title, e.When.ToString("d MMMM yyyy", CultureInfo.InvariantCulture) + ", " + Names.Host(e.Url) + ". " + e.Snippet }).ToList(), false);
        Say(searchNote, total == 0 ? "No saved page has " + (q.Contains(" ") ? "all those words." : "that word.") : total.ToString("N0") + (total == 1 ? " page has it." : " pages have it.") + (total > got.Count ? " The first " + got.Count + " are shown." : "") + " Double-click one to open it.", total == 0);
        if (hits.Rows.Count > 0) { hits.Rows[0].Selected = true; hits.Picked(); }
    }
    /// Adds pages from before there was a search, and forgets deleted ones.
    async void TakeIn() {
        if (scannedAt == parent) return; scanned = true; string place = scannedAt = parent;
        try { int n = await Task.Run(() => { library.Clean(); return Directory.Exists(place) ? library.Scan(place, () => closing) : 0; }); if (n > 0 && at == 3 && !IsDisposed) Find(); } catch (Exception) { }
    }
    void Keep(Runner r, Saved p) {
        string f = Actions.Best(p); if (f == null) return; string full = r.In(f);
        Task.Run(() => { try { library.Add(full, p.Title, p.Url, DateTime.Now, p.Text); p.Text = ""; } catch (Exception) { } });   // the search is the only thing that misses it
    }
    bool opening, shown, broken;
    void ShowPage() { shown = true; blank.Visible = false; }
    void OpenPage() {
        if (busy) return;
        string u = Names.Address(address.Text);
        if (u == "") { address.Focus(); blank.ForeColor = Ui.Bad; blank.Text = "That isn't a web address. Try something like example.com"; if (shown) Warn("That isn't a web address."); return; }
        if (!ready) { opening = true; blank.Text = "Starting up…"; return; }
        address.Text = u; note.Text = ""; pointed = "";
        template.Modified = from.Modified = to.Modified = step.Modified = false;
        ShowPage(); web.FocusPage();
        web.Open(u);
    }
    void ChooseFolder() {
        try { string p = PickFolder.Show(Handle, Directory.Exists(parent) ? parent : Path.GetDirectoryName(parent)); if (p != null) parent = p; }
        catch (Exception) {   // fall back to the plain folder tree
            using (var d = new FolderBrowserDialog { Description = "Where to save", SelectedPath = parent }) if (d.ShowDialog(this) == DialogResult.OK) parent = d.SelectedPath;
        }
        Placed();
    }
    /// With a new folder for each save, one never goes inside another. Without, the pages go exactly where you say.
    void Placed() {
        string place = newFolder ? Names.Beside(parent, folderName.Text) : parent;
        note.ForeColor = Ui.Ink; note.Text = place == parent ? "" : "That folder is an earlier save, so new ones go beside it.";
        parent = place; folder.Text = parent; if (ready) TakeIn();
    }

    // ------------------------------------------------------------ finding the way on, before you start
    void Found(string text, string sign, Color c) { found.Text = text; found.ForeColor = c; foundSign.Text = sign; foundSign.ForeColor = c; foundSign.Visible = sign != "" && !numbers.Checked; Arrange(); }
    void WayChanged() {
        bool n = numbers.Checked; found.Visible = !n; template.Parent.Visible = from.Parent.Visible = to.Parent.Visible = step.Parent.Visible = n; max.Parent.Visible = !n;
        for (int i = 1; i < limits.Length; i++) if (i != 2) limits[i].Visible = i > 2 == n;
        limits[2].Text = n ? "Most items" : "Stop after items";
        max.Enabled = !numbers.Checked && !one.Checked; wait.Enabled = !one.Checked || items.Checked; maxItems.Enabled = items.Checked;
        act.Text = point.Checked ? "Point" : "Show me";
        act.Visible = wanted = point.Checked;
        note.Text = "";
        if (picking) StopPicking();
        foundSign.Visible = !n && foundSign.Text != ""; Arrange(); Look();
    }
    /// Says what it would do with the page that's open.
    async void Look() {
        int mine = ++look;
        if (one.Checked) { act.Visible = wanted = false; Found("Only the page you see is saved.", "", Ui.Ink); return; }
        if (!shown) { act.Visible = wanted = false; Found(point.Checked ? "Open a page first, then press Point." : "Open a page and I'll look.", "", Ui.Ink); return; }
        if (point.Checked) {
            act.Visible = wanted = true;
            if (pointed == "") { Found("Press Point, then click the button.", "", Ui.Ink); return; }
        } else act.Visible = wanted = false;
        if (auto.Checked) Found("Looking for the next page…", "", Ui.Ink);
        try {
            for (int i = 0; i < 4; i++) {   // some pages fill in late
                await Task.Delay(i == 0 ? 500 : 1500);
                if (mine != look || busy || picking) return;
                if (numbers.Checked) {
                    var a = await Runner.Ask(web, lib, "addressPattern()") as Dictionary<string, object>;
                    if (mine != look || busy) return;
                    if (a == null) continue;
                    if (template.Modified || from.Modified || to.Modified || step.Modified) return;   // yours stays
                    template.Text = Json.Str(a, "template"); from.Text = Json.Str(a, "from"); to.Text = Json.Str(a, "to"); step.Text = Json.Str(a, "step");
                    return;
                }
                var w = await Runner.Ask(web, lib, point.Checked ? "findPicked(" + pointed + ")" : "find()") as Dictionary<string, object>;
                if (mine != look || busy || w == null) return;
                string kind = Json.Str(w, "kind"), text = Json.Str(w, "text");
                if (kind == "none" && i < 3) { if (i == 1) Found("No page buttons so far…", "", Ui.Ink); continue; }
                bool pressed = kind == "next" || kind == "number" || kind == "more";
                if (auto.Checked) act.Visible = wanted = pressed;
                if (kind == "next") Found(point.Checked ? "Using your button: " + text : (text.Trim(' ', '>', '»', '›', '→').ToLowerInvariant() == "next" ? "Found the Next button." : "Found this button: " + text), "ok", Ui.Good);
                else if (kind == "number") Found("Found page numbers. The next one is " + text + ".", "ok", Ui.Good);
                else if (kind == "more") Found("Found " + text + ", saved as one page.", "ok", Ui.Good);
                else if (kind == "head") Found("Found the next page.", "ok", Ui.Good);
                else if (kind == "end") Found(point.Checked ? "Your button isn't on this page." : "This looks like the last page.", "!", Ui.Ink);
                else Found("No page buttons. Pick I'll point at the button.", "!", Ui.Ink);
                return;
            }
        } catch (Exception) { }   // the page closed or moved on, and Look runs again when the next one is in
    }
    async void ShowFound() { try { await Runner.Ask(web, lib, "find()"); await Runner.Ask(web, lib, "show()"); } catch (Exception) { } }
    async void StopPicking() { picking = false; try { await Runner.Ask(web, lib, "pick(false)"); } catch (Exception) { } }
    async void PointAt() {
        if (picking) { StopPicking(); Look(); return; }
        picking = true; act.Text = "Cancel";
        Found("Now click the Next button on the page.", "arrow", Ui.Bad);
        try {
            await Runner.Ask(web, lib, "pick(true)"); web.FocusPage();
            while (picking && point.Checked) {
                await Task.Delay(200);
                var d = await Runner.Ask(web, lib, "takePicked()") as Dictionary<string, object>;
                if (d == null) continue;
                picking = false;
                if (Json.Yes(d, "cancelled")) break;
                pointed = "{\"path\":" + Json.Quote(Json.Str(d, "path")) + ",\"text\":" + Json.Quote(Json.Str(d, "text")) + ",\"hint\":" + Json.Quote(Json.Str(d, "hint")) + ",\"rel\":" + Json.Quote(Json.Str(d, "rel")) + "}";
            }
        } catch (Exception) { }
        picking = false; act.Text = point.Checked ? "Point" : "Show me";
        Look();
    }

    // ------------------------------------------------------------ saving
    /// The choices under Save. With sites, for pages that aren't open here, so each one finds its own way on.
    Options Read(bool sites) {
        var o = new Options { Html = html.Checked, Pdf = pdf.Checked, Picture = picture.Checked, Parent = parent, Pointed = pointed, NewFolder = newFolder, FolderName = newFolder ? folderName.Text.Trim() : "", PageName = pageName.Text.Trim() };
        o.Way = auto.Checked ? Way.Auto : point.Checked ? Way.Pointed : numbers.Checked ? Way.Numbers : Way.One;
        o.Items = items.Checked; o.Sheet = sheet.Checked; if (sites && (o.Way == Way.Numbers || o.Way == Way.Pointed && pointed == "")) o.Way = Way.Auto;
        if (!o.Html && !o.Pdf && !o.Picture && (!o.Sheet || o.Items)) { Warn(o.Items ? "Tick HTML, PDF or Picture, so the items can be saved." : "Tick HTML, PDF, Picture or Excel list first."); return null; }
        if (!sites && o.Way != Way.Numbers && !shown) { Warn("Open a web page first."); address.Focus(); return null; }
        if (o.Way == Way.Pointed && pointed == "") { Warn("Press Point and click the Next button on the page first."); return null; }
        if (o.Way == Way.Numbers) {
            o.Template = template.Text.Trim();
            if (!o.Template.Contains("{page}") || Names.Address(o.Template.Replace("{page}", "1")) == "") { Warn("The address needs {page} where the number goes, like site.com/list?page={page}"); template.Focus(); return null; }
            if (!Regexes.Http.IsMatch(o.Template)) o.Template = "https://" + o.Template;
            if (!Number(from, 0, 9999999, out o.From) || !Number(to, 0, 9999999, out o.To) || !Number(step, 1, 100000, out o.Step) || o.To < o.From) { Warn("Check the page numbers. From has to be the smaller one."); return null; }
        } else if (o.Way != Way.One && !Number(max, 1, 5000, out o.Max)) { Warn("Stop after needs a number from 1 to 5000."); max.Focus(); return null; }
        if (o.Items && !Number(maxItems, 1, 100000, out o.MaxItems)) { Warn("Stop after needs a number of items from 1 to 100000."); maxItems.Focus(); return null; }
        if ((o.Way != Way.One || o.Items) && !Number(wait, 0, 600, out o.WaitSeconds)) { Warn("Wait needs a number of seconds, 0 to 600."); wait.Focus(); return null; }
        return o;
    }
    void StartRun(bool more) {
        if (busy || !ready) return;
        if (popup != null) popup.Close();   // it can sit over the Stop button
        if (more) {
            if (lastJob != null && lastRunner == runner) { job = lastJob; jobs.Set(job, () => { job.State = "saving"; job.StopAsked = false; }); if (job.Group > 0) { jobs.Hold(job.Group, false); gone.RemoveAll(g => g.Key == job); } }
            Launch(null, true); return;
        }
        note.Text = "";
        var o = Read(false); if (o == null) return;
        if (picking) StopPicking();
        Remember();
        Launch(o, false);
    }
    async void Launch(Options o, bool more) {
        if (!more) { ShowPage(); runner = new Runner(web, lib, o); list.Set(runner.All); }
        var j = job; lastJob = j; lastRunner = runner; string which = "";
        if (j != null && j.Group > 0) { var g = Queued(); which = g.Count < 2 ? "" : "Site " + (g.IndexOf(j) + 1) + " of " + g.Count + ", " + Names.Host(j.Url) + ". "; }
        if (j != null && j.Watch != null) which = "Checking " + Names.Host(j.Url) + ". ";
        var r = runner; string head = "Saving";
        r.Say = t => { if (busy && !r.Paused && !carry.Visible && stop.Enabled) Tell(head, which + t + (t.EndsWith(".") ? "" : "."), Ui.Ink); if (j != null) jobs.Set(j, () => j.Message = t); };
        Action note1 = () => { if (j != null) { jobs.Set(j, () => { j.Pages = r.Pages.ToList(); j.ItemPages = r.ItemPages.ToList(); j.Items = r.Items.ToList(); j.SheetFile = r.SheetFile; j.Folder = r.Folder ?? ""; j.Title = r.ListTitle; j.WayOn = r.WayOn; j.Buttons = r.Buttons; if (r.Folder != null) j.Full = r.In; }); if (at == 1) Sites(); } };
        r.Added = p => {
            if (p != null) { Keep(r, p); head = r.Count + " saved"; Tell(head, which + (p.Item || r.Opt.Way == Way.One ? "" : "Looking for the next page."), Ui.Ink); list.Set(r.All); }
            note1();
        };
        r.NeedYou = t => {
            carry.Visible = t != null; carry.Text = "Carry on anyway";
            if (j != null) jobs.Set(j, () => { j.State = t == null ? "saving" : "needs_person"; j.Message = t == null ? "Carrying on." : "The user has to do this in the Page Saver window: " + t; });
            Sites();
            if (t == null) { Tell(head, "Thanks. Carrying on.", Ui.Ink); return; }
            Tell("Over to you", t, Ui.Bad); if (at != 0) Go(0); Ui.Flash(this);
            if (away) PopUp("Over to you", t, true, "Open Page Saver", ShowUp, null);
        };
        busy = web.Running = true; look++;
        bool looking = r.Opt.Look;
        if (j == null || j.Watch == null) after = true;
        if (j == null || at == 0) Go(0);
        if (j != null && j.StopAsked) r.AskStop();
        bool held = j != null && j.State == "paused";
        Buttons(); pause.Text = "Pause"; pause.Enabled = stop.Enabled = true;
        if (more) head = r.Count + " saved";
        Tell(head, which + "Starting.", Ui.Ink); if (held) Pause(true);
        SetThreadExecutionState(0x80000001);   // the PC stays awake until it's done
        await r.Run(more);
        SetThreadExecutionState(0x80000000);
        busy = web.Running = false; carry.Visible = false; rested = DateTime.UtcNow;
        if (closing) { Close(); return; }
        if (j != null) { job = null; note1(); jobs.Keep(j, r.CanGoOn && !looking && j.Watch == null ? r : null); jobs.Set(j, () => { j.Message = r.Result; j.State = r.Trouble || r.All.Count == 0 && r.SheetFile == null && j.Watch == null && !(looking && r.ReachedEnd) ? "problem" : j.StopAsked || !stop.Enabled ? "stopped" : "done"; });
            if (j.Watch != null) try { watches.Edit(() => j.Watch.Done(r, DateTime.UtcNow)); } catch (IOException) { }
            Ended(j, r); }
        list.Set(r.All);
        if (r.All.Count == 0 && !r.CanGoOn && r.SheetFile == null) { after = false; if (at == 0) Go(0); Warn(r.Result); }
        else Tell(r.Count + " saved", r.Result, r.Trouble ? Ui.Bad : Ui.Good);
        Buttons(); web.Changed();
        bool alone = !looking && (j == null || j.Group == 0 && j.Watch == null);
        if (alone) { Ui.Flash(this); if (stop.Enabled) PopUp(r); }   // not when you pressed Stop yourself
        else if (!stop.Enabled) gone.RemoveAll(g => g.Key.Group > 0);
        NextJob();
    }
    Job lastJob; Runner lastRunner;
    void PopUp(Runner r) {
        bool any = r.All.Count > 0;
        PopUp(any ? r.Count + " saved" : "Nothing was saved", r.Result, r.Trouble || !any, any && Actions.Best(r.All[0]) == null ? "Open the Excel list" : "Open the first page", any ? (Action)delegate { OpenSaved(r, r.All[0]); } : null, delegate { Launch(r.Folder); });
    }
    void PopUp(string head, string text, bool trouble, string first, Action open, Action where) {
        if (popup != null) popup.Close();   // one at a time, the newest
        popup = new DonePopup((away && !home.IsEmpty ? Screen.FromRectangle(home) : away ? Screen.PrimaryScreen : Screen.FromControl(this)).WorkingArea, head, text, trouble, first, open, where);
        popup.FormClosed += (o, e) => { if (popup == o) { popup = null; if (due && !busy) BeginInvoke((Action)delegate { if (due && popup == null && !busy) Close(); }); } };
        popup.Show();
    }
    void Buttons() {
        address.ReadOnly = busy; open.Enabled = help.Enabled = !busy; back.Enabled = !busy && web.CanBack; again.Enabled = !busy;
        pause.Visible = stop.Visible = busy;
        bool any = runner != null && runner.All.Count > 0, pages = any && Actions.Best(runner.All[0]) != null, excel = runner != null && runner.SheetFile != null;
        openPages.Visible = !busy && pages; openFolder.Visible = !busy && (any || excel); openSheet.Visible = !busy && excel;
        openPages.Text = excel ? "First page" : "Open the first page"; openPages.Width = Ui.S(excel ? 134 : 240);
        openSheet.SetBounds(Ui.S(pages ? 164 : 20), openSheet.Top, Ui.S(pages ? 120 : 240), openSheet.Height); openFolder.SetBounds(Ui.S(excel && pages ? 294 : 270), openFolder.Top, Ui.S(excel && pages ? 106 : 130), openFolder.Height);
        fresh.Visible = !busy;
        bool go = !busy && runner != null && runner.CanGoOn;
        carry.Visible = go; carry.Text = "Carry on";
        fresh.Width = Ui.S(go ? 240 : 380);
        carry.SetBounds(Ui.S(go ? 270 : 20), carry.Top, Ui.S(go ? 130 : 380), carry.Height);
    }
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
}

static class Regexes { public static readonly System.Text.RegularExpressions.Regex Http = new System.Text.RegularExpressions.Regex("^https?://", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }

/// What you picked last time, kept in your Windows profile, or next to the exe when it's portable.
public static class Settings {
    public static readonly string Exe = Process.GetCurrentProcess().MainModule.FileName;   // read once, because an update renames the running file
    public static readonly string Profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Page Saver"), Folder = Portable.Find(Exe, Profile);
    static string FileName { get { return Path.Combine(Folder, "settings.txt"); } }
    public static Dictionary<string, string> Load() {
        var d = new Dictionary<string, string>();
        try {
            foreach (string line in File.ReadAllLines(FileName, Encoding.UTF8)) { int k = line.IndexOf('='); if (k > 0) d[line.Substring(0, k)] = line.Substring(k + 1); }
        } catch (Exception) { }   // first start
        return d;
    }
    public static void Save(Dictionary<string, string> d) {
        try { Directory.CreateDirectory(Folder); File.WriteAllLines(FileName, d.Select(k => k.Key + "=" + k.Value).ToArray(), new UTF8Encoding(false)); } catch (Exception) { }   // the app works without them
    }
}

static class Program {
    static readonly Dictionary<string, Assembly> loaded = new Dictionary<string, Assembly>();
    [STAThread] static void Main(string[] args) {
        WentBack = args.Contains("--wentback"); Settings.Load();
        if (args.Contains("--moved")) Moved = args.Contains("--signin") ? "Some sites may ask you to sign in again." : Portable.On ? "Take PageSaver.exe, " + Portable.Data + " and " + Portable.Pages + " with you." : "Page Saver keeps its things on this PC again.";
        if (args.Contains("--mcp")) { Mcp.Helper(); return; }
        bool due = args.Contains("--due"), first; if (due && new Watches(Settings.Folder).Due(DateTime.UtcNow).Count == 0) return;   // Windows asks every hour, and mostly there's nothing to do
        alone = new System.Threading.Mutex(true, Portable.Own(Alone), out first); if (due && !first) return;   // the open window does its own checks
        if (!first && !WentBack && !args.Contains("--updated")) {   // one is open already, maybe in the tray: that one comes up, or makes way when this is a newer version
            if (args.Contains("--quiet")) return;
            string theirs; Settings.Load().TryGetValue("version", out theirs); bool newer = Updates.Number(Updates.Mine) > Updates.Number(theirs ?? "0.0");
            Ui.AllowSetForegroundWindow(-1);
            if (Call(newer ? Leave : Show)) { if (!newer) return; try { first = alone.WaitOne(15000); } catch (System.Threading.AbandonedMutexException) { first = true; } if (!first) return; }
        }
        // Microsoft's web page parts travel inside this exe, so it stays one file.
        AppDomain.CurrentDomain.AssemblyResolve += (o, e) => {
            string name = new AssemblyName(e.Name).Name; Assembly part;
            if (loaded.TryGetValue(name, out part)) return part;   // a second copy wouldn't fit with the first
            using (var s = Ui.Asset(name + ".dll")) {
                if (s == null) return null;
                using (var m = new MemoryStream()) { s.CopyTo(m); return loaded[name] = Assembly.Load(m.ToArray()); }
            }
        };
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Ui.Start();
        Parts.Unpack();
        if (first) foreach (bool quitting in new[] { false, true }) { bool q = quitting; var h = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, q ? Leave : Show); calls.Add(h); System.Threading.ThreadPool.RegisterWaitForSingleObject(h, delegate { if (Called != null) Called(q); }, null, -1, false); }
        Open(args.Contains("--quiet"), due, first, args.Contains("--tray"));
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Open(bool quiet, bool due, bool first, bool away) { Application.Run(new PageSaver(quiet, due, first, away)); GC.KeepAlive(alone); }
    public const string Alone = "Page Saver is open"; static readonly string Show = Portable.Own("Page Saver show"), Leave = Portable.Own("Page Saver leave"); public static Action<bool> Called; static readonly List<object> calls = new List<object>();   // another copy was started: true asks this one to make way
    static bool Call(string what) { System.Threading.EventWaitHandle h; try { if (!System.Threading.EventWaitHandle.TryOpenExisting(what, out h)) return false; } catch (UnauthorizedAccessException) { return false; } using (h) return h.Set(); }
    static System.Threading.Mutex alone; public static bool WentBack; public static string Moved;   // what to say after everything went to another place
    public static void LetGo() { try { alone.ReleaseMutex(); } catch (ApplicationException) { } alone.Dispose(); }
}
