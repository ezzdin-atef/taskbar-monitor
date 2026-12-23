using System;
using System.Drawing;
using System.Windows.Forms;

namespace TaskbarMonitor
{
    /// <summary>
    /// A Windows notification. Windows only shows one for a tray icon, so an icon exists just for that long.
    /// </summary>
    internal sealed class Notification : IDisposable
    {
        private NotifyIcon icon;

        public void Show(Icon image, string title, string text, Action clicked)
        {
            Hide();
            icon = new NotifyIcon { Icon = image, Text = "Taskbar Monitor", Visible = true };
            icon.BalloonTipClosed += delegate { Hide(); };
            icon.BalloonTipClicked += delegate
            {
                Hide();
                clicked();
            };
            icon.ShowBalloonTip(10000, title, text, ToolTipIcon.None);
        }

        private void Hide()
        {
            if (icon == null) return;
            icon.Dispose();
            icon = null;
        }

        public void Dispose()
        {
            Hide();
        }
    }
}
