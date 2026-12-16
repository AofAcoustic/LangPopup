// LangPopup - shows a fading badge in the middle of the screen when the keyboard language changes.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        bool created;
        using (var mutex = new Mutex(true, "LangPopup_SingleInstance", out created))
        {
            if (!created) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Watcher());
        }
    }
}

// ---------------------------------------------------------------- UI language
static class L
{
    public static string Lang = "th";   // "th" or "en"
    public static string T(string th, string en) { return Lang == "en" ? en : th; }
}

// ---------------------------------------------------------------- settings
class Settings
{
    public string UiLang = "th";                      // "th" | "en"
    public int SizePct = 100;                         // 50..200
    public Color Bg = Color.FromArgb(34, 34, 40);
    public Color Fg = Color.White;
    public int BgOpacity = 93;                        // 10..100 (%)
    public int InMs = 220, HoldMs = 750, OutMs = 420;

    static string FilePath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"); } }

    public Settings Clone() { return (Settings)MemberwiseClone(); }

    public static Settings Load()
    {
        var s = new Settings();
        try
        {
            if (!File.Exists(FilePath)) return s;
            foreach (var raw in File.ReadAllLines(FilePath))
            {
                int i = raw.IndexOf('=');
                if (i <= 0) continue;
                string k = raw.Substring(0, i).Trim(), v = raw.Substring(i + 1).Trim();
                switch (k)
                {
                    case "Language": s.UiLang = v == "en" ? "en" : "th"; break;
                    case "Size": s.SizePct = Clamp(int.Parse(v), 50, 200); break;
                    case "Background": s.Bg = ColorTranslator.FromHtml(v); break;
                    case "Text": s.Fg = ColorTranslator.FromHtml(v); break;
                    case "Opacity": s.BgOpacity = Clamp(int.Parse(v), 10, 100); break;
                    case "FadeIn": s.InMs = Clamp(int.Parse(v), 0, 2000); break;
                    case "Hold": s.HoldMs = Clamp(int.Parse(v), 100, 5000); break;
                    case "FadeOut": s.OutMs = Clamp(int.Parse(v), 0, 3000); break;
                }
            }
        }
        catch { }
        return s;
    }

    public void Save()
    {
        File.WriteAllLines(FilePath, new[] {
            "Language=" + UiLang,
            "Size=" + SizePct,
            "Background=" + ColorTranslator.ToHtml(Bg),
            "Text=" + ColorTranslator.ToHtml(Fg),
            "Opacity=" + BgOpacity,
            "FadeIn=" + InMs,
            "Hold=" + HoldMs,
            "FadeOut=" + OutMs,
        });
    }

    public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
}

static class AutoStart
{
    static string Lnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "LangPopup.lnk"); } }

    public static bool Enabled { get { return File.Exists(Lnk); } }

    public static void Set(bool on)
    {
        if (!on) { if (File.Exists(Lnk)) File.Delete(Lnk); return; }
        Type t = Type.GetTypeFromProgID("WScript.Shell");
        object sh = Activator.CreateInstance(t);
        object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { Lnk });
        Type st = sc.GetType();
        st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { Application.ExecutablePath });
        st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(Application.ExecutablePath) });
        st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Show a badge when the keyboard language changes" });
        st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
    }
}

