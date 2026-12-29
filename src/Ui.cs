// Colours, fonts and the drawn controls, from Folder Renamer so the apps match.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public static class Ui {
    public static readonly Color Ink = Hex("#161616"), Cream = Hex("#f6f5f1"), Dark = Hex("#1e1f20"), Bar = Hex("#111214"),
        Rule = Hex("#dcdad2"), Grey = Hex("#6b6a65"), Accent = Hex("#8fdcc8"), White = Color.White, Edge = Hex("#e6e6e6"), Good = Hex("#0c4a33"), Bad = Hex("#8c0f25");
    static readonly PrivateFontCollection fonts = new PrivateFontCollection();
    static float scale = 1;
    public const int LeastHigh = 772, LeastWide = 1156;   // the smallest window that shows everything, in design pixels

    static Color Hex(string s) { return ColorTranslator.FromHtml(s); }
    /// Design pixels to screen pixels.
    public static int S(double v) { return (int)Math.Round(v * scale); }
    public static Color Mix(Color a, Color b, double k) {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
    }

    public static Stream Asset(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

    public static void Start() {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
        var area = Screen.PrimaryScreen.WorkingArea;   // on a small screen everything gets a little smaller, so nothing has to hide
        int high = area.Height - SystemInformation.CaptionHeight - 2 * SystemInformation.FrameBorderSize.Height - 8, wide = area.Width - 2 * SystemInformation.FrameBorderSize.Width;
        scale = Math.Max(0.6f, Math.Min(scale, Math.Min(high / (float)LeastHigh, wide / (float)LeastWide)));
        foreach (string f in new[] { "BarlowCondensed-SemiBold.ttf" }) {
            try {
                byte[] data;
                using (var s = Asset(f)) using (var m = new MemoryStream()) { s.CopyTo(m); data = m.ToArray(); }
                IntPtr p = Marshal.AllocCoTaskMem(data.Length);   // must stay alive as long as the fonts do
                Marshal.Copy(data, 0, p, data.Length);
                uint n = 0;
                AddFontMemResourceEx(p, (uint)data.Length, IntPtr.Zero, ref n);   // for text boxes and drawn text
                fonts.AddMemoryFont(p, data.Length);                              // for Font objects
            } catch (Exception) { }   // Segoe UI is used instead
        }
    }
    static Font Make(string family, double px, bool bold) {
        foreach (var f in fonts.Families) {
            if (!f.Name.StartsWith(family)) continue;
            foreach (var st in new[] { bold ? FontStyle.Bold : FontStyle.Regular, FontStyle.Regular, FontStyle.Bold })
                if (f.IsStyleAvailable(st)) return new Font(f, S(px), st, GraphicsUnit.Pixel);
        }
        return new Font("Segoe UI", S(px), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }
    /// Windows' own font. Bold is its semibold.
    public static Font Body(double px, bool bold = false) {
        if (bold) { var f = new Font("Segoe UI Semibold", S(px), FontStyle.Regular, GraphicsUnit.Pixel); if (f.Name == "Segoe UI Semibold") return f; f.Dispose(); }
        return new Font("Segoe UI", S(px), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }
    public static Font Head(double px) { return Make("Barlow Condensed", px, false); }

    /// A box with round corners, and a thin line around it.
    public static void Round(Graphics g, Rectangle r, double corner, Color fill, Color line) {
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half; float w = Math.Max(1, S(1)), d = S(corner) * 2 - w, x = r.X + w / 2, y = r.Y + w / 2, right = r.Right - w / 2 - d, low = r.Bottom - w / 2 - d;
        using (var p = new GraphicsPath()) using (var b = new SolidBrush(fill)) using (var l = new Pen(line, w)) {
            p.AddArc(x, y, d, d, 180, 90); p.AddArc(right, y, d, d, 270, 90); p.AddArc(right, low, d, d, 0, 90); p.AddArc(x, low, d, d, 90, 90); p.CloseFigure();
            g.FillPath(b, p); g.DrawPath(l, p);
        }
        g.SmoothingMode = SmoothingMode.None; g.PixelOffsetMode = PixelOffsetMode.Default;
    }
    public static void Frame(Graphics g, Rectangle r, Color c, int w) {
        using (var b = new SolidBrush(c)) {
            g.FillRectangle(b, r.X, r.Y, r.Width, w); g.FillRectangle(b, r.X, r.Bottom - w, r.Width, w);
            g.FillRectangle(b, r.X, r.Y, w, r.Height); g.FillRectangle(b, r.Right - w, r.Y, w, r.Height);
        }
    }
    public static void Text(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags flags) {
        TextRenderer.DrawText(g, s, f, r, c, flags | TextFormatFlags.NoPrefix);
    }

    public static void DarkTitleBar(Form f) {
        try {
            int on = 1, color = 0x00141211;
            DwmSetWindowAttribute(f.Handle, 20, ref on, 4);
            DwmSetWindowAttribute(f.Handle, 35, ref color, 4);
        } catch (Exception) { }   // older Windows keeps its normal title bar
    }
    public static void Hint(TextBox t, string text) {
        try { SendMessage(t.Handle, 0x1501, (IntPtr)1, text); } catch (Exception) { }   // only the grey hint is lost
    }

    /// Takes a window off the taskbar and Alt+Tab, or puts it back. It still counts as open, so web pages in it keep going.
    public static void Aside(Form f, bool on, Action move) {
        ShowWindow(f.Handle, 0);
        int style = GetWindowLong(f.Handle, -20); SetWindowLong(f.Handle, -20, on ? style | 0x80 : style & ~0x80);
        move(); ShowWindow(f.Handle, on ? 8 : 5);
    }
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int how);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int what);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int what, int value);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int process);

    /// Blinks the taskbar button when the app is behind other windows.
    public static void Flash(Form f) {
        var i = new FlashInfo { Size = (uint)Marshal.SizeOf(typeof(FlashInfo)), Window = f.Handle, Flags = 2 | 12, Count = 4 };
        try { FlashWindowEx(ref i); } catch (Exception) { }
    }
    [StructLayout(LayoutKind.Sequential)] struct FlashInfo { public uint Size; public IntPtr Window; public uint Flags, Count, Timeout; }
    [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FlashInfo i);
    [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr p, uint len, IntPtr zero, ref uint n);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
}

