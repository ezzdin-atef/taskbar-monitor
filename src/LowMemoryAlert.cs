using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TaskbarMonitor
{
    /// <summary>Tells the user which app uses the most memory when memory stays nearly full.</summary>
    internal sealed class LowMemoryAlert : IDisposable
    {
        private const float AlertAt = 90, ResetAt = 80;
        private static readonly TimeSpan Sustained = TimeSpan.FromSeconds(10), Quiet = TimeSpan.FromMinutes(30);

        private readonly Action clicked;
        private NotifyIcon icon;
        private DateTime highSince = DateTime.MaxValue, quietUntil = DateTime.MinValue;
        private bool isArmed = true;

        public LowMemoryAlert(Action clicked)
        {
            this.clicked = clicked;
        }

        /// <summary>True once per episode: usage must drop again before the next alert.</summary>
        public bool IsDue(float ram)
        {
            return IsDue(ram, DateTime.UtcNow);
        }

        internal bool IsDue(float ram, DateTime now)
        {
            if (ram < ResetAt) isArmed = true;
            if (ram < AlertAt)
            {
                highSince = DateTime.MaxValue;
                return false;
            }
            if (highSince == DateTime.MaxValue) highSince = now;
            if (!isArmed || now < quietUntil || now - highSince < Sustained) return false;
            isArmed = false;
            quietUntil = now + Quiet;
            return true;
        }

        public void Show(float ram, AppSampler apps)
        {
            AppUsage top = apps.Apps.OrderByDescending(a => a.MemoryBytes).FirstOrDefault();
            if (top == null) return;

            // Windows only shows notifications for a tray icon, so one exists just for that long.
            Hide();
            icon = new NotifyIcon { Icon = SystemIcons.Warning, Text = "Taskbar Monitor", Visible = true };
            icon.BalloonTipClosed += delegate { Hide(); };
            icon.BalloonTipClicked += delegate
            {
                Hide();
                clicked();
            };
            icon.ShowBalloonTip(10000, "Memory is " + Theme.FormatPercent(ram) + " full",
                top.Name + " is using the most: " + FlyoutPanel.FormatBytes(top.MemoryBytes)
                + ". Closing it or some of its windows will free memory.", ToolTipIcon.None);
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
