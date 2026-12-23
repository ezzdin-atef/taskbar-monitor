using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarMonitor
{
    internal enum WidgetLayout { Full, Compact, Mini }

    /// <summary>User options, stored under HKCU\Software\TaskbarMonitor.</summary>
    internal sealed class Settings
    {
        internal const string SettingsKey = @"Software\TaskbarMonitor";
        private const string AppsKey = SettingsKey + @"\Apps";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "TaskbarMonitor";

        public WidgetLayout Layout = WidgetLayout.Full;
        public bool ShowCpu = true;
        public bool ShowRam = true;
        public int IntervalSeconds = 1;
        public bool AlignLeft;
        public bool LowMemoryAlert = true;
        public bool AutoUpdate = true;

        /// <summary>Limits by exe name. Apps without limits are not listed.</summary>
        public readonly Dictionary<string, AppRule> Rules = new Dictionary<string, AppRule>(StringComparer.OrdinalIgnoreCase);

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
                s.LowMemoryAlert = !0.Equals(key.GetValue("LowMemoryAlert"));
                s.AutoUpdate = !0.Equals(key.GetValue("AutoUpdate"));
            }
            s.LoadRules();
            return s;
        }

        /// <summary>Each value is "efficiency,cpu limit", for example "1,25".</summary>
        private void LoadRules()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AppsKey))
            {
                if (key == null) return;
                foreach (string app in key.GetValueNames())
                {
                    string[] parts = (key.GetValue(app) as string ?? "").Split(',');
                    int limit;
                    if (parts.Length != 2 || !int.TryParse(parts[1], out limit)) continue;
                    var rule = new AppRule { Efficiency = parts[0] == "1", CpuLimit = Math.Max(0, Math.Min(100, limit)) };
                    if (!rule.IsEmpty) Rules[app] = rule;
                }
            }
        }

        /// <summary>The app's limits, or an empty rule. Save changes with <see cref="SetRule"/>.</summary>
        public AppRule RuleFor(string app)
        {
            AppRule rule;
            return Rules.TryGetValue(app, out rule) ? rule : new AppRule();
        }

        public void SetRule(string app, bool efficiency, int cpuLimit)
        {
            var rule = new AppRule { Efficiency = efficiency, CpuLimit = cpuLimit };
            Update(delegate
            {
                if (rule.IsEmpty) Rules.Remove(app);
                else Rules[app] = rule;
            });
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
                key.SetValue("LowMemoryAlert", LowMemoryAlert ? 1 : 0);
                key.SetValue("AutoUpdate", AutoUpdate ? 1 : 0);
            }
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AppsKey))
            {
                foreach (string app in key.GetValueNames())
                    if (!Rules.ContainsKey(app)) key.DeleteValue(app, false);
                foreach (KeyValuePair<string, AppRule> rule in Rules)
                    key.SetValue(rule.Key, (rule.Value.Efficiency ? "1," : "0,") + rule.Value.CpuLimit);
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
