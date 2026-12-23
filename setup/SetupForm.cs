using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TaskbarMonitor.Setup
{
    internal enum SetupPage { Start, Working, Done, Failed }

    /// <summary>
    /// The setup window, painted in the same style as the app's own panel.
    /// Coordinates are 96-DPI pixels; each paint records its clickable areas.
    /// </summary>
    internal sealed class SetupForm : Form
    {
        private const float W = 420, H = 456, Side = 24, Row = 48, CardTop = 236, ButtonTop = 392;

        private sealed class Hit
        {
            public RectangleF Area;
            public Action Click;
        }

        private readonly bool uninstall;
        private readonly string installedVersion = Installer.InstalledVersion;
        private readonly Image logo;
        private readonly List<Hit> hits = new List<Hit>();
        private readonly StringFormat near = Format(StringAlignment.Near);
        private readonly StringFormat center = Format(StringAlignment.Center);
        private float scale = 1;
        private SetupPage page;
        private string error;
        private bool startWithWindows, shortcut, removeSettings;
        private int hoveredHit = -1, focusedHit = -1;

        public bool Succeeded { get { return page == SetupPage.Done; } }

        public SetupForm(bool uninstall)
        {
            this.uninstall = uninstall;
            startWithWindows = installedVersion == null || Installer.StartsWithWindows;
            shortcut = installedVersion == null || Installer.HasShortcut;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
            using (var image = Image.FromStream(stream))
                logo = new Bitmap(image);

            Text = Installer.AppName + (uninstall ? " Uninstall" : " Setup");
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RoundCorners(Handle);
            scale = Math.Max(96u, Native.GetDpiForWindow(Handle)) / 96f;
            var size = new Size((int)(W * scale), (int)(H * scale));
            Rectangle work = Screen.FromHandle(Handle).WorkingArea;
            Bounds = new Rectangle(work.Left + (work.Width - size.Width) / 2,
                work.Top + (work.Height - size.Height) / 2, size.Width, size.Height);
        }

        internal void ShowPage(SetupPage next, string message)
        {
            page = next;
            error = message;
            hoveredHit = focusedHit = -1;
            Invalidate();
        }

        private async void Run()
        {
            ShowPage(SetupPage.Working, null);
            try
            {
                await RunOnStaThread(delegate
                {
                    if (uninstall)
                    {
                        Installer.Uninstall(removeSettings);
                        return;
                    }
                    Installer.Install(startWithWindows, shortcut);
                    Installer.LaunchApp();
                });
                ShowPage(SetupPage.Done, null);
            }
            catch (SetupException e)
            {
                ShowPage(SetupPage.Failed, e.Message);
            }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is Win32Exception)) throw;
                ShowPage(SetupPage.Failed, e.Message);
            }
        }

        /// <summary>Keeps the window responsive. Creating the shortcut uses COM, which needs an STA thread.</summary>
        private static Task RunOnStaThread(Action work)
        {
            var done = new TaskCompletionSource<bool>();
            var thread = new Thread(delegate()
            {
                try
                {
                    work();
                    done.SetResult(true);
                }
                catch (Exception e)
                {
                    done.SetException(e);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return done.Task;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (page == SetupPage.Working && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (uninstall && Succeeded) Installer.DeleteSelfAfterExit();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                logo.Dispose();
                near.Dispose();
                center.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---- Input ----

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            // Empty areas act as the title bar, so the window can be dragged.
            if (m.Msg == 0x0084 /* WM_NCHITTEST */ && m.Result == (IntPtr)1 /* HTCLIENT */)
            {
                long p = m.LParam.ToInt64();
                if (FindHit(PointToClient(new Point((short)p, (short)(p >> 16)))) < 0) m.Result = (IntPtr)2; // HTCAPTION
            }
        }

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
            if (e.Button == MouseButtons.Left) InvokeHit(FindHit(e.Location));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) Close();
            else if ((keyData == Keys.Tab || keyData == (Keys.Tab | Keys.Shift)) && hits.Count > 0)
            {
                int step = keyData == Keys.Tab ? 1 : hits.Count - 1;
                focusedHit = focusedHit < 0 ? (keyData == Keys.Tab ? 0 : hits.Count - 1) : (focusedHit + step) % hits.Count;
                Invalidate();
            }
            // With nothing focused, Enter presses the main button, which is always added last.
            else if (keyData == Keys.Enter) InvokeHit(focusedHit < 0 ? hits.Count - 1 : focusedHit);
            else if (keyData == Keys.Space) InvokeHit(focusedHit);
            else return base.ProcessCmdKey(ref msg, keyData);
            return true;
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
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.ScaleTransform(scale, scale);

            if (page != SetupPage.Working)
            {
                var close = new RectangleF(W - 44, 8, 36, 32);
                if (AddHit(close, Close)) Theme.FillRound(g, theme.Track, close, 4);
                DrawText(g, "\uE8BB", Fonts.Icon(10), theme.Text, close, center);
            }
            g.DrawImage(logo, (W - 96) / 2, 44, 96, 96);

            switch (page)
            {
                case SetupPage.Start: PaintStart(g, theme); break;
                case SetupPage.Working:
                    Heading(g, theme, uninstall ? "Removing..." : "Installing...", "This only takes a moment.");
                    break;
                case SetupPage.Done:
                    Heading(g, theme, uninstall ? "Taskbar Monitor was removed" : "You're all set",
                        uninstall ? "Thanks for trying it." : "Look for CPU and RAM in your taskbar, next to the clock.");
                    if (!uninstall)
                        Note(g, theme, "Left-click it for details. Right-click it for settings.");
                    MainButton(g, theme, "Close", Close);
                    break;
                case SetupPage.Failed:
                    Heading(g, theme, uninstall ? "Could not remove it" : "Could not install", "Nothing is broken. You can try again.");
                    Note(g, theme, error);
                    MainButton(g, theme, "Try again", Run);
                    break;
            }

            if (focusedHit >= 0 && focusedHit < hits.Count)
                Theme.StrokeRound(g, theme.Text, RectangleF.Inflate(hits[focusedHit].Area, 2, 2), 6, 2);
        }

        private void PaintStart(Graphics g, Theme theme)
        {
            if (uninstall)
            {
                Heading(g, theme, "Remove Taskbar Monitor?", "Version " + (installedVersion ?? Installer.Version));
                Card(g, theme, 1);
                Toggle(g, theme, 0, "Also delete my settings", removeSettings, delegate { removeSettings = !removeSettings; });
                MainButton(g, theme, "Uninstall", Run);
                return;
            }

            bool isUpdate = installedVersion != null && installedVersion != Installer.Version;
            Heading(g, theme, Installer.AppName, isUpdate
                ? "Version " + installedVersion + " to " + Installer.Version
                : "Live CPU and memory in your taskbar. Version " + Installer.Version);
            Card(g, theme, 2);
            Toggle(g, theme, 0, "Start with Windows", startWithWindows, delegate { startWithWindows = !startWithWindows; });
            Toggle(g, theme, 1, "Add to Start menu", shortcut, delegate { shortcut = !shortcut; });
            DrawText(g, "Installs just for you. No administrator needed.", Fonts.Text(12), theme.Dim,
                new RectangleF(Side, CardTop + 2 * Row + 12, W - 2 * Side, 18), center);
            MainButton(g, theme, installedVersion == null ? "Install" : isUpdate ? "Update" : "Reinstall", Run);
        }

        private void Heading(Graphics g, Theme theme, string title, string subtitle)
        {
            DrawText(g, title, Fonts.Strong(22), theme.Text, new RectangleF(Side, 152, W - 2 * Side, 32), center);
            DrawText(g, subtitle, Fonts.Text(13), theme.Dim, new RectangleF(Side, 188, W - 2 * Side, 20), center);
        }

        private void Note(Graphics g, Theme theme, string text)
        {
            using (var wrapped = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                DrawText(g, text, Fonts.Text(13), theme.Text, new RectangleF(Side + 16, CardTop, W - 2 * Side - 32, 110), wrapped);
        }

        private static void Card(Graphics g, Theme theme, int rows)
        {
            var area = new RectangleF(Side, CardTop, W - 2 * Side, rows * Row);
            Theme.FillRound(g, theme.Card, area, 6);
            Theme.StrokeRound(g, theme.CardBorder, area, 6, 1);
        }

        private void Toggle(Graphics g, Theme theme, int row, string label, bool on, Action click)
        {
            float y = CardTop + row * Row;
            if (row > 0)
                using (var pen = new Pen(theme.CardBorder))
                    g.DrawLine(pen, Side, y, W - Side, y);
            DrawText(g, label, Fonts.Text(14), theme.Text, new RectangleF(Side + 16, y, 240, Row), near);

            // The whole row is clickable, not just the switch.
            bool isHovered = AddHit(new RectangleF(Side, y, W - 2 * Side, Row), click);
            var area = new RectangleF(W - Side - 16 - 40, y + 14, 40, 20);
            float knob = isHovered ? 14 : 12;
            float knobX = on ? area.Right - 10 - knob / 2 : area.Left + 10 - knob / 2;
            if (on) Theme.FillRound(g, theme.Accent, area, 10);
            else Theme.StrokeRound(g, theme.ControlBorder, RectangleF.Inflate(area, -0.5f, -0.5f), 9.5f, 1);
            using (var brush = new SolidBrush(on ? theme.OnAccent : theme.Dim))
                g.FillEllipse(brush, knobX, area.Top + 10 - knob / 2, knob, knob);
        }

        private void MainButton(Graphics g, Theme theme, string text, Action click)
        {
            var area = new RectangleF(Side, ButtonTop, W - 2 * Side, 40);
            bool isHovered = AddHit(area, click);
            Theme.FillRound(g, isHovered ? Color.FromArgb(225, theme.Accent) : theme.Accent, area, 5);
            DrawText(g, text, Fonts.Strong(14), theme.OnAccent, area, center);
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
