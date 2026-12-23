using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace TaskbarMonitor
{
    internal enum PanelPage { Performance, Apps, AppDetails, Settings }

    /// <summary>
    /// The panel above the widget, with pages for performance, apps, one app's limits, and settings.
    /// Everything is painted in 96-DPI pixels and scaled; each paint records its clickable areas.
    /// </summary>
    internal sealed class FlyoutPanel : Form
    {
        private const float PanelWidth = 328, Margin12 = 12, HeaderHeight = 52, CardWidth = PanelWidth - 2 * Margin12;
        private const float GraphHeight = 48, CoreRow = 28, SettingRow = 48, AppRow = 44;
        private const int CoreColumns = 4, SettingRows = 9, TopApps = 8, MaxApps = 12;
        private const string IconSettings = "\uE713", IconBack = "\uE72B", IconTaskManager = "\uE9D9";
        private const string IconApps = "\uE71D";
        private static readonly int[] CpuLimits = { 0, 10, 25, 50 };

        private sealed class Hit
        {
            public RectangleF Area;
            public Action Click;
        }

        private readonly Sampler sampler;
        private readonly AppSampler apps;
        private readonly AppLimiter limiter;
        private readonly Settings settings;
        private readonly Updater updater;
        private readonly Action openTaskManager;
        private readonly Rectangle anchor;
        private readonly float scale;
        private readonly List<Hit> hits = new List<Hit>();
        private readonly StringFormat near = Format(StringAlignment.Near);
        private readonly StringFormat center = Format(StringAlignment.Center);
        private readonly StringFormat far = Format(StringAlignment.Far);
        private readonly StringFormat ellipsis = Format(StringAlignment.Near);
        private List<string> shownApps = new List<string>();
        private PanelPage page;
        private string selectedApp;
        private bool startWithWindows, sortByCpu;
        private int hoveredHit = -1, focusedHit = -1;

        public FlyoutPanel(Sampler sampler, AppSampler apps, AppLimiter limiter, Settings settings, Updater updater,
            Rectangle anchor, float scale, PanelPage page, Action openTaskManager)
        {
            this.sampler = sampler;
            this.apps = apps;
            this.limiter = limiter;
            this.settings = settings;
            this.updater = updater;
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
            ellipsis.Trimming = StringTrimming.EllipsisCharacter;
            ShowPage(page);
        }

        public bool ShowsApps { get { return page == PanelPage.Apps || page == PanelPage.AppDetails; } }

        /// <summary>The settings page shows no live data, so it does not need repainting.</summary>
        public void RefreshLiveData()
        {
            if (page == PanelPage.Settings) return;
            // Rows must not move while the user is about to click one.
            if (page == PanelPage.Apps && hoveredHit < 0 && focusedHit < 0) ListApps();
            Invalidate();
        }

        /// <summary>The largest apps, plus any limited app that is not among them.</summary>
        private void ListApps()
        {
            int before = shownApps.Count;
            shownApps = apps.Apps
                .OrderByDescending(a => sortByCpu ? a.Cpu : 0f).ThenByDescending(a => a.MemoryBytes)
                .Take(TopApps).Select(a => a.Name)
                .Union(settings.Rules.Keys.OrderBy(name => name), StringComparer.OrdinalIgnoreCase)
                .Take(MaxApps).ToList();
            if (shownApps.Count != before) Place();
        }

        private int CoreRows { get { return (sampler.Cores.Length + CoreColumns - 1) / CoreColumns; } }
        private float CpuCardHeight { get { return 44 + GraphHeight + 12 + CoreRows * CoreRow + 6; } }
        private const float RamCardHeight = 58 + GraphHeight + 12;

        private const float DetailsHeight = 3 * SettingRow + 128;

        private void ShowPage(PanelPage newPage)
        {
            page = newPage;
            hoveredHit = focusedHit = -1;
            if (page == PanelPage.Settings) startWithWindows = Settings.StartWithWindows;
            if (page == PanelPage.Apps)
            {
                // With limits on, the timer already keeps this fresh.
                if (apps.Apps.Count == 0 || settings.Rules.Count == 0) apps.Sample();
                ListApps();
            }
            Place();
        }

        private float PageHeight
        {
            get
            {
                switch (page)
                {
                    case PanelPage.Apps: return Math.Max(1, shownApps.Count) * AppRow;
                    case PanelPage.AppDetails: return DetailsHeight;
                    case PanelPage.Settings: return SettingRows * SettingRow;
                    default: return CpuCardHeight + 8 + RamCardHeight;
                }
            }
        }

        private void Place()
        {
            float height = HeaderHeight + Margin12 + PageHeight;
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
                ellipsis.Dispose();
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

            switch (page)
            {
                case PanelPage.Apps: PaintApps(g, theme); break;
                case PanelPage.AppDetails: PaintAppDetails(g, theme); break;
                case PanelPage.Settings: PaintSettings(g, theme); break;
                default: PaintPerformance(g, theme); break;
            }

            if (focusedHit >= 0 && focusedHit < hits.Count)
                Theme.StrokeRound(g, theme.Text, RectangleF.Inflate(hits[focusedHit].Area, 1, 1), 5, 2);
        }

        private void PaintPerformance(Graphics g, Theme theme)
        {
            DrawText(g, "Performance", Fonts.Strong(14), theme.Text, new RectangleF(16, 0, 200, HeaderHeight), near);
            IconButton(g, theme, PanelWidth - Margin12 - 104, IconApps, delegate { ShowPage(PanelPage.Apps); });
            IconButton(g, theme, PanelWidth - Margin12 - 68, IconTaskManager, openTaskManager);
            IconButton(g, theme, PanelWidth - Margin12 - 32, IconSettings, delegate { ShowPage(PanelPage.Settings); });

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

        private void PaintApps(Graphics g, Theme theme)
        {
            PageHeader(g, theme, "Apps", PanelPage.Performance);
            Segments(g, theme, new RectangleF(PanelWidth - Margin12 - 140, (HeaderHeight - 28) / 2, 140, 28),
                new[] { "Memory", "CPU" }, sortByCpu ? 1 : 0, i =>
                {
                    sortByCpu = i == 1;
                    ListApps();
                });

            float y = HeaderHeight;
            Card(g, theme, y, PageHeight);
            for (int i = 0; i < shownApps.Count; i++, y += AppRow)
            {
                string name = shownApps[i];
                var row = new RectangleF(Margin12, y, CardWidth, AppRow);
                if (AddHit(row, delegate
                {
                    selectedApp = name;
                    ShowPage(PanelPage.AppDetails);
                })) Theme.FillRound(g, theme.Track, RectangleF.Inflate(row, -3, -3), 4);
                if (i > 0) Divider(g, theme, y);

                AppUsage usage = apps.Find(name);
                AppRule rule = settings.RuleFor(name);
                DrawText(g, DisplayName(name), Fonts.Text(14), theme.Text, new RectangleF(row.Left + 14, y + 5, 150, 18), ellipsis);
                DrawText(g, rule.IsEmpty ? ProcessCount(usage) : Describe(rule), Fonts.Text(11),
                    rule.IsEmpty ? theme.Dim : theme.Accent, new RectangleF(row.Left + 14, y + 23, 160, 15), ellipsis);
                if (usage == null) continue;
                DrawText(g, FormatCpu(usage), Fonts.Text(12), sortByCpu ? theme.Text : theme.Dim,
                    new RectangleF(row.Right - 134, y, 48, AppRow), far);
                DrawText(g, FormatBytes(usage.MemoryBytes), Fonts.Text(12), sortByCpu ? theme.Dim : theme.Text,
                    new RectangleF(row.Right - 84, y, 70, AppRow), far);
            }
        }

        private void PaintAppDetails(Graphics g, Theme theme)
        {
            string app = selectedApp;
            AppUsage usage = apps.Find(app);
            AppRule rule = settings.RuleFor(app);
            bool canLimit = AppLimiter.CanLimit(app);

            PageHeader(g, theme, DisplayName(app), PanelPage.Apps);
            Card(g, theme, HeaderHeight, 3 * SettingRow);

            RowLabel(g, theme, 0, ProcessCount(usage));
            if (usage != null)
                DrawText(g, FormatCpu(usage) + " CPU, " + FormatBytes(usage.MemoryBytes), Fonts.Text(12), theme.Dim,
                    new RectangleF(Margin12 + 130, HeaderHeight, CardWidth - 142, SettingRow), far);

            RowLabel(g, theme, 1, "Efficiency mode");
            Toggle(g, theme, 1, rule.Efficiency, canLimit,
                delegate { settings.SetRule(app, !rule.Efficiency, rule.CpuLimit); });

            RowLabel(g, theme, 2, "CPU limit");
            if (canLimit)
                Choice(g, theme, 2, new[] { "Off", "10%", "25%", "50%" }, Array.IndexOf(CpuLimits, rule.CpuLimit),
                    i => settings.SetRule(app, rule.Efficiency, CpuLimits[i]));

            string note = !canLimit
                ? "This is part of Windows. Limiting it would slow down everything else, so it is not available."
                : "Efficiency mode gives other apps priority while this one is in the background. "
                    + "It is off while you are using the app.\n\n"
                    + "The CPU limit always applies, so the app gets slower when it needs more.";
            int blocked = canLimit ? limiter.CountBlocked(app) : 0;
            if (blocked > 0) note += "\n\nWindows blocked changes to " + blocked + (blocked == 1 ? " process." : " processes.");
            using (var brush = new SolidBrush(theme.Dim))
                g.DrawString(note, Fonts.Text(12), brush,
                    new RectangleF(Margin12 + 4, HeaderHeight + 3 * SettingRow + 10, CardWidth - 8, 118));
        }

        private static string DisplayName(string app)
        {
            return app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? app.Substring(0, app.Length - 4) : app;
        }

        private static string ProcessCount(AppUsage usage)
        {
            if (usage == null) return "Not running";
            return usage.Processes + (usage.Processes == 1 ? " process" : " processes");
        }

        private static string Describe(AppRule rule)
        {
            string limit = "CPU limit " + rule.CpuLimit + "%";
            if (!rule.Efficiency) return limit;
            return rule.CpuLimit > 0 ? "Efficiency, " + limit : "Efficiency mode";
        }

        private string FormatCpu(AppUsage usage)
        {
            return apps.HasCpu ? usage.Cpu.ToString("0.0") + "%" : "-";
        }

        internal static string FormatBytes(long bytes)
        {
            double mb = bytes / (1024.0 * 1024);
            return mb < 1000 ? mb.ToString("0") + " MB" : (mb / 1024).ToString("0.0") + " GB";
        }

        private void PaintSettings(Graphics g, Theme theme)
        {
            PageHeader(g, theme, "Settings", PanelPage.Performance);

            float y = HeaderHeight;
            Card(g, theme, y, SettingRows * SettingRow);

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

            RowLabel(g, theme, 5, "Low memory alert");
            Toggle(g, theme, 5, settings.LowMemoryAlert, true,
                delegate { settings.Update(delegate { settings.LowMemoryAlert = !settings.LowMemoryAlert; }); });

            RowLabel(g, theme, 6, "Start with Windows");
            Toggle(g, theme, 6, startWithWindows, true, delegate
            {
                Settings.StartWithWindows = !startWithWindows;
                startWithWindows = Settings.StartWithWindows;
            });

            RowLabel(g, theme, 7, "Automatic updates");
            Toggle(g, theme, 7, settings.AutoUpdate, true,
                delegate { settings.Update(delegate { settings.AutoUpdate = !settings.AutoUpdate; }); });

            RowLabel(g, theme, 8, "Version " + Updater.CurrentVersion);
            switch (updater.State)
            {
                case UpdateState.Checking: RowStatus(g, theme, 8, "Checking..."); break;
                case UpdateState.Installing: RowStatus(g, theme, 8, "Updating..."); break;
                case UpdateState.UpToDate: RowStatus(g, theme, 8, "Up to date"); break;
                case UpdateState.Available: RowButton(g, theme, 8, "Update to " + updater.NewVersion, updater.Install); break;
                case UpdateState.Failed: RowButton(g, theme, 8, "Failed. Try again", updater.Check); break;
                default: RowButton(g, theme, 8, "Check for updates", updater.Check); break;
            }
        }

        // ---- Controls ----

        private static void Card(Graphics g, Theme theme, float y, float height)
        {
            var area = new RectangleF(Margin12, y, CardWidth, height);
            Theme.FillRound(g, theme.Card, area, 6);
            Theme.StrokeRound(g, theme.CardBorder, area, 6, 1);
        }

        private void PageHeader(Graphics g, Theme theme, string title, PanelPage back)
        {
            IconButton(g, theme, Margin12 - 4, IconBack, delegate { ShowPage(back); });
            DrawText(g, title, Fonts.Strong(14), theme.Text, new RectangleF(48, 0, page == PanelPage.Apps ? 100 : 260, HeaderHeight), ellipsis);
        }

        private static void Divider(Graphics g, Theme theme, float y)
        {
            using (var pen = new Pen(theme.CardBorder))
                g.DrawLine(pen, Margin12, y, Margin12 + CardWidth, y);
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
            if (row > 0) Divider(g, theme, y);
            DrawText(g, text, Fonts.Text(14), theme.Text, new RectangleF(Margin12 + 14, y, 140, SettingRow), near);
        }

        private void RowStatus(Graphics g, Theme theme, int row, string text)
        {
            DrawText(g, text, Fonts.Text(12), theme.Dim,
                new RectangleF(Margin12 + 150, HeaderHeight + row * SettingRow, CardWidth - 162, SettingRow), far);
        }

        private void RowButton(Graphics g, Theme theme, int row, string text, Action click)
        {
            const float width = 124, height = 28;
            var area = new RectangleF(Margin12 + CardWidth - 12 - width,
                HeaderHeight + row * SettingRow + (SettingRow - height) / 2, width, height);
            Theme.FillRound(g, AddHit(area, click) ? theme.Track : theme.ControlFill, area, 5);
            DrawText(g, text, Fonts.Text(12), theme.Text, area, center);
        }

        private void Choice(Graphics g, Theme theme, int row, string[] options, int selected, Action<int> choose)
        {
            const float width = 174, height = 28;
            Segments(g, theme, new RectangleF(Margin12 + CardWidth - 12 - width,
                HeaderHeight + row * SettingRow + (SettingRow - height) / 2, width, height), options, selected, choose);
        }

        private void Segments(Graphics g, Theme theme, RectangleF bounds, string[] options, int selected, Action<int> choose)
        {
            float optionWidth = bounds.Width / options.Length;
            Theme.FillRound(g, theme.ControlFill, bounds, 5);

            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var area = new RectangleF(bounds.X + i * optionWidth, bounds.Y, optionWidth, bounds.Height);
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