/// Flat button with round corners: outlined, or filled when it's the main one.
public class FlatBtn : Button {
    public bool Filled, Link;
    public Color Line = Ui.Ink, Back = Ui.Accent;
    bool over, down;
    public FlatBtn() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Font = Ui.Body(15, true); Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { over = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Color line = Enabled ? Line : Ui.Mix(Back, Line, 0.42);
        Color fill = Filled ? line : Back, text = Filled ? Back : line;
        if (Filled && Back == Ui.Accent) text = Ui.White;
        Color edge = Back == Ui.Accent && !Filled ? Ui.Mix(Back, Line, 0.22) : line;
        if (Enabled && over && !Link) fill = Filled ? Ui.Mix(fill, Ui.Cream, down ? 0.28 : 0.15) : Ui.Mix(fill, Line, down ? 0.2 : 0.1);
        e.Graphics.Clear(Back);
        if (!Link) Ui.Round(e.Graphics, ClientRectangle, 8, fill, edge);
        if (Focused && ShowFocusCues) {
            var r = ClientRectangle; r.Inflate(-Ui.S(5), -Ui.S(5));
            Ui.Frame(e.Graphics, r, text, 1);
        }
        using (var f = Link ? new Font(Font, FontStyle.Underline | Font.Style) : (Font)Font.Clone())
            Ui.Text(e.Graphics, Text, f, ClientRectangle, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

/// A round choice, one of several.
public class Choice : RadioButton {
    public Choice() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Font = Ui.Body(15); Cursor = Cursors.Hand; AutoSize = false;
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(Ui.Accent); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half;
        int s = Ui.S(22); float w = Math.Max(1, Ui.S(1));
        var o = new Rectangle(0, (Height - s) / 2, s, s);
        using (var b = new SolidBrush(Ui.Cream)) g.FillEllipse(b, o.X + w / 2, o.Y + w / 2, s - w, s - w);
        using (var p = new Pen(Ui.Ink, w)) g.DrawEllipse(p, o.X + w / 2, o.Y + w / 2, s - w, s - w);
        if (Checked) { var i = o; i.Inflate(-Ui.S(6), -Ui.S(6)); using (var b = new SolidBrush(Ui.Ink)) g.FillEllipse(b, i); }
        var r = new Rectangle(o.Right + Ui.S(10), 0, Width - o.Right - Ui.S(10), Height);
        if (Focused && ShowFocusCues) Ui.Frame(g, new Rectangle(r.X - Ui.S(3), 0, r.Width, r.Height), Ui.Ink, 1);
        Ui.Text(g, Text, Font, r, Ui.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

public class Tick : CheckBox {
    public Tick() {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Font = Ui.Body(15); Cursor = Cursors.Hand; AutoSize = false;
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        g.Clear(Ui.Accent);
        int s = Ui.S(22);
        var box = new Rectangle(0, (Height - s) / 2, s, s);
        using (var b = new SolidBrush(Checked ? Ui.Ink : Ui.Cream)) g.FillRectangle(b, box);
        Ui.Frame(g, box, Ui.Ink, Math.Max(1, Ui.S(1)));
        if (Checked) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = new Pen(Ui.White, Ui.S(2)))
                g.DrawLines(p, new[] { new PointF(box.X + s * .21f, box.Y + s * .50f), new PointF(box.X + s * .41f, box.Y + s * .70f), new PointF(box.X + s * .77f, box.Y + s * .33f) });
        }
        var r = new Rectangle(box.Right + Ui.S(10), 0, Width - box.Right - Ui.S(10), Height);
        if (Focused && ShowFocusCues) Ui.Frame(g, new Rectangle(r.X - Ui.S(3), 0, r.Width, r.Height), Ui.Ink, 1);
        Ui.Text(g, Text, Font, r, Ui.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

/// White box with round corners around a borderless text box, with an ink edge while you type in it.
public class Field : Panel {
    public readonly TextBox Box = new TextBox();
    public bool Tight;
    public Field() {
        DoubleBuffered = true; BackColor = Ui.White; Cursor = Cursors.IBeam;
        Box.BorderStyle = BorderStyle.None; Box.Font = Ui.Body(16); Box.BackColor = Ui.White; Box.ForeColor = Ui.Ink;
        Controls.Add(Box);
        Box.GotFocus += delegate { Invalidate(); };
        Box.LostFocus += delegate { Invalidate(); };
        Click += delegate { Box.Focus(); };
    }
    protected override void OnResize(EventArgs e) {
        base.OnResize(e);
        int pad = Ui.S(Tight ? 8 : 13);
        Box.SetBounds(pad, (Height - Box.Height) / 2, Math.Max(10, Width - pad * 2), Box.Height);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent.BackColor); Ui.Round(e.Graphics, ClientRectangle, 6, Ui.White, Box.Focused ? Ui.Ink : Ui.Edge);
    }
}

/// Text on the coloured background.
public class Words : Label {
    public bool Boxed, Wrap, Centered, PathText;
    public Words() { AutoSize = false; UseMnemonic = false; DoubleBuffered = true; ForeColor = Ui.Ink; BackColor = Ui.Accent; Font = Ui.Body(15); }
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Boxed ? Parent.BackColor : BackColor);
        var r = ClientRectangle;
        if (Boxed) { Ui.Round(e.Graphics, r, 6, BackColor, Ui.Ink); r.Inflate(-Ui.S(13), 0); }
        bool wrap = Wrap || !Boxed && !Centered && Height > Font.Height * 2;
        Ui.Text(e.Graphics, Text, Font, r, ForeColor, (wrap ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis)
            | (wrap ? TextFormatFlags.Top : TextFormatFlags.VerticalCenter) | (PathText ? TextFormatFlags.PathEllipsis : 0)
            | (Centered ? TextFormatFlags.HorizontalCenter : 0) | TextFormatFlags.NoPadding);
    }
}

/// The small signs: dot, tick, ! and arrow. Drawn, so they never depend on a font having them.
public class Sign : Control {
    public Sign() { DoubleBuffered = true; BackColor = Ui.Accent; ForeColor = Ui.Ink; TabStop = false; }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnForeColorChanged(EventArgs e) { Invalidate(); base.OnForeColorChanged(e); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Math.Min(Width, Height), x = (Width - s) / 2, y = (Height - s) / 2;
        Func<double, double, PointF> P = (a, b) => new PointF(x + (float)a * s, y + (float)b * s);
        using (var b = new SolidBrush(ForeColor)) using (var p = new Pen(ForeColor, Ui.S(3))) {
            if (Text == "ok") g.DrawLines(p, new[] { P(.15, .52), P(.40, .76), P(.85, .24) });
            else if (Text == "!") { g.DrawLine(p, P(.5, .14), P(.5, .60)); g.FillEllipse(b, P(.5, 0).X - Ui.S(2), P(0, .74).Y, Ui.S(4), Ui.S(4)); }
            else if (Text == "arrow") { g.DrawLine(p, P(0, .5), P(.9, .5)); g.DrawLines(p, new[] { P(.58, .2), P(.92, .5), P(.58, .8) }); }
            else g.FillEllipse(b, x + s * .28f, y + s * .28f, s * .44f, s * .44f);
        }
    }
}

/// The dark strip at the top with the app's name on a folder tab.
public class Band : Panel {
    readonly Image icon;
    readonly Font font = Ui.Head(32);
    public Band() {
        DoubleBuffered = true; BackColor = Ui.Dark;
        using (var s = Ui.Asset("icon.png")) icon = new Bitmap(s);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        const string title = "Page Saver";
        int h = Height, t = Ui.S(14), x = Ui.S(14), icon0 = Ui.S(36), left = Ui.S(26);
        int tw = TextRenderer.MeasureText(g, title, font, Size.Empty, TextFormatFlags.NoPadding).Width;
        int tx = left + icon0 + Ui.S(10), right = tx + tw + Ui.S(16), slant = Ui.S(18), r = Ui.S(16);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var p = new GraphicsPath()) using (var b = new SolidBrush(Ui.Accent)) {
            p.AddArc(x, t, r, r, 180, 90);
            p.AddBezier(right - Ui.S(8), t, right + Ui.S(2), t, right + Ui.S(3), t + Ui.S(5), right + Ui.S(5), t + Ui.S(10));
            p.AddLine(right + slant, h + 1, x, h + 1);
            p.CloseFigure();
            g.FillPath(b, p);
        }
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(icon, new Rectangle(left, t + (h - t - icon0) / 2, icon0, icon0));
        Ui.Text(g, title, font, new Rectangle(tx, t, tw + Ui.S(8), h - t), Ui.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
}

/// The pages saved so far. Double-click one to open it.
public class PageList : DataGridView {
    public Action<Saved> Chosen = delegate { };
    List<Saved> pages = new List<Saved>();
    public PageList() {
        DoubleBuffered = true;
        ReadOnly = true; AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = false; RowHeadersVisible = false;
        MultiSelect = false; SelectionMode = DataGridViewSelectionMode.FullRowSelect; StandardTab = true; ScrollBars = ScrollBars.Vertical;
        BorderStyle = BorderStyle.None; BackgroundColor = Ui.White; GridColor = Ui.Rule;
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal; ColumnHeadersVisible = false; AccessibleName = "Saved pages";
        var cell = DefaultCellStyle;
        cell.BackColor = Ui.White; cell.SelectionBackColor = Ui.Mix(Ui.White, Ui.Accent, 0.5); cell.ForeColor = cell.SelectionForeColor = Ui.Ink;
        cell.Font = Ui.Body(15); cell.Padding = new Padding(Ui.S(6), 0, 0, 0);
        Columns.Add(new DataGridViewTextBoxColumn { Width = Ui.S(52) });
        Columns.Add(new DataGridViewTextBoxColumn { AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        Columns[0].DefaultCellStyle.Font = Ui.Body(15, true);
        CellDoubleClick += (o, e) => { if (e.RowIndex >= 0 && e.RowIndex < pages.Count) Chosen(pages[e.RowIndex]); };
    }
    public void Set(List<Saved> now) {
        pages = now;
        int first = Ui.S(now.Any(p => p.Item) ? 82 : 52); if (Columns[0].Width != first) Columns[0].Width = first;
        if (Rows.Count > now.Count) Rows.Clear();
        for (int i = 0; i < now.Count; i++) {
            int r = i < Rows.Count ? i : Rows.Add();
            if (r == i && Equals(Rows[r].Tag, now[i])) { if (!Equals(Rows[r].Cells[1].Value, now[i].Title)) Rows[r].Cells[1].Value = now[i].Title; continue; }
            Rows[r].Tag = now[i]; Rows[r].Height = Ui.S(30);
            Rows[r].Cells[0].Value = now[i].Item ? "Item " + now[i].Number : now[i].Number.ToString(); Rows[r].Cells[1].Value = now[i].Title; Rows[r].Cells[1].ToolTipText = now[i].Url;
            Rows[r].Cells[0].Style.Font = now[i].Item ? DefaultCellStyle.Font : Columns[0].DefaultCellStyle.Font;
        }
        if (Rows.Count > 0) { FirstDisplayedScrollingRowIndex = Rows.Count - 1; ClearSelection(); }
    }
}

/// Rows with a bold line and a smaller one under it: sites in the queue, sites that are checked, and what a search found.
public class CardList : DataGridView {
    public Action<int> Chosen = delegate { };
    public Action Picked = delegate { };
    readonly Font head = Ui.Body(15, true), body = Ui.Body(13.5);
    List<string[]> rows = new List<string[]>();
    bool filling;
    public int Lines = 1;
    public CardList() {
        DoubleBuffered = true; ReadOnly = true; AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = false; RowHeadersVisible = ColumnHeadersVisible = false;
        MultiSelect = false; SelectionMode = DataGridViewSelectionMode.FullRowSelect; StandardTab = true; ScrollBars = ScrollBars.Vertical;
        BorderStyle = BorderStyle.None; BackgroundColor = Ui.White; GridColor = Ui.Rule; CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        DefaultCellStyle.BackColor = Ui.White; DefaultCellStyle.SelectionBackColor = Ui.Mix(Ui.White, Ui.Accent, 0.5); DefaultCellStyle.ForeColor = DefaultCellStyle.SelectionForeColor = Ui.Ink;
        Columns.Add(new DataGridViewTextBoxColumn { AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        CellDoubleClick += (o, e) => { if (e.RowIndex >= 0 && e.RowIndex < rows.Count) Chosen(e.RowIndex); };
        KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter && At >= 0) { e.Handled = e.SuppressKeyPress = true; Chosen(At); } };
        SelectionChanged += delegate { if (!filling) Picked(); };
    }
    public int At { get { return SelectedRows.Count > 0 && SelectedRows[0].Index < rows.Count ? SelectedRows[0].Index : -1; } }
    /// Each row is a bold line, the line under it, and "bad" when it needs a look.
    public void Set(List<string[]> now, bool keep) {
        int was = keep ? At : -1, top = keep && Rows.Count > 0 ? FirstDisplayedScrollingRowIndex : 0;
        filling = true; rows = now;
        if (Rows.Count != now.Count) { Rows.Clear(); if (now.Count > 0) { RowTemplate.Height = Ui.S(30 + 19 * Lines); Rows.Add(now.Count); } }
        for (int i = 0; i < now.Count; i++) Rows[i].Cells[0].Value = now[i][0] + ". " + now[i][1];   // for screen readers; the painting is below
        ClearSelection(); if (was >= 0 && was < now.Count) Rows[was].Selected = true;
        if (top > 0 && top < now.Count) FirstDisplayedScrollingRowIndex = top;
        filling = false; Invalidate(); Picked();
    }
    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e) {
        if (e.RowIndex < 0 || e.RowIndex >= rows.Count) return;
        var r = rows[e.RowIndex]; var b = e.CellBounds; e.PaintBackground(b, (e.State & DataGridViewElementStates.Selected) != 0);
        int x = b.X + Ui.S(10), w = b.Width - Ui.S(20);
        Ui.Text(e.Graphics, r[0], head, new Rectangle(x, b.Y + Ui.S(5), w, Ui.S(20)), Ui.Ink, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        Ui.Text(e.Graphics, r[1], body, new Rectangle(x, b.Y + Ui.S(26), w, b.Height - Ui.S(28)), r.Length > 2 && r[2] == "bad" ? Ui.Bad : Ui.Grey, (Lines > 1 ? TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl : TextFormatFlags.SingleLine) | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        e.Handled = true;
    }
}

/// A big white box to paste many lines in.
public class Paper : Panel {
    public readonly TextBox Box = new TextBox();
    public Paper() {
        DoubleBuffered = true; BackColor = Ui.White; Box.Multiline = true; Box.WordWrap = false; Box.ScrollBars = ScrollBars.Vertical; Box.AcceptsReturn = true; Box.MaxLength = 2000000;
        Box.BorderStyle = BorderStyle.None; Box.Font = Ui.Body(15); Box.BackColor = Ui.White; Box.ForeColor = Ui.Ink; Controls.Add(Box);
        Box.GotFocus += delegate { Invalidate(); }; Box.LostFocus += delegate { Invalidate(); };
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); int p = Ui.S(8); Box.SetBounds(p, p, Math.Max(10, Width - p - Ui.S(3)), Math.Max(10, Height - p * 2)); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Parent.BackColor); Ui.Round(e.Graphics, ClientRectangle, 6, Ui.White, Box.Focused ? Ui.Ink : Ui.Edge); }
}

/// The pop-up in the corner of the screen when a save is over. It stays on top until it's closed, and never takes the keyboard.
public class DonePopup : Form {
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x8; return p; } }   // no focus, not in Alt+Tab, on top
    public DonePopup(Rectangle area, string title, string text, bool trouble, string first, Action openPage, Action openFolder) {
        Text = "Page Saver: " + title; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual;
        BackColor = Ui.Ink; DoubleBuffered = true; Size = new Size(Ui.S(390), Ui.S(openPage == null ? 110 : 164));
        Location = new Point(area.Right - Width - Ui.S(16), area.Bottom - Height - Ui.S(16));
        var sign = new Sign { Text = trouble ? "!" : "ok", BackColor = Ui.Ink, ForeColor = Ui.Accent, Bounds = new Rectangle(Ui.S(20), Ui.S(22), Ui.S(24), Ui.S(24)) };
        var head = new Words { Text = title, Font = Ui.Body(22, true), BackColor = Ui.Ink, ForeColor = Ui.Cream, Bounds = new Rectangle(Ui.S(56), Ui.S(14), Ui.S(248), Ui.S(38)) };
        var more = new Words { Text = text, Wrap = true, BackColor = Ui.Ink, ForeColor = Ui.Cream, Bounds = new Rectangle(Ui.S(20), Ui.S(58), Ui.S(350), Ui.S(42)) };
        var close = Button("Close", 312, 14, 64, 30); close.Link = true; close.Click += delegate { Close(); };
        Controls.AddRange(new Control[] { sign, head, more, close });
        if (openPage == null) return;
        var page = Button(first, 20, 110, 194, 38); page.Filled = true; page.Click += delegate { Close(); openPage(); };
        Controls.Add(page); if (openFolder == null) return;
        var folder = Button("Open the folder", 224, 110, 146, 38); folder.Click += delegate { Close(); openFolder(); };
        Controls.Add(folder);
    }
    static FlatBtn Button(string s, int x, int y, int w, int h) {
        return new FlatBtn { Text = s, Line = Ui.Cream, Back = Ui.Ink, Font = Ui.Body(14, true), Bounds = new Rectangle(Ui.S(x), Ui.S(y), Ui.S(w), Ui.S(h)) };
    }
    protected override void OnPaint(PaintEventArgs e) { Ui.Frame(e.Graphics, ClientRectangle, Ui.Accent, Ui.S(3)); }
}

/// Step-by-step pop-up that points at each control, as in Folder Renamer.
public class Guide {
    public class Step { public Control Target, Last, Under; public string Title, Text; public Action Before; }
    readonly Form form;
    readonly Step[] steps;
    readonly Action finished;
    readonly Panel card = new Panel();
    readonly Panel[] ring = new Panel[4];
    readonly Words count, title, text;
    readonly FlatBtn back, next;
    int at;

    public Guide(Form form, Step[] steps, Action finished) {
        this.form = form; this.steps = steps; this.finished = finished;
        card.BackColor = Ui.Ink; card.Visible = false; card.Size = new Size(Ui.S(370), Ui.S(214));
        count = Add(Ui.Body(13, true), 16, 18); title = Add(Ui.Body(20, true), 36, 34); text = Add(Ui.Body(15), 74, 80);
        var skip = Button("Skip guide", 18, 90, true); back = Button("Back", 186, 74, false); next = Button("Next", 268, 84, false);
        next.Filled = true;
        card.Paint += delegate(object o, PaintEventArgs e) { Ui.Frame(e.Graphics, card.ClientRectangle, Ui.Cream, Ui.S(2)); };
        skip.Click += delegate { Finish(); };
        back.Click += delegate { at--; Show(); };
        next.Click += delegate { if (++at >= steps.Length) Finish(); else Show(); };
        for (int i = 0; i < 4; i++) { ring[i] = new Panel { BackColor = Ui.Ink, Visible = false }; form.Controls.Add(ring[i]); }
        form.Controls.Add(card);
        form.Resize += delegate { if (card.Visible) Place(); };
    }
    Words Add(Font f, int y, int h) {
        var w = new Words { Font = f, BackColor = Ui.Ink, ForeColor = Ui.Cream, Bounds = new Rectangle(Ui.S(20), Ui.S(y), Ui.S(330), Ui.S(h)) };
        card.Controls.Add(w); return w;
    }
    FlatBtn Button(string s, int x, int w, bool link) {
        var b = new FlatBtn { Text = s, Link = link, Line = Ui.Cream, Back = Ui.Ink, Font = Ui.Body(14, true), Bounds = new Rectangle(Ui.S(x), Ui.S(164), Ui.S(w), Ui.S(34)) };
        card.Controls.Add(b); return b;
    }
    public void Start() { at = 0; Show(); }
    void Show() {
        if (steps[at].Before != null) steps[at].Before();
        count.Text = "STEP " + (at + 1) + " OF " + steps.Length; title.Text = steps[at].Title; text.Text = steps[at].Text;
        back.Visible = at > 0; next.Text = at == steps.Length - 1 ? "Got it" : "Next";
        card.Visible = true;
        foreach (var p in ring) { p.Visible = true; p.BringToFront(); }
        Place(); card.BringToFront(); next.Focus();
    }
    void Place() {
        var t = steps[at].Target;
        var r = On(t);
        if (steps[at].Last != null) r = Rectangle.Union(r, On(steps[at].Last));
        r.Inflate(Ui.S(6), Ui.S(6));
        int w = Ui.S(3);
        foreach (var p in ring) p.BackColor = r.Y < Ui.S(54) ? Ui.Accent : Ui.Ink;   // the top strip is dark
        ring[0].SetBounds(r.X, r.Y, r.Width, w); ring[1].SetBounds(r.X, r.Bottom - w, r.Width, w);
        ring[2].SetBounds(r.X, r.Y, w, r.Height); ring[3].SetBounds(r.Right - w, r.Y, w, r.Height);
        int gap = Ui.S(12), y = (steps[at].Under == null ? r.Bottom : On(steps[at].Under).Bottom) + gap;
        if (y + card.Height > form.ClientSize.Height - gap) y = r.Y - gap - card.Height;
        int x = Math.Min(r.X, form.ClientSize.Width - card.Width - Ui.S(30));
        if (r.X > card.Width + gap * 2 && r.X > form.ClientSize.Width / 2 && r.Y > Ui.S(62)) {   // beside things in the right panel, not over them
            x = Math.Min(r.X, On(t.Parent).X + Ui.S(10)) - gap - card.Width; y = Math.Min(r.Y, form.ClientSize.Height - card.Height - gap);
        }
        card.Location = new Point(Math.Max(Ui.S(30), x), Math.Max(gap, y));
    }
    Rectangle On(Control c) { return form.RectangleToClient(c.Parent.RectangleToScreen(c.Bounds)); }
    void Finish() {
        card.Visible = false;
        foreach (var p in ring) p.Visible = false;
        finished();
    }
}

/// The modern Windows "Select Folder" window. The one built into .NET Framework is the old tree.
public static class PickFolder {
    public static string Show(IntPtr owner, string start) {
        var d = (IFileDialog)new FileOpenDialog();
        try {
            d.SetOptions(0x20 | 0x40);   // folders only, real paths only
            d.SetTitle("Where should the pages go?");
            IShellItem item;
            var id = typeof(IShellItem).GUID;
            if (Directory.Exists(start) && SHCreateItemFromParsingName(Path.GetFullPath(start), IntPtr.Zero, ref id, out item) == 0) d.SetFolder(item);
            if (d.Show(owner) != 0) return null;   // cancelled
            d.GetResult(out item);
            IntPtr p;
            item.GetDisplayName(0x80058000, out p);
            try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
        } finally { Marshal.ReleaseComObject(d); }
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path, IntPtr ctx, ref Guid id, out IShellItem item);
    [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class FileOpenDialog { }
    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileDialog {
        [PreserveSig] int Show(IntPtr owner);
        void SetFileTypes(uint n, IntPtr p); void SetFileTypeIndex(uint i); void GetFileTypeIndex(out uint i);
        void Advise(IntPtr p, out uint c); void Unadvise(uint c); void SetOptions(uint o); void GetOptions(out uint o);
        void SetDefaultFolder(IShellItem i); void SetFolder(IShellItem i); void GetFolder(out IShellItem i); void GetCurrentSelection(out IShellItem i);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string s); void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string s);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string s); void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string s);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string s); void GetResult(out IShellItem i);
    }
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {
        void BindToHandler(IntPtr p, ref Guid a, ref Guid b, out IntPtr r); void GetParent(out IShellItem i);
        void GetDisplayName(uint kind, out IntPtr name); void GetAttributes(uint m, out uint a); void Compare(IShellItem i, uint h, out int o);
    }
}
