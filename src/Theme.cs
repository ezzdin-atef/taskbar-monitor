using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace TaskbarMonitor
{
    /// <summary>Windows 11 colors, fonts and shared drawing helpers.</summary>
    internal sealed class Theme
    {
        private const float HighUsage = 90f;

        public bool IsDark;
        public Color Text, Dim, Back, Card, CardBorder, Track, Hover, ControlFill, ControlBorder, High, Cpu, Ram;
        public Color Accent, OnAccent;

        /// <summary>Read once and refreshed on theme changes, not on every update.</summary>
        public static Theme Current = Load();

        public static Theme Load()
        {
            object light = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "SystemUsesLightTheme", 0);
            return Create(!1.Equals(light));
        }

        public static Theme Create(bool dark)
        {
            Theme t = dark
                ? new Theme
                {
                    IsDark = true,
                    Text = Color.White,
                    Dim = Color.FromArgb(200, 200, 200),
                    Back = Color.FromArgb(32, 32, 32),
                    Card = Color.FromArgb(43, 43, 43),
                    CardBorder = Color.FromArgb(29, 29, 29),
                    Track = Color.FromArgb(40, 255, 255, 255),
                    Hover = Color.FromArgb(24, 255, 255, 255),
                    ControlFill = Color.FromArgb(55, 55, 55),
                    ControlBorder = Color.FromArgb(154, 154, 154),
                    High = Color.FromArgb(255, 120, 105),
                    Cpu = Color.FromArgb(96, 205, 255),
                    Ram = Color.FromArgb(199, 155, 242)
                }
                : new Theme
                {
                    Text = Color.FromArgb(27, 27, 27),
                    Dim = Color.FromArgb(93, 93, 93),
                    Back = Color.FromArgb(243, 243, 243),
                    Card = Color.FromArgb(251, 251, 251),
                    CardBorder = Color.FromArgb(229, 229, 229),
                    Track = Color.FromArgb(28, 0, 0, 0),
                    Hover = Color.FromArgb(120, 255, 255, 255),
                    ControlFill = Color.FromArgb(237, 237, 237),
                    ControlBorder = Color.FromArgb(134, 134, 134),
                    High = Color.FromArgb(196, 43, 28),
                    Cpu = Color.FromArgb(0, 103, 192),
                    Ram = Color.FromArgb(138, 63, 199)
                };
            t.Accent = ReadAccent(dark) ?? t.Cpu;
            t.OnAccent = dark ? Color.Black : Color.White;
            return t;
        }

        /// <summary>Windows uses a darker accent shade on light surfaces and a lighter one on dark.</summary>
        private static Color? ReadAccent(bool dark)
        {
            var palette = Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent",
                "AccentPalette", null) as byte[];
            if (palette == null || palette.Length < 32) return null;
            int i = (dark ? 1 : 4) * 4;
            return Color.FromArgb(palette[i], palette[i + 1], palette[i + 2]);
        }

        public Color ForUsage(Color normal, float percent)
        {
            return percent >= HighUsage ? High : normal;
        }

        public static string FormatPercent(float percent)
        {
            return Math.Round(percent).ToString("0") + "%";
        }

        /// <summary>Area graph on a fixed 0-100 scale; the newest sample is at the right edge.</summary>
        public static void DrawGraph(Graphics g, RectangleF area, List<float> history, Color color, float lineWidth)
        {
            if (history.Count < 2) return;

            float step = area.Width / (Sampler.HistoryLength - 1);
            var fill = new PointF[history.Count + 2];
            for (int i = 0; i < history.Count; i++)
            {
                fill[i] = new PointF(
                    area.Right - (history.Count - 1 - i) * step,
                    area.Bottom - area.Height * history[i] / 100f);
            }
            fill[history.Count] = new PointF(area.Right, area.Bottom);
            fill[history.Count + 1] = new PointF(fill[0].X, area.Bottom);

            // The brush is slightly larger than the area so the gradient does not wrap at the edge.
            RectangleF gradient = RectangleF.Inflate(area, 1, 1);
            using (var brush = new LinearGradientBrush(gradient, Color.FromArgb(110, color), Color.FromArgb(20, color), 90f))
                g.FillPolygon(brush, fill);

            var line = new PointF[history.Count];
            Array.Copy(fill, line, line.Length);
            using (var pen = new Pen(color, lineWidth) { LineJoin = LineJoin.Round })
                g.DrawLines(pen, line);
        }

        public static void FillRound(Graphics g, Color color, RectangleF r, float radius)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (GraphicsPath path = RoundedRect(r, radius))
            using (var brush = new SolidBrush(color))
                g.FillPath(brush, path);
        }

        public static void StrokeRound(Graphics g, Color color, RectangleF r, float radius, float width)
        {
            using (GraphicsPath path = RoundedRect(r, radius))
            using (var pen = new Pen(color, width))
                g.DrawPath(pen, path);
        }

        private static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>Windows 11 fonts with Windows 10 fallbacks, cached because creating fonts is costly.</summary>
    internal static class Fonts
    {
        private static readonly string TextFamily = Pick("Segoe UI Variable Text", "Segoe UI");
        private static readonly string StrongFamily = Pick("Segoe UI Variable Text Semibold", "Segoe UI Semibold");
        private static readonly string IconFamily = Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");
        private static readonly Dictionary<string, Font> Cache = new Dictionary<string, Font>();

        public static Font Text(float pixels) { return Get(TextFamily, pixels); }
        public static Font Strong(float pixels) { return Get(StrongFamily, pixels); }
        public static Font Icon(float pixels) { return Get(IconFamily, pixels); }

        private static Font Get(string family, float pixels)
        {
            string key = family + pixels;
            Font font;
            if (!Cache.TryGetValue(key, out font))
            {
                font = new Font(family, pixels, FontStyle.Regular, GraphicsUnit.Pixel);
                Cache[key] = font;
            }
            return font;
        }

        private static string Pick(string preferred, string fallback)
        {
            // GDI+ silently substitutes another font when the requested one is missing.
            using (var font = new Font(preferred, 12))
                return font.Name == preferred ? preferred : fallback;
        }
    }
}
