using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarMonitor
{
    internal enum WidgetLayout { Full, Compact, Mini }

    /// <summary>User options, stored under HKCU\Software\TaskbarMonitor.</summary>
    internal sealed class Settings
    {
        private const string SettingsKey = @"Software\TaskbarMonitor";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "TaskbarMonitor";

        public WidgetLayout Layout = WidgetLayout.Full;
        public bool ShowCpu = true;
        public bool ShowRam = true;
        public int IntervalSeconds = 1;
        public bool AlignLeft;

        public event Action Changed;

        public static Settings Load()
        {
            var s = new Settings();
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsKey))
            {
                if (key == null) return s;
                WidgetLayout layout;
                if (Enum.TryParse(key.GetValue("Layout") as string, out layout)
                    && Enum.IsDefined(typeof(WidgetLayout), layout)) s.Layout = layout;
                s.ShowCpu = !0.Equals(key.GetValue("ShowCpu"));
                s.ShowRam = !0.Equals(key.GetValue("ShowRam"));
                if (!s.ShowCpu && !s.ShowRam) s.ShowCpu = true;
                object interval = key.GetValue("IntervalSeconds");
                if (interval is int) s.IntervalSeconds = Math.Max(1, Math.Min(60, (int)interval));
                s.AlignLeft = "Left".Equals(key.GetValue("Position"));
            }
            return s;
        }

        /// <summary>Applies an edit, saves it and tells the app to update.</summary>
        public void Update(Action edit)
        {
            edit();
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKey))
            {
                key.SetValue("Layout", Layout.ToString());
                key.SetValue("ShowCpu", ShowCpu ? 1 : 0);
                key.SetValue("ShowRam", ShowRam ? 1 : 0);
                key.SetValue("IntervalSeconds", IntervalSeconds);
                key.SetValue("Position", AlignLeft ? "Left" : "Right");
            }
            if (Changed != null) Changed();
        }

        private static string StartupCommand
        {
            get { return "\"" + Application.ExecutablePath + "\""; }
        }

        public static bool StartWithWindows
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && StartupCommand.Equals(key.GetValue(RunName));
            }
            set
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(RunName, StartupCommand);
                    else key.DeleteValue(RunName, false);
                }
            }
        }
    }
}
