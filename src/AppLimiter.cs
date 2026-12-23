using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TaskbarMonitor
{
    /// <summary>What the user chose for one app.</summary>
    internal sealed class AppRule
    {
        public bool Efficiency;
        public int CpuLimit; // percent of the whole CPU; 0 is off

        public bool IsEmpty { get { return !Efficiency && CpuLimit == 0; } }
    }

    /// <summary>
    /// Applies the rules to running processes and undoes them again. Memory is never capped:
    /// Windows can only do that by paging the app out or failing its allocations.
    /// </summary>
    internal sealed class AppLimiter : IDisposable
    {
        private const string WebView = "msedgewebview2.exe";

        // Slowing these down makes Windows itself lag, whatever else is running.
        private static readonly HashSet<string> Protected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer.exe", "dwm.exe", "csrss.exe", "winlogon.exe", "LogonUI.exe", "sihost.exe", "svchost.exe",
            "ctfmon.exe", "taskhostw.exe", "fontdrvhost.exe", "conhost.exe", "RuntimeBroker.exe", "Taskmgr.exe",
            "ApplicationFrameHost.exe", "ShellExperienceHost.exe", "ShellHost.exe", "StartMenuExperienceHost.exe",
            "SearchHost.exe", "TextInputHost.exe", "TaskbarMonitor.exe",
            Path.GetFileName(Application.ExecutablePath) // the portable version can have any name
        };

        private sealed class Target
        {
            public IntPtr Process, Job;
            public long CreateTime;
            public bool IsSlowed, JobFailed;
            public uint OriginalPriority; // 0 when the priority was not changed
            public Native.PROCESS_POWER_THROTTLING_STATE OriginalPower;
            public float CpuRate;
        }

        private readonly AppSampler apps;
        private readonly Settings settings;
        private readonly Dictionary<int, Target> targets = new Dictionary<int, Target>();

        public AppLimiter(AppSampler apps, Settings settings)
        {
            this.apps = apps;
            this.settings = settings;
        }

        public static bool CanLimit(string app)
        {
            return !Protected.Contains(app);
        }

        /// <summary>Processes of this app that Windows did not let us change.</summary>
        public int CountBlocked(string app)
        {
            AppRule rule = settings.RuleFor(app);
            if (rule.IsEmpty) return 0;
            return apps.Processes.Values.Count(p =>
            {
                Target t;
                return IsNamed(p, app) && targets.TryGetValue(p.Id, out t)
                    && (t.Process == IntPtr.Zero || (rule.CpuLimit > 0 && t.JobFailed));
            });
        }

        /// <summary>Brings every process in the latest reading in line with the rules.</summary>
        public void Apply()
        {
            if (settings.Rules.Count == 0 && targets.Count == 0) return;
            Apply(ForegroundApp());
        }

        internal void Apply(string foreground)
        {
            ForgetExited();
            foreach (IGrouping<string, ProcessUsage> app in
                apps.Processes.Values.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
            {
                AppRule rule = CanLimit(app.Key) ? settings.RuleFor(app.Key) : new AppRule();
                List<ProcessUsage> processes = app.ToList();
                float total = processes.Sum(p => p.Cpu);

                foreach (ProcessUsage p in processes)
                {
                    Target t;
                    if (!targets.TryGetValue(p.Id, out t))
                    {
                        if (rule.IsEmpty) continue;
                        t = new Target
                        {
                            CreateTime = p.CreateTime,
                            Process = Native.OpenProcess(Native.LimitAccess, false, p.Id)
                        };
                        targets[p.Id] = t;
                    }
                    if (t.Process == IntPtr.Zero) continue;

                    if (rule.Efficiency && !IsInUse(p, foreground)) Slow(t);
                    else Restore(t);
                    SetCpuRate(t, Share(rule.CpuLimit, p.Cpu, total, processes.Count));
                }
            }
        }

        /// <summary>
        /// Splits the app's CPU limit over its processes. They cannot share one Windows job, because
        /// browsers already keep each tab in a job of its own.
        /// </summary>
        internal static float Share(float limit, float cpu, float total, int count)
        {
            // Well under the limit: let any one process use all of it.
            if (limit <= 0 || total < limit * 0.7f) return limit;
            // Otherwise split by use, keeping a tenth for processes that are just waking up.
            float reserve = limit * 0.1f;
            return limit * (cpu + reserve / count) / (total + reserve);
        }

        /// <summary>Undoes everything. Limits would otherwise outlive this app.</summary>
        public void Dispose()
        {
            foreach (Target t in targets.Values)
            {
                if (t.Process != IntPtr.Zero)
                {
                    Restore(t);
                    SetCpuRate(t, 0);
                }
                Close(t);
            }
            targets.Clear();
        }

        // ---- Efficiency mode ----

        private static void Slow(Target t)
        {
            var slowed = new Native.PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = 1, StateMask = 1 };
            Native.PROCESS_POWER_THROTTLING_STATE power = Native.GetPowerThrottling(t.Process);
            // Checked every time because browsers change these on their own; keep their latest choice.
            if (!t.IsSlowed || (power.StateMask & 1) == 0)
            {
                t.OriginalPower = power;
                Native.SetPowerThrottling(t.Process, slowed);
            }

            uint priority = Native.GetPriorityClass(t.Process);
            if (priority == Native.NORMAL_PRIORITY || priority == Native.ABOVE_NORMAL_PRIORITY
                || priority == Native.HIGH_PRIORITY)
            {
                if (Native.SetPriorityClass(t.Process, Native.BELOW_NORMAL_PRIORITY)) t.OriginalPriority = priority;
            }
            t.IsSlowed = true;
        }

        private static void Restore(Target t)
        {
            if (!t.IsSlowed) return;
            Native.SetPowerThrottling(t.Process, t.OriginalPower);
            if (t.OriginalPriority != 0 && Native.GetPriorityClass(t.Process) == Native.BELOW_NORMAL_PRIORITY)
                Native.SetPriorityClass(t.Process, t.OriginalPriority);
            t.OriginalPriority = 0;
            t.IsSlowed = false;
        }

        // ---- CPU limit ----

        private static void SetCpuRate(Target t, float percent)
        {
            if (t.JobFailed || percent == t.CpuRate) return;
            if (percent > 0 && t.CpuRate > 0 && Math.Abs(percent - t.CpuRate) < t.CpuRate * 0.02f) return;
            if (t.Job == IntPtr.Zero)
            {
                // A process can never leave a job, so this one is kept and reused.
                t.Job = Native.CreateLimitJob();
                if (t.Job == IntPtr.Zero || !Native.AssignProcessToJobObject(t.Job, t.Process))
                {
                    t.JobFailed = true;
                    return;
                }
            }
            if (Native.SetJobCpuRate(t.Job, percent)) t.CpuRate = percent;
        }

        // ---- Processes ----

        private void ForgetExited()
        {
            foreach (int id in targets.Keys.ToList())
            {
                ProcessUsage p;
                if (apps.Processes.TryGetValue(id, out p) && p.CreateTime == targets[id].CreateTime) continue;
                Close(targets[id]);
                targets.Remove(id);
            }
        }

        private static void Close(Target t)
        {
            if (t.Job != IntPtr.Zero) Native.CloseHandle(t.Job);
            if (t.Process != IntPtr.Zero) Native.CloseHandle(t.Process);
        }

        private string ForegroundApp()
        {
            int id;
            Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out id);
            ProcessUsage p;
            return apps.Processes.TryGetValue(id, out p) ? p.Name : null;
        }

        private bool IsInUse(ProcessUsage p, string foreground)
        {
            if (foreground == null) return false;
            // WebView2 draws inside other apps' windows, so it is in use when its host is.
            ProcessUsage parent;
            for (int depth = 0; depth < 4 && IsNamed(p, WebView)
                && apps.Processes.TryGetValue(p.ParentId, out parent); depth++) p = parent;
            return IsNamed(p, foreground);
        }

        private static bool IsNamed(ProcessUsage p, string app)
        {
            return p.Name.Equals(app, StringComparison.OrdinalIgnoreCase);
        }
    }
}
