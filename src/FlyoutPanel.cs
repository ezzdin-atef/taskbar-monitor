using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace TaskbarMonitor
{
    /// <summary>
    /// The panel above the widget, with a performance page and a settings page.
    /// Everything is painted in 96-DPI pixels and scaled; each paint records its clickable areas.
    /// </summary>
    internal sealed class FlyoutPanel : Form
    {
        private const float PanelWidth = 328, Margin12 = 12, HeaderHeight = 52, CardWidth = PanelWidth - 2 * Margin12;
        private const float GraphHeight = 48, CoreRow = 28, SettingRow = 48;
        private const int CoreColumns = 4;
        private const string IconSettings = "\uE713", IconBack = "\uE72B", IconTaskManager = "\uE9D9";

        private sealed class Hit
        {
            public RectangleF Area;
            public Action Click;
        }

        private readonly Sampler sampler;
        private readonly Settings settings;
        private readonly Action openTaskManager;
        private readonly Rectangle anchor;
        private readonly float scale;
        private readonly List<Hit> hits = new List<Hit>();
        private readonly StringFormat near = Format(StringAlignment.Near);
        private readonly StringFormat center = Format(StringAlignment.Center);
        private readonly StringFormat far = Format(StringAlignment.Far);
        private bool showSettings, startWithWindows;
        private int hoveredHit = -1, focusedHit = -1;

        public FlyoutPanel(Sampler sampler, Settings settings, Rectangle anchor, float scale,
            bool showSettings, Action openTaskManager)
        {
            this.sampler = sampler;
            this.settings = settings;
            this.anchor = anchor;
            this.scale = scale;
            this.openTaskManager = openTaskManager;

            Text = "Taskbar Monitor";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            ShowPage(showSettings);
        }

        /// <summary>The settings page shows no live data, so it does not need repainting.</summary>
        public bool ShowsLiveData { get { return !showSettings; } }

        private int CoreRows { get { return (sampler.Cores.Length + CoreColumns - 1) / CoreColumns; } }
        private float CpuCardHeight { get { return 44 + GraphHeight + 12 + CoreRows * CoreRow + 6; } }
        private const float RamCardHeight = 58 + GraphHeight + 12;

        private void ShowPage(bool settingsPage)
        {
            showSettings = settingsPage;
            hoveredHit = focusedHit = -1;
            if (settingsPage) startWithWindows = Settings.StartWithWindows;

            float height = HeaderHeight + Margin12
                + (settingsPage ? 6 * SettingRow : CpuCardHeight + 8 + RamCardHeight);
            var size = new Size((int)(PanelWidth * scale), (int)(height * scale));

            Rectangle work = Screen.FromRectangle(anchor).WorkingArea;
            int gap = (int)(12 * scale);
            int x = anchor.Left + (anchor.Width - size.Width) / 2;
            int y = Math.Min(anchor.Top, work.Bottom) - size.Height - gap;
            Bounds = new Rectangle(
                Math.Max(work.Left + gap, Math.Min(x, work.Right - size.Width - gap)),
                Math.Max(work.Top + gap, y), size.Width, size.Height);
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                near.Dispose();
                center.Dispose();
                far.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---- Input ----

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SetHovered(FindHit(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetHovered(-1);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            focusedHit = -1;
            InvokeHit(FindHit(e.Location));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape:
                    Close();
                    return true;
                case Keys.Tab:
                case Keys.Tab | Keys.Shift:
                    if (hits.Count > 0)
                    {
                        int step = keyData == Keys.Tab ? 1 : -1;
                        focusedHit = focusedHit < 0 && step < 0 ? hits.Count - 1 : (focusedHit + step + hits.Count) % hits.Count;
                        Invalidate();
                    }
                    return true;
                case Keys.Enter:
                case Keys.Space:
                    InvokeHit(focusedHit);
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void InvokeHit(int index)
        {
            if (index < 0 || index >= hits.Count) return;
            hits[index].Click();
            if (!IsDisposed) Invalidate();
        }

        private void SetHovered(int index)
        {
            if (index == hoveredHit) return;
            hoveredHit = index;
            Invalidate();
        }

        private int FindHit(Point p)
        {
            return hits.FindIndex(h => h.Area.Contains(p.X / scale, p.Y / scale));
        }

        /// <summary>Registers a clickable area for this paint and says whether the mouse is on it.</summary>
        private bool AddHit(RectangleF area, Action click)
        {
            hits.Add(new Hit { Area = area, Click = click });
            return hits.Count - 1 == hoveredHit;
        }

        // ---- Painting ----

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme theme = Theme.Current;
            hits.Clear();
            g.Clear(theme.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.ScaleTransform(scale, scale);

            if (showSettings) PaintSettings(g, theme);
            else PaintPerformance(g, theme);

            if (focusedHit >= 0 && focusedHit < hits.Count)
                Theme.StrokeRound(g, theme.Text, RectangleF.Inflate(hits[focusedHit].Area, 1, 1), 5, 2);
        }

        private void PaintPerformance(Graphics g, Theme theme)
        {
            DrawText(g, "Performance", Fonts.Strong(14), theme.Text, new RectangleF(16, 0, 200, HeaderHeight), near);
            IconButton(g, theme, PanelWidth - Margin12 - 68, IconTaskManager, openTaskManager);
            IconButton(g, theme, PanelWidth - Margin12 - 32, IconSettings, delegate { ShowPage(true); });

            float y = HeaderHeight;
            Card(g, theme, y, CpuCardHeight);
            MetricHeader(g, theme, y, "CPU", sampler.Cpu);
            var graph = new RectangleF(Margin12 + 12, y + 44, CardWidth - 24, GraphHeight);
            Theme.DrawGraph(g, graph, sampler.CpuHistory, theme.ForUsage(theme.Cpu, sampler.Cpu), 1.5f);

            float cell = (CardWidth - 24 + 12) / CoreColumns;
            for (int i = 0; i < sampler.Cores.Length; i++)
            {
                float usage = sampler.Cores[i];
                var area = new RectangleF(graph.Left + i % CoreColumns * cell,
                    graph.Bottom + 12 + i / CoreColumns * CoreRow, cell - 12, 16);
                DrawText(g, i.ToString(), Fonts.Text(11), theme.Dim, area, near);
                DrawText(g, Theme.FormatPercent(usage), Fonts.Text(11), theme.Text, area, far);
                var track = new RectangleF(area.Left, area.Bottom + 1, area.Width, 3);
                Theme.FillRound(g, theme.Track, track, 1.5f);
                track.Width *= usage / 100f;
                Theme.FillRound(g, theme.ForUsage(theme.Cpu, usage), track, 1.5f);
            }

            y += CpuCardHeight + 8;
            Card(g, theme, y, RamCardHeight);
            MetricHeader(g, theme, y, "Memory", sampler.Ram);
            const double gb = 1024.0 * 1024 * 1024;
            DrawText(g, string.Format("{0:0.0} of {1:0.0} GB in use", sampler.RamUsedBytes / gb, sampler.RamTotalBytes / gb),
                Fonts.Text(12), theme.Dim, new RectangleF(Margin12 + 12, y + 34, CardWidth - 24, 16), near);
            Theme.DrawGraph(g, new RectangleF(Margin12 + 12, y + 58, CardWidth - 24, GraphHeight),
                sampler.RamHistory, theme.ForUsage(theme.Ram, sampler.Ram), 1.5f);
        }

        private void PaintSettings(Graphics g, Theme theme)
        {
            IconButton(g, theme, Margin12 - 4, IconBack, delegate { ShowPage(false); });
            DrawText(g, "Settings", Fonts.Strong(14), theme.Text, new RectangleF(48, 0, 200, HeaderHeight), near);

            float y = HeaderHeight;
            Card(g, theme, y, 6 * SettingRow);

            RowLabel(g, theme, 0, "Layout");
            Choice(g, theme, 0, new[] { "Full", "Compact", "Mini" }, (int)settings.Layout,
                i => settings.Update(delegate { settings.Layout = (WidgetLayout)i; }));

            // One of the two always stays on, otherwise there would be nothing left to click.
            RowLabel(g, theme, 1, "Show CPU");
            Toggle(g, theme, 1, settings.ShowCpu, settings.ShowRam,
                delegate { settings.Update(delegate { settings.ShowCpu = !settings.ShowCpu; }); });
            RowLabel(g, theme, 2, "Show memory");
            Toggle(g, theme, 2, settings.ShowRam, settings.ShowCpu,
                delegate { settings.Update(delegate { settings.ShowRam = !settings.ShowRam; }); });

            RowLabel(g, theme, 3, "Update every");
            var intervals = new[] { 1, 2, 5 };
            Choice(g, theme, 3, new[] { "1 s", "2 s", "5 s" }, Array.IndexOf(intervals, settings.IntervalSeconds),
                i => settings.Update(delegate { settings.IntervalSeconds = intervals[i]; }));

            RowLabel(g, theme, 4, "Position");
            Choice(g, theme, 4, new[] { "Left", "Right" }, settings.AlignLeft ? 0 : 1,
                i => settings.Update(delegate { settings.AlignLeft = i == 0; }));

            RowLabel(g, theme, 5, "Start with Windows");
            Toggle(g, theme, 5, startWithWindows, true, delegate
            {
                Settings.StartWithWindows = !startWithWindows;
                startWithWindows = Settings.StartWithWindows;
            });
        }

        // ---- Controls ----

        private static void Card(Graphics g, Theme theme, float y, float height)
        {
            var area = new RectangleF(Margin12, y, CardWidth, height);
            Theme.FillRound(g, theme.Card, area, 6);
            Theme.StrokeRound(g, theme.CardBorder, area, 6, 1);
        }

        private void MetricHeader(Graphics g, Theme theme, float cardTop, string name, float value)
        {
            var area = new RectangleF(Margin12 + 12, cardTop + 8, CardWidth - 24, 28);
            DrawText(g, name, Fonts.Strong(14), theme.Text, area, near);
            DrawText(g, Theme.FormatPercent(value), Fonts.Strong(20), theme.ForUsage(theme.Text, value), area, far);
        }

        private void IconButton(Graphics g, Theme theme, float x, string icon, Action click)
        {
            var area = new RectangleF(x, (HeaderHeight - 32) / 2, 32, 32);
            if (AddHit(area, click)) Theme.FillRound(g, theme.Track, area, 4);
            DrawText(g, icon, Fonts.Icon(16), theme.Text, area, center);
        }

        private void RowLabel(Graphics g, Theme theme, int row, string text)
        {
            float y = HeaderHeight + row * SettingRow;
            if (row > 0)
                using (var pen = new Pen(theme.CardBorder))
                    g.DrawLine(pen, Margin12, y, Margin12 + CardWidth, y);
            DrawText(g, text, Fonts.Text(14), theme.Text, new RectangleF(Margin12 + 14, y, 140, SettingRow), near);
        }

        private void Choice(Graphics g, Theme theme, int row, string[] options, int selected, Action<int> choose)
        {
            const float optionHeight = 28;
            float optionWidth = options.Length == 3 ? 58 : 87;
            float x = Margin12 + CardWidth - 12 - optionWidth * options.Length;
            float y = HeaderHeight + row * SettingRow + (SettingRow - optionHeight) / 2;
            Theme.FillRound(g, theme.ControlFill, new RectangleF(x, y, optionWidth * options.Length, optionHeight), 5);

            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var area = new RectangleF(x + i * optionWidth, y, optionWidth, optionHeight);
                bool isHovered = AddHit(area, delegate { choose(index); });
                if (i == selected) Theme.FillRound(g, theme.Accent, area, 5);
                else if (isHovered) Theme.FillRound(g, theme.Track, area, 5);
                DrawText(g, options[i], Fonts.Text(12), i == selected ? theme.OnAccent : theme.Text, area, center);
            }
        }

        private void Toggle(Graphics g, Theme theme, int row, bool on, bool enabled, Action click)
        {
            var area = new RectangleF(Margin12 + CardWidth - 12 - 40, HeaderHeight + row * SettingRow + 14, 40, 20);
            bool isHovered = enabled && AddHit(area, click);
            float knob = isHovered ? 14 : 12;
            float knobX = on ? area.Right - 10 - knob / 2 : area.Left + 10 - knob / 2;

            Color fill = enabled ? theme.Accent : theme.ControlBorder;
            if (on) Theme.FillRound(g, fill, area, 10);
            else Theme.StrokeRound(g, theme.ControlBorder, RectangleF.Inflate(area, -0.5f, -0.5f), 9.5f, 1);
            using (var brush = new SolidBrush(on ? theme.OnAccent : theme.Dim))
                g.FillEllipse(brush, knobX, area.Top + 10 - knob / 2, knob, knob);
        }

        private static void DrawText(Graphics g, string text, Font font, Color color, RectangleF area, StringFormat format)
        {
            using (var brush = new SolidBrush(color))
                g.DrawString(text, font, brush, area, format);
        }

        private static StringFormat Format(StringAlignment alignment)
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
