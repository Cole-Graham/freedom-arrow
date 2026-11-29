using System.Runtime.InteropServices;
using BAModManager.Core;
using static BAModManager.Core.Loc;

namespace BAModManager.Ui;

/// <summary>
/// 1.1.15 (Osama 22 Nov 2026, "can we add a news section on the launcher? like the battle stats and patch notes?"):
/// the right-hand column of the Freedom Arrow launcher. Battlefield report numbers from freedomarrow.app and the short
/// release announcements (中文 when the launcher is in Chinese), with a link to the full notes on the site. See LauncherNews.
/// </summary>
internal sealed class NewsPanel : Panel
{
    private readonly StatTiles _tiles = new() { Dock = DockStyle.Top, Height = 68 };
    /// <summary>Osama 23 Nov 2026: "add the players in game graph to the launcher", then "player graph can be fit above the patch notes
    /// section, like share a space": the 7-day chart heads the PATCH NOTES column.</summary>
    private readonly ChartBox _chart = new() { Dock = DockStyle.Top, Height = 132 };
    /// <summary>The roadmap picture (downloaded once, cached) for the header (FaBanner), with the page a click opens.</summary>
    public event Action<Image?, string>? RoadmapLoaded;
    private readonly RichTextBox _notes;
    private readonly Button _more;
    private string _link = LauncherNews.Site;
    // NEW FEATURES next to PATCH NOTES (Osama 22 Nov 2026: "add the gif with changing the paint scheme in the launcher under a
    // new feature category", then "we have so much space we should be able to fit the patch notes and features")
    private readonly TableLayoutPanel _cols;
    private readonly Panel _feature;
    private readonly Label _featureTitle, _featureText;
    private readonly PictureBox _featureImage;
    private MemoryStream? _imageData;   // an animated GIF needs its stream for as long as it plays
    // Feature slider (Osama 29 Nov 2026 04:4x: "for the new features section of our launcher we should have a slider with various
    // slides"): every entry of launcher-features.json is a slide, newest first; ◀ ▶ and the dots change slide, and it moves on by
    // itself every 8 s unless the pointer is over the column. One slide = no controls, as before.
    private readonly Panel _slideNav;
    private readonly Dots _dots;
    private IReadOnlyList<LauncherNews.Feature> _features = Array.Empty<LauncherNews.Feature>();
    private int _slide, _showing;   // _showing: only the newest request may set the picture
    private readonly Dictionary<string, byte[]> _slideImages = new();
    private readonly System.Windows.Forms.Timer _slideTimer = new() { Interval = 8000 };

    public NewsPanel()
    {
        BackColor = Theme.Panel;
        Padding = new Padding(24, 18, 24, 16);
        _notes = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Panel,
            ForeColor = Theme.Text,
            DetectUrls = false,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            Font = Body(),
            TabStop = false,
            Cursor = Cursors.Default,
            ShortcutsEnabled = false,
        };
        // Windows 10/11 dark scroll bar, like the rest of the launcher (ignored where the theme doesn't exist)
        _notes.HandleCreated += (_, _) => { try { SetWindowTheme(_notes.Handle, "DarkMode_Explorer", null); } catch (Exception) { } };
        _more = Theme.MakeButton(T("Full notes →"), ButtonKind.Ghost);
        _more.Dock = DockStyle.Right;   // beside the PATCH NOTES heading, so the notes get the height
        _more.AutoSize = true;
        _more.Click += (_, _) => LauncherNews.Open(_link);

