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
        /// <summary>Passed by a portable copy that has just replaced itself and is about to exit.</summary>
        public const string UpdatedOption = "/updated";

        [STAThread]
        private static void Main(string[] args)
        {
            bool isFirst;
            using (var instance = new Mutex(true, @"Local\TaskbarMonitor.SingleInstance", out isFirst))
            {
                if (!isFirst && !(Array.IndexOf(args, UpdatedOption) >= 0 && WaitFor(instance))) return;
                Native.EnableEfficiencyMode();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MonitorContext());
            }
        }

        private static bool WaitFor(Mutex instance)
        {
            try
            {
                return instance.WaitOne(15000);
            }
            catch (AbandonedMutexException)
            {
                return true; // the old copy ended, and the mutex is now ours
            }
        }
    }

    internal sealed class MonitorContext : ApplicationContext
    {
        private readonly Settings settings = Settings.Load();
        private readonly Sampler sampler = new Sampler();
        private readonly AppSampler apps = new AppSampler();
        private readonly AppLimiter limiter;
        private readonly LowMemoryAlert alert;
        private readonly ExitSignal exitSignal;
        private readonly Updater updater;
        private readonly Native.WinEventProc onForeground; // a field, so it is not garbage collected
        private readonly IntPtr foregroundHook;
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly FluentMenu menu = new FluentMenu();
        private TaskbarWidget widget;
        private FlyoutPanel panel;
        private int panelClosedAt;

        public MonitorContext()
        {
            limiter = new AppLimiter(apps, settings);
            alert = new LowMemoryAlert(delegate { OpenPanel(PanelPage.Apps); });
            AppDomain.CurrentDomain.UnhandledException += delegate { limiter.Dispose(); };

            menu.Add("Apps", delegate { OpenPanel(PanelPage.Apps); });
            menu.Add("Settings", delegate { OpenPanel(PanelPage.Settings); });
            menu.Add("Task Manager", OpenTaskManager);
            menu.Items.Add(new ToolStripSeparator());
            menu.Add("Exit", ExitThread);
            exitSignal = new ExitSignal(ExitThread);
            updater = new Updater(settings, () => panel != null || menu.Visible, ExitThread);
            updater.Changed += delegate { if (panel != null) panel.Invalidate(); };

            settings.Changed += ApplySettings;
            // The menu above gave this thread a WinForms context, so these arrive on the UI thread.
            SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
            SystemEvents.SessionSwitch += OnSessionSwitch;

            // Lifts efficiency mode the moment the user switches to a limited app.
            onForeground = delegate { limiter.Apply(); };
            foregroundHook = Native.SetWinEventHook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, onForeground, 0, 0, 0);

            timer.Tick += delegate { Tick(); };
            ApplySettings();
            timer.Start();
        }

        private void ApplySettings()
        {
            timer.Interval = settings.IntervalSeconds * 1000;
            limiter.Apply();
            UpdateWidget(true);
        }

        private void Tick()
        {
            sampler.Sample();
            UpdateWidget(false);

            bool alertIsDue = settings.LowMemoryAlert && alert.IsDue(sampler.Ram);
            bool panelNeedsApps = panel != null && panel.ShowsApps;
            if (settings.Rules.Count > 0 || panelNeedsApps || alertIsDue) apps.Sample();
            limiter.Apply();
            if (alertIsDue) alert.Show(sampler.Ram, apps);
            if (panel != null) panel.RefreshLiveData();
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
                updater.Pause();
            }
            else if (e.Reason == SessionSwitchReason.SessionUnlock)
            {
                sampler.Restart();
                timer.Start();
                updater.Resume();
            }
        }

        private void TogglePanel()
        {
            // Clicking the widget while the panel is open deactivates (closes) it first;
            // do not let that same click open it again.
            if (panel != null || unchecked(Environment.TickCount - panelClosedAt) < 300) return;
            OpenPanel(PanelPage.Performance);
        }

        private void OpenPanel(PanelPage page)
        {
            if (panel != null) panel.Close();
            if (widget == null) return;

            panel = new FlyoutPanel(sampler, apps, limiter, settings, updater, widget.ScreenBounds, widget.DpiScale,
                page, OpenTaskManager);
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
            exitSignal.Dispose();
            updater.Dispose();
            SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            Native.UnhookWinEvent(foregroundHook);
            limiter.Dispose();
            alert.Dispose();
            if (panel != null) panel.Close();
            if (widget != null) widget.Dispose();
            menu.Dispose();
            base.ExitThreadCore();
        }
    }
}
