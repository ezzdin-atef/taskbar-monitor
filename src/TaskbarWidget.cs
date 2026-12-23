using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TaskbarMonitor
{
    /// <summary>
    /// The readout inside the taskbar. It is a child window of the taskbar itself, so Windows
    /// keeps it with the taskbar (z-order, auto-hide, fullscreen apps) without any polling.
    /// </summary>
    internal sealed class TaskbarWidget : NativeWindow, IDisposable
    {
        private const float EdgeMargin = 6;

        private readonly IntPtr taskbar;
        private readonly Sampler sampler;
        private readonly Settings settings;
        private Surface surface;
        private Rectangle placed;
        private string drawnContent;
        private bool hovered;

        public event Action LeftClicked;
        public event Action RightClicked;

        public TaskbarWidget(IntPtr taskbar, Sampler sampler, Settings settings)
        {
            this.taskbar = taskbar;
            this.sampler = sampler;
            this.settings = settings;
            CreateHandle(new CreateParams
            {
                Caption = "Taskbar Monitor",
                Parent = taskbar,
                Style = Native.WS_CHILD | Native.WS_VISIBLE | Native.WS_CLIPSIBLINGS,
                ExStyle = Native.WS_EX_LAYERED | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW
            });
        }

        /// <summary>False once Explorer has restarted and taken this window down with it.</summary>
        public bool IsAlive
        {
            get
            {
                return Handle != IntPtr.Zero && Native.IsWindow(Handle)
                    && Native.FindWindow("Shell_TrayWnd", null) == taskbar;
            }
        }

        public float DpiScale
        {
            get { return Math.Max(96u, Native.GetDpiForWindow(taskbar)) / 96f; }
        }

        public Rectangle ScreenBounds
        {
            get
            {
                Native.RECT r;
                Native.GetWindowRect(Handle, out r);
                return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            }
        }

        /// <summary>Moves and redraws the widget, skipping whatever has not changed.</summary>
        public void Refresh(bool force)
        {
            Native.RECT bar;
            if (!Native.GetWindowRect(taskbar, out bar) || bar.Bottom <= bar.Top) return;

            float scale = DpiScale;
            int width = (int)Math.Ceiling(WidgetView.Width(settings) * scale);
            int margin = (int)(EdgeMargin * scale);
            int x = margin;
            if (!settings.AlignLeft)
            {
                int right = bar.Right;
                Native.RECT tray;
                IntPtr trayWindow = Native.FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
                if (trayWindow != IntPtr.Zero && Native.GetWindowRect(trayWindow, out tray) && tray.Left > bar.Left)
                    right = tray.Left;
                x = right - bar.Left - width - margin;
            }

            var target = new Rectangle(x, 0, width, bar.Bottom - bar.Top);
            bool isOnTop = Native.GetWindow(Handle, Native.GW_HWNDPREV) == IntPtr.Zero;
            if (target != placed || !isOnTop)
            {
                // IntPtr.Zero is HWND_TOP: stay above the taskbar's own content.
                Native.SetWindowPos(Handle, IntPtr.Zero, target.X, target.Y, target.Width, target.Height,
                    Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
                force |= target.Size != placed.Size;
                placed = target;
            }

            string content = WidgetView.ContentKey(settings, sampler);
            if (!force && content != null && content == drawnContent) return;
            drawnContent = content;
            Render(scale);
        }

        private void Render(float scale)
        {
            if (placed.Width <= 0 || placed.Height <= 0) return;
            if (surface == null || surface.Width != placed.Width || surface.Height != placed.Height)
            {
                if (surface != null) surface.Dispose();
                surface = null;
                surface = new Surface(placed.Width, placed.Height);
            }
            WidgetView.Draw(surface.Graphics, Theme.Current, settings, sampler,
                placed.Width, placed.Height, scale, hovered);
            surface.Present(Handle);
        }

        private void SetHovered(bool value)
        {
            if (hovered == value) return;
            hovered = value;
            Render(DpiScale);
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case Native.WM_MOUSEMOVE:
                    if (!hovered)
                    {
                        var track = new Native.TRACKMOUSEEVENT { dwFlags = 2 /* TME_LEAVE */, hwndTrack = Handle };
                        track.cbSize = Marshal.SizeOf(track);
                        Native.TrackMouseEvent(ref track);
                        SetHovered(true);
                    }
                    break;
                case Native.WM_MOUSELEAVE:
                    SetHovered(false);
                    break;
                case Native.WM_LBUTTONUP:
                    if (LeftClicked != null) LeftClicked();
                    return;
                case Native.WM_RBUTTONUP:
                    // Handled here so the taskbar does not also open its own menu.
                    if (RightClicked != null) RightClicked();
                    return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero)
            {
                if (Native.IsWindow(Handle)) DestroyHandle();
                else ReleaseHandle();
            }
            if (surface != null) surface.Dispose();
            surface = null;
        }
    }
}