// ---------------------------------------------------------------- watcher + tray
class Watcher : ApplicationContext
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr pid);
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint threadId);

    readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Badge badge;
    Settings settings;
    SettingsForm settingsForm;
    IntPtr lastHwnd = IntPtr.Zero;
    int lastLang = -1;
    ToolStripItem miSettings, miTest, miExit;

    void RelabelTray()
    {
        tray.Text = L.T("LangPopup - แจ้งเตือนเปลี่ยนภาษา", "LangPopup - language switch badge");
        miSettings.Text = L.T("ตั้งค่า...", "Settings...");
        miTest.Text = L.T("ทดสอบ", "Test");
        miExit.Text = L.T("ปิดโปรแกรม", "Exit");
    }

    public Watcher()
    {
        settings = Settings.Load();
        L.Lang = settings.UiLang;
        badge = new Badge(settings);

        tray.Icon = SystemIcons.Information;
        var menu = new ContextMenuStrip();
        miSettings = menu.Items.Add("", null, (s, e) => OpenSettings());
        miSettings.Font = new Font(miSettings.Font, FontStyle.Bold);
        miTest = menu.Items.Add("", null, (s, e) => Preview());
        menu.Items.Add(new ToolStripSeparator());
        miExit = menu.Items.Add("", null, (s, e) => { tray.Visible = false; Application.Exit(); });
        tray.ContextMenuStrip = menu;
        RelabelTray();
        tray.DoubleClick += (s, e) => OpenSettings();
        tray.Visible = true;

        poll.Interval = 60;
        poll.Tick += OnTick;
        poll.Start();
    }

    public static int CurrentLang()
    {
        IntPtr hwnd = GetForegroundWindow();
        uint tid = GetWindowThreadProcessId(hwnd, IntPtr.Zero);
        int lang = (int)((long)GetKeyboardLayout(tid) & 0xFFFF);
        return lang == 0 ? CultureInfo.CurrentUICulture.LCID : lang;
    }

    void Preview()
    {
        Screen sc = settingsForm != null && settingsForm.Visible ? Screen.FromControl(settingsForm) : Screen.PrimaryScreen;
        badge.ShowLang(CurrentLang(), sc);
    }

    void OpenSettings()
    {
        if (settingsForm != null && !settingsForm.IsDisposed) { settingsForm.Activate(); return; }
        settingsForm = new SettingsForm(settings,
            preview => { badge.S = preview; Preview(); },
            saved => { settings = saved; badge.S = saved; L.Lang = saved.UiLang; RelabelTray(); },
            () => { badge.S = settings; L.Lang = settings.UiLang; RelabelTray(); });
        settingsForm.Show();
        settingsForm.Activate();
    }

    void OnTick(object sender, EventArgs e)
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return;
        uint tid = GetWindowThreadProcessId(hwnd, IntPtr.Zero);
        int lang = (int)((long)GetKeyboardLayout(tid) & 0xFFFF);
        if (lang == 0) return;

        // Only react when the language changes inside the same window,
        // so simply switching between apps does not trigger the badge.
        if (hwnd == lastHwnd && lastLang != -1 && lang != lastLang)
            badge.ShowLang(lang, Screen.FromHandle(hwnd));

        lastHwnd = hwnd;
        lastLang = lang;
    }
}

// ---------------------------------------------------------------- settings window
class SettingsForm : Form
{
    readonly Settings original;
    readonly Settings work;
    readonly Action<Settings> onPreview, onSave;
    readonly Action onCancel;
    bool saved, loading;

    TrackBar size, opacity;
    Label sizeVal, opacityVal;
    Button bgBtn, fgBtn;
    NumericUpDown fadeIn, hold, fadeOut;
    CheckBox autostart;
    ComboBox uiLang;
    readonly System.Collections.Generic.List<Tuple<Control, string, string>> texts = new System.Collections.Generic.List<Tuple<Control, string, string>>();

    T Tr<T>(T c, string th, string en) where T : Control
    {
        texts.Add(Tuple.Create((Control)c, th, en));
        c.Text = L.T(th, en);
        return c;
    }

    void Relabel()
    {
        Text = L.T("LangPopup - ตั้งค่า", "LangPopup - Settings");
        foreach (var t in texts) t.Item1.Text = L.T(t.Item2, t.Item3);
    }

