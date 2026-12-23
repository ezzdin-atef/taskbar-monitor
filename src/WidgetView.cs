using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace TaskbarMonitor
{
    /// <summary>What the widget looks like in each layout. Sizes are 96-DPI pixels times scale.</summary>
    internal static class WidgetView
    {
        private const float Padding = 8;
        private const float FullBlock = 78, FullGap = 12;
        private const float CompactWidth = 62, CompactRow = 16;
        private const float MiniBlock = 12, MiniGap = 6;

        private static readonly StringFormat Near = CreateFormat(StringAlignment.Near);
        private static readonly StringFormat Center = CreateFormat(StringAlignment.Center);
        private static readonly StringFormat Far = CreateFormat(StringAlignment.Far);

        public static float Width(Settings settings)
        {
            int count = (settings.ShowCpu ? 1 : 0) + (settings.ShowRam ? 1 : 0);
            switch (settings.Layout)
            {
                case WidgetLayout.Compact: return CompactWidth + 2 * Padding;
                case WidgetLayout.Mini: return count * MiniBlock + (count - 1) * MiniGap + 2 * Padding;
                default: return count * FullBlock + (count - 1) * FullGap + 2 * Padding;
            }
        }

        /// <summary>
        /// Identifies what would be drawn, so an unchanged widget is not redrawn.
        /// Null means always redraw: the graphs in the full layout move on every sample.
        /// </summary>
        public static string ContentKey(Settings settings, Sampler sampler)
        {
            if (settings.Layout == WidgetLayout.Full) return null;
            return settings.Layout
                + (settings.ShowCpu ? Theme.FormatPercent(sampler.Cpu) : "-")
                + (settings.ShowRam ? Theme.FormatPercent(sampler.Ram) : "-");
        }

        public static void Draw(Graphics g, Theme theme, Settings settings, Sampler sampler,
            int width, int height, float scale, bool hovered)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // ClearType needs an opaque background; this surface is transparent.
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            // Fully transparent pixels let clicks through, so keep the background barely opaque.
            g.Clear(Color.FromArgb(1, 0, 0, 0));
            if (hovered)
                Theme.FillRound(g, theme.Hover, new RectangleF(0, 4 * scale, width - 1, height - 8 * scale), 4 * scale);

            int index = 0;
            int count = (settings.ShowCpu ? 1 : 0) + (settings.ShowRam ? 1 : 0);
            if (settings.ShowCpu)
                DrawMetric(g, theme, settings.Layout, index++, count, height, scale, "CPU", sampler.Cpu, sampler.CpuHistory, theme.Cpu);
            if (settings.ShowRam)
                DrawMetric(g, theme, settings.Layout, index, count, height, scale, "RAM", sampler.Ram, sampler.RamHistory, theme.Ram);
        }

        private static void DrawMetric(Graphics g, Theme theme, WidgetLayout layout, int index, int count,
            int height, float scale, string label, float value, List<float> history, Color color)
        {
            color = theme.ForUsage(color, value);
            float left = Padding * scale;
            float middle = height / 2f;

            if (layout == WidgetLayout.Compact)
            {
                float rowHeight = CompactRow * scale;
                float top = middle - count * rowHeight / 2 + index * rowHeight;
                DrawText(g, theme, new RectangleF(left, top, CompactWidth * scale, rowHeight), scale, label, value);
            }
            else if (layout == WidgetLayout.Mini)
            {
                float x = left + index * (MiniBlock + MiniGap) * scale;
                float barWidth = 6 * scale, barHeight = 20 * scale;
                var track = new RectangleF(x + (MiniBlock * scale - barWidth) / 2, middle - 16 * scale, barWidth, barHeight);
                Theme.FillRound(g, theme.Track, track, barWidth / 2);
                float filled = Math.Max(barWidth, barHeight * value / 100f);
                Theme.FillRound(g, color, new RectangleF(track.X, track.Bottom - filled, barWidth, filled), barWidth / 2);
                using (var brush = new SolidBrush(theme.Dim))
                    g.DrawString(label.Substring(0, 1), Fonts.Text(10 * scale), brush,
                        new RectangleF(x, middle + 5 * scale, MiniBlock * scale, 13 * scale), Center);
            }
            else
            {
                float x = left + index * (FullBlock + FullGap) * scale;
                float top = middle - 17 * scale;
                DrawText(g, theme, new RectangleF(x, top, FullBlock * scale, 16 * scale), scale, label, value);
                Theme.DrawGraph(g, new RectangleF(x, top + 19 * scale, FullBlock * scale, 14 * scale), history, color, 1.3f * scale);
            }
        }

        private static void DrawText(Graphics g, Theme theme, RectangleF area, float scale, string label, float value)
        {
            using (var brush = new SolidBrush(theme.Dim))
                g.DrawString(label, Fonts.Text(12 * scale), brush, area, Near);
            using (var brush = new SolidBrush(theme.ForUsage(theme.Text, value)))
                g.DrawString(Theme.FormatPercent(value), Fonts.Strong(12 * scale), brush, area, Far);
        }

        private static StringFormat CreateFormat(StringAlignment alignment)
        {
            return new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = alignment,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip
            };
        }
    }
}
