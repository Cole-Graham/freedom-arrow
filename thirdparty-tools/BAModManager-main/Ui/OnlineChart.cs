using System.Drawing.Drawing2D;
using BAModManager.Core;
using static BAModManager.Core.Loc;

namespace BAModManager.Ui;

/// <summary>
/// 1.1.18 (Osama 23 Nov 2026, "add the players in game graph to the launcher", "above the battlefield report area"): the front
/// page's Players in game chart (players with the mod running per 30 minutes, from the game logs), last 7 days: area under a red
/// line, 0 / half / max on the left, one label per day at local midnight. Drawn by FaBanner on a dark glass box in the empty
/// part of the header art, the same box style as the launcher-version tag. No data = nothing drawn.
/// </summary>
internal static class OnlineChart
{
    public static void Draw(Graphics g, RectangleF box, IReadOnlyList<LauncherNews.OnlinePoint> p, float u, IReadOnlyList<LauncherNews.Patching>? gaps = null)
    {
        // Osama 1 Dec 2026, as on the website: inside a patching window the data is left out and the window is shaded with dotted edges
        // and labelled PATCHING; an open window runs past the newest point (its ChartEnd), so the axis ends there instead.
        gaps ??= Array.Empty<LauncherNews.Patching>();
        // Osama 23 Nov 2026: "graph should be set to last 7 days": the axis is always exactly the 7 days up to the newest point.
        if (p.Count > 0) { var from = p[^1].Time.AddDays(-7); p = p.Where(q => q.Time >= from).ToList(); }
        if (p.Count < 2 || box.Width < 120 * u || box.Height < 60 * u) return;
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Theme.RoundRect(box, 4 * u))
        using (var fill = new SolidBrush(Color.FromArgb(170, 8, 9, 11)))
        using (var edge = new Pen(Color.FromArgb(40, 255, 255, 255)))
        {
            g.FillPath(fill, path);
            g.DrawPath(edge, path);
        }
        var f = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        using var label = Theme.Head(9.5f, semi: true);
        using var small = Theme.Ui(8.25f);
        float pad = 12 * u;
        TextRenderer.DrawText(g, T("PLAYERS IN GAME · LAST 7 DAYS"), label, Rectangle.Round(new RectangleF(box.X + pad, box.Y + 8 * u, box.Width - 2 * pad, 18 * u)), Theme.TextMuted, f);
        int max = Math.Max(4, p.Max(x => x.Players));
        float left = box.X + 36 * u, top = box.Y + 34 * u, bottom = box.Bottom - 22 * u, right = box.Right - pad;
        long t1 = p[^1].Time.ToUnixTimeSeconds();
        foreach (var gp in gaps) if (gp.ChartEnd.ToUnixTimeSeconds() > t1 && gp.Start.ToUnixTimeSeconds() <= t1) t1 = gp.ChartEnd.ToUnixTimeSeconds();
        long t0 = t1 - 7 * 86400;
        float X(DateTimeOffset t) => left + (right - left) * (float)(t.ToUnixTimeSeconds() - t0) / (t1 - t0);
        float Y(int n) => bottom - (bottom - top) * (float)n / max;
        using (var grid = new Pen(Color.FromArgb(45, 255, 255, 255)))
        {
            foreach (var v in new[] { 0, max / 2, max })
            {
                g.DrawLine(grid, left, Y(v), right, Y(v));
                TextRenderer.DrawText(g, v.ToString(), small, Rectangle.Round(new RectangleF(box.X, Y(v) - 7 * u, left - box.X - 6 * u, 14 * u)), Theme.TextMuted, f | TextFormatFlags.Right);
            }
            // one label per day, or every other day when the box is too narrow for them (1.1.18 header, roadmap beside it)
            float perDay = (right - left) / 7f, need = (Loc.IsChinese ? 62 : 50) * u;
            int every = perDay >= need ? 1 : 2, n = 0;
            for (var d = DateTimeOffset.FromUnixTimeSeconds(t0).ToLocalTime().Date.AddDays(1); d <= DateTimeOffset.FromUnixTimeSeconds(t1).ToLocalTime().DateTime; d = d.AddDays(1), n++)
            {
                var x = X(new DateTimeOffset(d));
                g.DrawLine(grid, x, top, x, bottom);
                if (n % every != 0) continue;
                var txt = Loc.IsChinese ? $"{d.Month}月{d.Day}日" : d.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture);
                TextRenderer.DrawText(g, txt, small, Rectangle.Round(new RectangleF(x - 32 * u, bottom + 4 * u, 64 * u, 14 * u)), Theme.TextMuted, f | TextFormatFlags.HorizontalCenter);
            }
        }
        bool InGap(DateTimeOffset t) => gaps.Any(gp => t >= gp.Start && t <= gp.ChartEnd);
        var runs = new List<List<PointF>> { new() };
        foreach (var q in p.Where(q => q.Time.ToUnixTimeSeconds() >= t0))
            if (InGap(q.Time)) { if (runs[^1].Count > 0) runs.Add(new()); }
            else runs[^1].Add(new PointF(X(q.Time), Y(q.Players)));
        using (var wash = new SolidBrush(Color.FromArgb(70, Theme.Accent)))
        using (var line = new Pen(Theme.Accent, Math.Max(1.5f, 2 * u)))
            foreach (var pts in runs.Where(r => r.Count >= 2))
            {
                var area = new List<PointF>(pts) { new(pts[^1].X, bottom), new(pts[0].X, bottom) };
                g.FillPolygon(wash, area.ToArray());
                g.DrawLines(line, pts.ToArray());
            }
        foreach (var gp in gaps.Where(gp => gp.ChartEnd.ToUnixTimeSeconds() > t0))
        {
            float a = Math.Max(left, X(gp.Start)), b = Math.Min(right, X(gp.ChartEnd));
            if (b <= a) continue;
            using (var shade = new SolidBrush(Color.FromArgb(14, 255, 255, 255))) g.FillRectangle(shade, a, top, b - a, bottom - top);
            using var dot = new Pen(Theme.TextMuted, Math.Max(1f, u)) { DashStyle = DashStyle.Dash };
            g.DrawLine(dot, a, top, a, bottom);
            if (gp.End != null) g.DrawLine(dot, b, top, b, bottom);
            g.DrawLine(dot, a, bottom, b, bottom);
            var txt = T("PATCHING");
            var sz = TextRenderer.MeasureText(txt, small);
            var at = b - a >= sz.Width + 8 * u ? new RectangleF((a + b - sz.Width) / 2, top + 2 * u, sz.Width, 14 * u)
                                               : new RectangleF(a - sz.Width - 4 * u, top + 2 * u, sz.Width, 14 * u);
            TextRenderer.DrawText(g, txt, small, Rectangle.Round(at), Theme.Text, f);
        }
        g.SmoothingMode = old;
    }
}