    public SettingsForm(Settings current, Action<Settings> onPreview, Action<Settings> onSave, Action onCancel)
    {
        original = current;
        work = current.Clone();
        this.onPreview = onPreview; this.onSave = onSave; this.onCancel = onCancel;

        Text = L.T("LangPopup - ตั้งค่า", "LangPopup - Settings");
        Font = new Font("Leelawadee UI", 10f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);
        Icon = SystemIcons.Information;

        var grid = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Fill };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));

        uiLang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140, Anchor = AnchorStyles.Left };
        uiLang.Items.AddRange(new object[] { "ไทย", "English" });
        AddRow(grid, "ภาษา", "Language", uiLang, null);

        size = new TrackBar { Minimum = 50, Maximum = 200, TickFrequency = 25, SmallChange = 5, LargeChange = 25, Dock = DockStyle.Fill };
        sizeVal = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
        AddRow(grid, "ขนาด", "Size", size, sizeVal);

        bgBtn = ColorButton();
        AddRow(grid, "สีพื้นหลัง", "Background color", bgBtn, null);
        fgBtn = ColorButton();
        AddRow(grid, "สีตัวอักษร", "Text color", fgBtn, null);

        opacity = new TrackBar { Minimum = 10, Maximum = 100, TickFrequency = 10, SmallChange = 5, LargeChange = 10, Dock = DockStyle.Fill };
        opacityVal = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
        AddRow(grid, "ความทึบของพื้นหลัง", "Background opacity", opacity, opacityVal);

        fadeIn = Num(0, 2000, 20);
        AddRow(grid, "เวลาเฟดเข้า", "Fade-in time", fadeIn, Unit());
        hold = Num(100, 5000, 50);
        AddRow(grid, "เวลาค้างไว้", "Hold time", hold, Unit());
        fadeOut = Num(0, 3000, 20);
        AddRow(grid, "เวลาเฟดออก", "Fade-out time", fadeOut, Unit());

        autostart = Tr(new CheckBox { AutoSize = true, Margin = new Padding(3, 12, 3, 3) },
            "เปิดโปรแกรมอัตโนมัติเมื่อเปิดเครื่อง", "Start automatically with Windows");
        grid.Controls.Add(autostart, 0, grid.RowCount);
        grid.SetColumnSpan(autostart, 3);
        grid.RowCount++;

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 14, 0, 0) };
        var ok = Tr(new Button { AutoSize = true, MinimumSize = new Size(90, 32) }, "บันทึก", "Save");
        var cancel = Tr(new Button { AutoSize = true, MinimumSize = new Size(90, 32), DialogResult = DialogResult.Cancel }, "ยกเลิก", "Cancel");
        var reset = Tr(new Button { AutoSize = true, MinimumSize = new Size(90, 32) }, "ค่าเริ่มต้น", "Defaults");
        var test = Tr(new Button { AutoSize = true, MinimumSize = new Size(90, 32) }, "ทดสอบ", "Test");
        buttons.Controls.AddRange(new Control[] { ok, cancel, reset, test });
        grid.Controls.Add(buttons, 0, grid.RowCount);
        grid.SetColumnSpan(buttons, 3);
        grid.RowCount++;
        Controls.Add(grid);
        AcceptButton = ok; CancelButton = cancel;

        LoadFrom(work);
        autostart.Checked = AutoStart.Enabled;
        uiLang.SelectedIndex = work.UiLang == "en" ? 1 : 0;
        uiLang.SelectedIndexChanged += (s, e) =>
        {
            work.UiLang = uiLang.SelectedIndex == 1 ? "en" : "th";
            L.Lang = work.UiLang;
            Relabel();
        };

        size.ValueChanged += (s, e) => Changed();
        opacity.ValueChanged += (s, e) => Changed();
        fadeIn.ValueChanged += (s, e) => Changed();
        hold.ValueChanged += (s, e) => Changed();
        fadeOut.ValueChanged += (s, e) => Changed();
        bgBtn.Click += (s, e) => PickColor(bgBtn);
        fgBtn.Click += (s, e) => PickColor(fgBtn);
        test.Click += (s, e) => onPreview(work);
        reset.Click += (s, e) => { var d = new Settings(); LoadFrom(d); Changed(); };
        cancel.Click += (s, e) => Close();
        ok.Click += (s, e) => Save();
    }

    void AddRow(TableLayoutPanel g, string th, string en, Control ctl, Control right)
    {
        int r = g.RowCount;
        g.Controls.Add(Tr(new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 14, 6) }, th, en), 0, r);
        g.Controls.Add(ctl, 1, r);
        if (right != null) g.Controls.Add(right, 2, r);
        g.RowCount = r + 1;
    }

    static Label Unit() { return new Label { Text = "ms", AutoSize = true, Anchor = AnchorStyles.Left }; }

    static NumericUpDown Num(int min, int max, int step)
    {
        return new NumericUpDown { Minimum = min, Maximum = max, Increment = step, Width = 100, Anchor = AnchorStyles.Left };
    }

    static Button ColorButton()
    {
        var b = new Button { Width = 100, Height = 30, FlatStyle = FlatStyle.Flat, Anchor = AnchorStyles.Left };
        b.FlatAppearance.BorderColor = Color.Gray;
        return b;
    }

    void LoadFrom(Settings s)
    {
        loading = true;
        size.Value = s.SizePct;
        opacity.Value = s.BgOpacity;
        fadeIn.Value = s.InMs;
        hold.Value = s.HoldMs;
        fadeOut.Value = s.OutMs;
        bgBtn.BackColor = s.Bg;
        fgBtn.BackColor = s.Fg;
        loading = false;
        UpdateLabels();
    }

    void UpdateLabels()
    {
        sizeVal.Text = size.Value + "%";
        opacityVal.Text = opacity.Value + "%";
    }

    void Changed()
    {
        UpdateLabels();
        if (loading) return;
        work.SizePct = size.Value;
        work.BgOpacity = opacity.Value;
        work.InMs = (int)fadeIn.Value;
        work.HoldMs = (int)hold.Value;
        work.OutMs = (int)fadeOut.Value;
        work.Bg = bgBtn.BackColor;
        work.Fg = fgBtn.BackColor;
        onPreview(work);
    }

    void PickColor(Button b)
    {
        using (var dlg = new ColorDialog { Color = b.BackColor, FullOpen = true })
        {
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            b.BackColor = dlg.Color;
            Changed();
        }
    }

    void Save()
    {
        Changed();
        try { work.Save(); }
        catch (Exception ex) { MessageBox.Show(this, L.T("บันทึกค่าไม่สำเร็จ: ", "Could not save settings: ") + ex.Message, Text); return; }
        try { if (autostart.Checked != AutoStart.Enabled) AutoStart.Set(autostart.Checked); }
        catch (Exception ex) { MessageBox.Show(this, L.T("ตั้งค่าเปิดอัตโนมัติไม่สำเร็จ: ", "Could not change auto-start: ") + ex.Message, Text); }
        saved = true;
        onSave(work);
        Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (!saved) onCancel();
        base.OnFormClosed(e);
    }
}