        _featureTitle = new Label { Dock = DockStyle.Top, Height = 28, Font = Theme.Head(15f), ForeColor = Theme.Text, BackColor = Theme.Panel, UseMnemonic = false };
        _featureText = new Label { Dock = DockStyle.Top, Height = 48, ForeColor = Theme.TextMuted, BackColor = Theme.Panel, UseMnemonic = false };
        // full column width, its own height: the picture sits right under the text
        _featureImage = new PictureBox { Dock = DockStyle.Top, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Panel, Cursor = Cursors.Hand, Height = 0 };
        _featureImage.Resize += (_, _) => FitImage();
        _featureImage.Click += (_, _) => LauncherNews.Open(LauncherNews.Site);
        _feature = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(0, 0, 14, 0) };
        var prev = Theme.MakeButton("◀", ButtonKind.Ghost);
        prev.Dock = DockStyle.Left; prev.Width = 44;
        prev.Click += (_, _) => Step(-1);
        var next = Theme.MakeButton("▶", ButtonKind.Ghost);
        next.Dock = DockStyle.Right; next.Width = 44;
        next.Click += (_, _) => Step(1);
        _dots = new Dots { Dock = DockStyle.Fill };
        _dots.Picked += i => { _slideTimer.Stop(); _slideTimer.Start(); _ = ShowSlide(i); };
        _slideNav = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Theme.Panel, Visible = false };
        _slideNav.Controls.Add(_dots);
        _slideNav.Controls.Add(prev);
        _slideNav.Controls.Add(next);
        _slideTimer.Tick += (_, _) =>
        {
            if (!_feature.ClientRectangle.Contains(_feature.PointToClient(Cursor.Position))) Step(1, restart: false);
        };
        _feature.Controls.Add(_slideNav);
        _feature.Controls.Add(Gap(8));
        _feature.Controls.Add(_featureImage);
        _feature.Controls.Add(Gap(4));
        _feature.Controls.Add(_featureText);
        _feature.Controls.Add(_featureTitle);
        _feature.Controls.Add(Title(T("NEW FEATURES")));
        var notes = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(14, 0, 0, 0) };
        var notesHead = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Theme.Panel };
        var notesTitle = Title(T("PATCH NOTES"));
        notesTitle.Dock = DockStyle.Fill;
        notesHead.Controls.Add(notesTitle);
        notesHead.Controls.Add(_more);
        notes.Controls.Add(_notes);
        notes.Controls.Add(notesHead);
        notes.Controls.Add(Gap(10));
        notes.Controls.Add(_chart);
        _cols = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Panel, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, Padding = Padding.Empty };
        _cols.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));   // the features column opens when a feature arrives
        _cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _cols.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _cols.Controls.Add(_feature, 0, 0);
        _cols.Controls.Add(notes, 1, 0);

        // Docked top controls are added bottom-up
        Controls.Add(_cols);
        Controls.Add(Gap(12));
        Controls.Add(_tiles);
        Controls.Add(Title(T("BATTLEFIELD REPORT")));
        ShowText(T("Loading news…"));
        _refresh.Tick += async (_, _) => await RefreshAsync();
        Disposed += (_, _) => { _refresh.Dispose(); _slideTimer.Dispose(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        // the site's card edge on the left, against the launcher column
        using var edge = new SolidBrush(Theme.Border);
        e.Graphics.FillRectangle(edge, 0, 0, Math.Max(1, LogicalToDeviceUnits(1)), Height);
    }

    public async Task LoadAsync()
    {
        _refresh.Start();
        var news = await LauncherNews.LoadAsync();
        if (IsDisposed) return;
        if (news == null) { ShowText(T("News is unavailable right now. It doesn't affect PLAY.")); return; }
        _loaded = true;
        _tiles.Set(news.Stats);
        _chart.Set(news.Online);
        await ShowRoadmap(news.Roadmap);
        if (news.Notes.Count > 0) _link = news.Notes[0].Link;
        Render(news.Notes);
        await SetFeatures(news.Features);
    }

    // Osama 23 Nov 2026: "the launcher's online now never updates, this should poll information every 5 minutes".
    // Every 5 minutes the battlefield numbers are read again (the site writes news.json every 5 minutes); the notes stay as they are,
    // so the reader's scroll position is kept. If the first read failed, the whole news is tried again.
    private readonly System.Windows.Forms.Timer _refresh = new() { Interval = 5 * 60 * 1000 };
    private bool _loaded;

    private async Task RefreshAsync()
    {
        if (!_loaded) { await LoadAsync(); return; }
        var news = await LauncherNews.LoadAsync();
        if (news != null && !IsDisposed) { _tiles.Set(news.Stats); _chart.Set(news.Online); await ShowRoadmap(news.Roadmap); await SetFeatures(news.Features); }
    }

    private string _roadmapImage = "";
    private MemoryStream? _roadmapData;

    /// <summary>Loads the roadmap picture when its address changes (a new ?v= is a new picture) and hands it to the header.</summary>
    private async Task ShowRoadmap(LauncherNews.Roadmap? r)
    {
        if (r == null || r.Image == _roadmapImage) return;
        var bytes = await LauncherNews.LoadImageAsync(r.Image);
        if (bytes == null || IsDisposed) return;
        try
        {
            _roadmapData = new MemoryStream(bytes);
            var img = Image.FromStream(_roadmapData);
            _roadmapImage = r.Image;
            RoadmapLoaded?.Invoke(img, r.Url);
        }
        catch (Exception) { _roadmapData = null; }
    }

    /// <summary>The players-in-game chart (OnlineChart) as a docked block of the PATCH NOTES column.</summary>
    private sealed class ChartBox : Control
    {
        private IReadOnlyList<LauncherNews.OnlinePoint> _p = Array.Empty<LauncherNews.OnlinePoint>();

        public ChartBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
        }

        public void Set(IReadOnlyList<LauncherNews.OnlinePoint> p) { _p = p; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            OnlineChart.Draw(e.Graphics, new RectangleF(0, 0, Width - 1, Height - 1), _p, DeviceDpi / 96f);
        }
    }

    /// <summary>A new list of slides (first load, or the 5-minute refresh when launcher-features.json changed): starts at the newest.</summary>
    private async Task SetFeatures(IReadOnlyList<LauncherNews.Feature> features)
    {
        if (features.SequenceEqual(_features)) return;
        _features = features;
        if (features.Count == 0) return;
        _cols.ColumnStyles[0] = new ColumnStyle(SizeType.Percent, 50);
        _cols.ColumnStyles[1] = new ColumnStyle(SizeType.Percent, 50);
        _slideNav.Visible = features.Count > 1;
        _dots.Count = features.Count;
        _slideTimer.Stop();
        if (features.Count > 1) _slideTimer.Start();
        await ShowSlide(0);
    }

    private void Step(int by, bool restart = true)
    {
        if (_features.Count < 2) return;
        if (restart) { _slideTimer.Stop(); _slideTimer.Start(); }   // a click gives the reader a full 8 s
        _ = ShowSlide((_slide + by + _features.Count) % _features.Count);
    }

    /// <summary>One slide: title, a line of text and its (animated) picture. Pictures are downloaded once and kept.</summary>
    private async Task ShowSlide(int i)
    {
        if (i < 0 || i >= _features.Count) return;
        var f = _features[i];
        _slide = i;
        var mine = ++_showing;
        _dots.Current = i;
        _featureTitle.Text = Loc.IsChinese && f.TitleZh.Length > 0 ? f.TitleZh : f.Title;
        _featureText.Text = Loc.IsChinese && f.TextZh.Length > 0 ? f.TextZh : f.Text;
        byte[]? bytes = null;
        if (f.Image.Length > 0 && !_slideImages.TryGetValue(f.Image, out bytes))
        {
            bytes = await LauncherNews.LoadImageAsync(f.Image);
            if (bytes != null) _slideImages[f.Image] = bytes;
        }
        if (IsDisposed || mine != _showing) return;   // the reader moved on while it downloaded
        var old = _featureImage.Image;
        var oldData = _imageData;
        _featureImage.Image = null;
        _imageData = null;
        if (bytes != null)
        {
            try
            {
                _imageData = new MemoryStream(bytes);
                _featureImage.Image = Image.FromStream(_imageData);   // PictureBox plays an animated GIF by itself
            }
            catch (Exception) { _imageData = null; }
        }
        old?.Dispose();
        oldData?.Dispose();
        if (_featureImage.Image == null) _featureImage.Height = 0;
        FitImage();
    }

    /// <summary>The slider's position: one dot per slide, the current one in the accent colour; a click on a dot opens that slide.</summary>
    private sealed class Dots : Control
    {
        private int _count, _current;
        public event Action<int>? Picked;
        public int Count { get => _count; set { _count = value; Invalidate(); } }
        public int Current { get => _current; set { _current = value; Invalidate(); } }

        public Dots()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            Cursor = Cursors.Hand;
        }

        private (float x0, float step, float d) Geometry()
        {
            float s = DeviceDpi / 96f, d = 9 * s, step = 18 * s;
            return ((Width - (_count - 1) * step) / 2f, step, d);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var (x0, step, d) = Geometry();
            using var on = new SolidBrush(Theme.Accent);
            using var off = new SolidBrush(Theme.Border);
            for (int i = 0; i < _count; i++)
                e.Graphics.FillEllipse(i == _current ? on : off, x0 + i * step - d / 2, Height / 2f - d / 2, d, d);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var (x0, step, _) = Geometry();
            int i = (int)Math.Round((e.X - x0) / step);
            if (i >= 0 && i < _count && Math.Abs(e.X - (x0 + i * step)) <= step / 2) Picked?.Invoke(i);
        }
    }

    private void FitImage()
    {
        if (_featureImage.Image is not Image img || img.Width == 0) return;
        var h = _featureImage.Width * img.Height / img.Width;
        if (_featureImage.Height != h) _featureImage.Height = h;
    }

    private void ShowText(string text)
    {
        _notes.Clear();
        Append(text, Body(), Theme.TextMuted);
    }

    private void Render(IReadOnlyList<LauncherNews.Note> notes)
    {
        _notes.SuspendLayout();
        _notes.Clear();
        bool first = true;
        foreach (var n in notes)
        {
            var text = Loc.IsChinese && n.Chinese.Length > 0 ? n.Chinese : n.English;
            if (!first) Append("\n\n", Body(), Theme.Text);
            first = false;
            Append("Freedom Arrow " + n.Version, VersionFont, Theme.Text);
            if (n.Date.Length > 0) Append("   " + Date(n.Date), DateFont, Theme.TextMuted);
            Append("\n", Body(), Theme.Text);
            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                var line = raw.TrimEnd();
                if (line.Length == 0 || line.Trim() == "---") continue;
                if (line.StartsWith("#"))
                {
                    Append("\n" + Heading(line) + "\n", SectionFont, Theme.Accent);
                    continue;
                }
                int indent = line.Length - line.TrimStart().Length;
                var body = line.TrimStart();
                string lead = "";
                if (body.StartsWith("- ") || body.StartsWith("* "))
                {
                    body = body[2..];
                    lead = indent >= 2 ? "      ◦  " : "•  ";
                }
                Append(lead, Body(), indent >= 2 ? Theme.TextMuted : Theme.Accent);
                Inline(body, indent >= 2 ? Theme.TextMuted : Theme.Text);
                Append("\n", Body(), Theme.Text);
            }
        }
        _notes.SelectionStart = 0;
        _notes.ScrollToCaret();
        _notes.ResumeLayout();
    }

    /// <summary>**bold** runs; every other character is shown as it is.</summary>
    private void Inline(string text, Color color)
    {
        var parts = text.Split("**");
        for (int i = 0; i < parts.Length; i++)
            if (parts[i].Length > 0) Append(parts[i], i % 2 == 1 ? BoldFont : Body(), i % 2 == 1 ? Theme.Text : color);
    }

    /// <summary>"## ⚔️ Combat" -> "Combat": the emoji in front of a heading don't render in every Windows font.</summary>
    private static string Heading(string line)
    {
        var t = line.TrimStart('#', ' ');
        int i = 0;
        while (i < t.Length && !char.IsLetterOrDigit(t[i])) i++;
        return i < t.Length ? t[i..] : t;
    }

    /// <summary>"21 November 2026" -> "2026 年 11 月 21 日" in Chinese.</summary>
    private static string Date(string date) =>
        Loc.IsChinese && DateTime.TryParseExact(date, "d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
            ? $"{d.Year} 年 {d.Month} 月 {d.Day} 日" : date;

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

    private void Append(string text, Font font, Color color)
    {
        _notes.SelectionStart = _notes.TextLength;
        _notes.SelectionLength = 0;
        _notes.SelectionFont = font;
        _notes.SelectionColor = color;
        _notes.AppendText(text);
    }

    // One set of fonts for the whole text (the RichTextBox copies them into its runs)
    private static readonly Font BodyFont = Theme.Ui(9.75f), BoldFont = Theme.Semibold(9.75f), DateFont = Theme.Ui(9f),
        VersionFont = Theme.Head(17f), SectionFont = Theme.Head(12.5f, semi: true);

    private static Font Body() => BodyFont;

    private static Control Gap(int h, DockStyle dock = DockStyle.Top) => new Panel { Dock = dock, Height = h, BackColor = Theme.Panel };

    private static Control Title(string text) => new Label
    {
        Text = text,
        Dock = DockStyle.Top,
        Height = 30,
        Font = Theme.Head(13f),
        ForeColor = Theme.Text,
        BackColor = Theme.Panel,
        TextAlign = ContentAlignment.TopLeft,
        UseMnemonic = false,
    };

    /// <summary>4 tiles in a row, like the front page's Battlefield report.</summary>
    private sealed class StatTiles : Control
    {
        private LauncherNews.Stats? _s;

        public StatTiles()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
        }

        public void Set(LauncherNews.Stats s) { _s = s; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            var items = new (string Label, int? Value, string Sub)[]
            {
                (T("ONLINE NOW"), _s?.Online, T("in the mod lobby")),
                (T("PEAK, ALL TIME"), _s?.PeakAllTime, T("players in game")),
                (T("PLAYERS"), _s?.Players, T("all time")),
                (T("MATCHES"), _s?.Matches, T("all time")),
            };
            int gap = LogicalToDeviceUnits(8);
            int w = (Width - 3 * gap) / 4, h = Height;   // one row of 4
            using var label = Theme.Head(9.5f, semi: true);
            using var value = Theme.Head(19f);
            using var sub = Theme.Ui(8.25f);
            for (int i = 0; i < items.Length; i++)
            {
                var r = new Rectangle(i * (w + gap), 0, w, h);
                using (var fill = new SolidBrush(Theme.Surface)) g.FillRectangle(fill, r);
                using (var edge = new Pen(Theme.Border)) g.DrawRectangle(edge, r.X, r.Y, r.Width - 1, r.Height - 1);
                using (var strip = new SolidBrush(i == 0 ? Theme.Accent : Theme.Border))
                    g.FillRectangle(strip, r.X, r.Y, r.Width, Math.Max(2, LogicalToDeviceUnits(2)));
                int pad = LogicalToDeviceUnits(10);
                var f = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, items[i].Label, label, new Rectangle(r.X + pad, r.Y + LogicalToDeviceUnits(8), r.Width - 2 * pad, LogicalToDeviceUnits(16)), Theme.TextMuted, f);
                TextRenderer.DrawText(g, items[i].Value?.ToString("N0") ?? "—", value, new Rectangle(r.X + pad, r.Y + LogicalToDeviceUnits(21), r.Width - 2 * pad, LogicalToDeviceUnits(28)), Theme.Text, f);
                TextRenderer.DrawText(g, items[i].Sub, sub, new Rectangle(r.X + pad, r.Bottom - LogicalToDeviceUnits(18), r.Width - 2 * pad, LogicalToDeviceUnits(15)), Theme.TextMuted, f);
            }
        }
    }
}
