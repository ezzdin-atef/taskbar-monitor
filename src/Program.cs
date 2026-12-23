using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarMonitor
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool isFirst;
            using (new Mutex(true, @"Local\TaskbarMonitor.SingleInstance", out isFirst))
            {
                if (!isFirst) return;
                Native.EnableEfficiencyMode();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MonitorContext());
            }
        }
    }

    internal sealed class MonitorContext : ApplicationContext
    {
        private readonly Settings settings = Settings.Load();
        private readonly Sampler sampler = new Sampler();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly FluentMenu menu = new FluentMenu();
        private TaskbarWidget widget;
        private FlyoutPanel panel;
        private int panelClosedAt;

        public MonitorContext()
        {
            menu.Add("Settings", delegate { OpenPanel(true); });
            menu.Add("Task Manager", OpenTaskManager);
            menu.Items.Add(new ToolStripSeparator());
            menu.Add("Exit", ExitThread);

            settings.Changed += ApplySettings;
            // The menu above gave this thread a WinForms context, so these arrive on the UI thread.
            SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;

            timer.Tick += delegate { Tick(); };
            ApplySettings();
            timer.Start();
        }

        private void ApplySettings()
        {
            timer.Interval = settings.IntervalSeconds * 1000;
            UpdateWidget(true);
        }

        private void Tick()
        {
            sampler.Sample();
            UpdateWidget(false);
            if (panel != null && panel.ShowsLiveData) panel.Invalidate();
        }

        private void UpdateWidget(bool force)
        {
            if (widget == null || !widget.IsAlive)
            {
                if (widget != null) widget.Dispose();
                widget = null;

                // The taskbar is missing while Explorer restarts; the next tick tries again.
                IntPtr taskbar = Native.FindWindow("Shell_TrayWnd", null);
                if (taskbar == IntPtr.Zero) return;
                try
                {
                    widget = new TaskbarWidget(taskbar, sampler, settings);
                }
                catch (Win32Exception)
                {
                    return;
                }
                widget.LeftClicked += TogglePanel;
                widget.RightClicked += ShowMenu;
            }
            widget.Refresh(force);
        }

        private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            Theme.Current = Theme.Load();
            UpdateWidget(true);
            if (panel != null) panel.Invalidate();
        }

        /// <summary>Nobody can see the taskbar while the PC is locked, so do no work at all.</summary>
        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock)
            {
                timer.Stop();
            }
            else if (e.Reason == SessionSwitchReason.SessionUnlock)
            {
                sampler.Restart();
                timer.Start();
            }
        }

        private void TogglePanel()
        {
            // Clicking the widget while the panel is open deactivates (closes) it first;
            // do not let that same click open it again.
            if (panel != null || unchecked(Environment.TickCount - panelClosedAt) < 300) return;
            OpenPanel(false);
        }

        private void OpenPanel(bool showSettings)
        {
            if (panel != null) panel.Close();
            if (widget == null) return;

            panel = new FlyoutPanel(sampler, settings, widget.ScreenBounds, widget.DpiScale, showSettings, OpenTaskManager);
            panel.FormClosed += delegate
            {
                panel = null;
                panelClosedAt = Environment.TickCount;
            };
            panel.Show();
            panel.Activate();
        }

        private void ShowMenu()
        {
            menu.ApplyScale(widget.DpiScale);
            menu.Show(Cursor.Position, ToolStripDropDownDirection.AboveLeft);
            // Without focus the menu would not close when the user clicks elsewhere.
            Native.SetForegroundWindow(menu.Handle);
        }

        private static void OpenTaskManager()
        {
            try
            {
                using (Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true })) { }
            }
            catch (Win32Exception)
            {
                // The user declined the elevation prompt.
            }
        }

        protected override void ExitThreadCore()
        {
            timer.Stop();
            SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            if (panel != null) panel.Close();
            if (widget != null) widget.Dispose();
            menu.Dispose();
            base.ExitThreadCore();
        }
    }
}