// ---------------------------------------------------------------- badge
// Per-pixel-alpha window (UpdateLayeredWindow): smooth edges, soft shadow, eased fade + scale.
class Badge : Form
{
    #region native
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; public SIZE(int x, int y) { cx = x; cy = y; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint p);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint p);
    const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80,
              WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOPMOST = 0x8;
    #endregion

    const int CW = 320, CH = 260;   // base canvas (room for shadow + scale)
    const int BW = 240, BH = 184;   // base badge

    public Settings S;
    readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer();
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Font bigFont = new Font("Segoe UI Semibold", 46f, FontStyle.Bold, GraphicsUnit.Pixel);
    readonly Font smallFont = new Font("Leelawadee UI", 20f, FontStyle.Regular, GraphicsUnit.Pixel);
    string code = "", name = "";
    int centerX, centerY;
    double t0, fromAlpha, fromScale, curAlpha, curScale = 1;
    bool hiRes;

    public Badge(Settings s)
    {
        S = s;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(CW, CH);
        anim.Interval = 10;
        anim.Tick += Animate;
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
            return cp;
        }
    }

    public void ShowLang(int langId, Screen screen)
    {
        try
        {
            var ci = CultureInfo.GetCultureInfo(langId);
            code = ci.TwoLetterISOLanguageName.ToUpperInvariant();
            var neutral = ci.IsNeutralCulture ? ci : ci.Parent;
            name = neutral.NativeName;
            if (name.Length > 0) name = char.ToUpper(name[0]) + name.Substring(1);
        }
        catch { code = langId.ToString("X4"); name = ""; }

        var wa = screen.WorkingArea;
        centerX = wa.Left + wa.Width / 2;
        centerY = wa.Top + wa.Height / 2;

        // Start from wherever we are now, so repeated switches blend instead of jumping.
        bool wasVisible = Visible && curAlpha > 0.01;
        fromAlpha = wasVisible ? curAlpha : 0;
        fromScale = wasVisible ? Math.Min(curScale, 0.96) : 0.86;
        t0 = clock.Elapsed.TotalMilliseconds;

        if (!hiRes) { timeBeginPeriod(1); hiRes = true; }
        Render(fromAlpha, fromScale);
        if (!Visible) Show();
        anim.Start();
    }

    void Animate(object sender, EventArgs e)
    {
        double inMs = Math.Max(1, S.InMs), holdMs = Math.Max(1, S.HoldMs), outMs = Math.Max(1, S.OutMs);
        double t = clock.Elapsed.TotalMilliseconds - t0;
        double a, s;
        if (t < inMs)
        {
            double p = t / inMs;
            a = Lerp(fromAlpha, 1, EaseOutCubic(p));
            s = Lerp(fromScale, 1, EaseOutBack(p));
        }
        else if (t < inMs + holdMs) { a = 1; s = 1; }
        else if (t < inMs + holdMs + outMs)
        {
            double p = (t - inMs - holdMs) / outMs;
            a = 1 - EaseInOutSine(p);
            s = 1 - 0.06 * EaseInCubic(p);
        }
        else
        {
            anim.Stop();
            curAlpha = 0;
            Hide();
            if (hiRes) { timeEndPeriod(1); hiRes = false; }
            return;
        }
        Render(a, s);
    }

    static double Lerp(double a, double b, double p) { return a + (b - a) * p; }
    static double EaseOutCubic(double p) { return 1 - Math.Pow(1 - p, 3); }
    static double EaseInCubic(double p) { return p * p * p; }
    static double EaseInOutSine(double p) { return -(Math.Cos(Math.PI * p) - 1) / 2; }
    static double EaseOutBack(double p) { const double c1 = 1.4, c3 = c1 + 1; return 1 + c3 * Math.Pow(p - 1, 3) + c1 * Math.Pow(p - 1, 2); }

    void Render(double alpha, double scale)
    {
        curAlpha = alpha; curScale = scale;
        double k = S.SizePct / 100.0;
        int cw = (int)Math.Ceiling(CW * k), ch = (int)Math.Ceiling(CH * k);
        using (var bmp = new Bitmap(cw, ch, PixelFormat.Format32bppPArgb))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.TranslateTransform(cw / 2f, ch / 2f);
                g.ScaleTransform((float)(scale * k), (float)(scale * k));
                g.TranslateTransform(-BW / 2f, -BH / 2f);
                DrawBadge(g);
            }
            Push(bmp, (byte)Math.Max(0, Math.Min(255, alpha * 255)), centerX - cw / 2, centerY - ch / 2);
        }
    }

    static Color Mix(Color c, Color to, double f, int alpha)
    {
        return Color.FromArgb(alpha,
            (int)(c.R + (to.R - c.R) * f), (int)(c.G + (to.G - c.G) * f), (int)(c.B + (to.B - c.B) * f));
    }

    static Color WithAlpha(Color c, int a) { return Color.FromArgb(Settings.Clamp(a, 0, 255), c.R, c.G, c.B); }

    void DrawBadge(Graphics g)
    {
        double op = S.BgOpacity / 100.0;
        int bgA = (int)(255 * op);

        // soft shadow (fades with background opacity)
        for (int i = 14; i >= 1; i--)
        {
            var r = new Rectangle(-i, -i + 6, BW + 2 * i, BH + 2 * i);
            using (var p = RoundRect(r, 30 + i))
            using (var b = new SolidBrush(Color.FromArgb((int)(((5 * (1 - i / 15.0)) + 1) * op), 0, 0, 0)))
                g.FillPath(b, p);
        }

        var box = new Rectangle(0, 0, BW, BH);
        using (var p = RoundRect(box, 30))
        {
            using (var bg = new LinearGradientBrush(box, Mix(S.Bg, Color.White, 0.07, bgA), Mix(S.Bg, Color.Black, 0.12, bgA), 90f))
                g.FillPath(bg, p);
            using (var border = new Pen(WithAlpha(S.Fg, (int)(45 * op) + 10), 1f))
                g.DrawPath(border, p);
        }

        // keyboard icon
        var kb = new Rectangle(BW / 2 - 32, 20, 64, 38);
        using (var pen = new Pen(WithAlpha(S.Fg, 150), 2.5f))
        using (var path = RoundRect(kb, 8)) g.DrawPath(pen, path);
        using (var key = new SolidBrush(WithAlpha(S.Fg, 150)))
        {
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 5; c++)
                    using (var kp = RoundRect(new Rectangle(kb.X + 9 + c * 10, kb.Y + 8 + r * 8, 6, 5), 1)) g.FillPath(key, kp);
            using (var sp = RoundRect(new Rectangle(kb.X + 17, kb.Y + 26, 30, 5), 2)) g.FillPath(key, sp);
        }

        var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using (var b = new SolidBrush(WithAlpha(S.Fg, 255)))
            g.DrawString(code, bigFont, b, new RectangleF(0, 62, BW, 66), center);
        using (var b = new SolidBrush(WithAlpha(S.Fg, 190)))
            g.DrawString(name, smallFont, b, new RectangleF(0, 128, BW, 36), center);
    }

    void Push(Bitmap bmp, byte alpha, int left, int top)
    {
        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
        IntPtr old = SelectObject(memDc, hBmp);
        try
        {
            var size = new SIZE(bmp.Width, bmp.Height);
            var src = new POINT(0, 0);
            var dst = new POINT(left, top);
            var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
        }
        finally
        {
            SelectObject(memDc, old);
            DeleteObject(hBmp);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    static GraphicsPath RoundRect(Rectangle r, int radius)
    {
        int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
