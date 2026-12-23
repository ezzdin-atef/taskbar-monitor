using System;
using System.Drawing;
using System.Linq;

namespace TaskbarMonitor
{
    /// <summary>Tells the user which app uses the most memory when memory stays nearly full.</summary>
    internal sealed class LowMemoryAlert : IDisposable
    {
        private const float AlertAt = 90, ResetAt = 80;
        private static readonly TimeSpan Sustained = TimeSpan.FromSeconds(10), Quiet = TimeSpan.FromMinutes(30);

        private readonly Action clicked;
        private readonly Notification notification = new Notification();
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

            notification.Show(SystemIcons.Warning, "Memory is " + Theme.FormatPercent(ram) + " full",
                top.Name + " is using the most: " + FlyoutPanel.FormatBytes(top.MemoryBytes)
                + ". Closing it or some of its windows will free memory.", clicked);
        }

        public void Dispose()
        {
            notification.Dispose();
        }
    }
}
