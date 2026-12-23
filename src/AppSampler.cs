using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace TaskbarMonitor
{
    internal sealed class ProcessUsage
    {
        public int Id, ParentId;
        public long CreateTime, CpuTime, MemoryBytes;
        public string Name;
        public float Cpu;
    }

    /// <summary>All processes that share one exe name, such as every Chrome tab.</summary>
    internal sealed class AppUsage
    {
        public string Name;
        public int Processes;
        public long MemoryBytes;
        public float Cpu;
    }

    /// <summary>
    /// Reads CPU and memory per process for the signed-in user. One system call covers every
    /// process, and it only runs when the panel or a limit needs it.
    /// </summary>
    internal sealed class AppSampler
    {
        private const int SystemProcessInformation = 5;
        private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);
        private const double MaxBaselineSeconds = 15;

        private readonly int session = Process.GetCurrentProcess().SessionId;
        private readonly Stopwatch clock = new Stopwatch();
        private byte[] buffer = new byte[1024 * 1024];

        /// <summary>Running processes by id.</summary>
        public Dictionary<int, ProcessUsage> Processes { get; private set; }
        public List<AppUsage> Apps { get; private set; }

        /// <summary>False until two readings close together exist to compare.</summary>
        public bool HasCpu { get; private set; }

        public AppSampler()
        {
            Processes = new Dictionary<int, ProcessUsage>();
            Apps = new List<AppUsage>();
        }

        public void Sample()
        {
            Dictionary<int, ProcessUsage> current = Read();
            if (current == null) return;

            double seconds = clock.Elapsed.TotalSeconds;
            HasCpu = clock.IsRunning && seconds > 0 && seconds < MaxBaselineSeconds;
            clock.Restart();
            if (HasCpu)
            {
                double available = seconds * TimeSpan.TicksPerSecond * Environment.ProcessorCount;
                foreach (ProcessUsage p in current.Values)
                {
                    ProcessUsage old;
                    if (Processes.TryGetValue(p.Id, out old) && old.CreateTime == p.CreateTime)
                        p.Cpu = (float)Math.Max(0, Math.Min(100, 100.0 * (p.CpuTime - old.CpuTime) / available));
                }
            }

            Processes = current;
            Apps = current.Values
                .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => new AppUsage
                {
                    Name = g.Key,
                    Processes = g.Count(),
                    MemoryBytes = g.Sum(p => p.MemoryBytes),
                    Cpu = Math.Min(100f, g.Sum(p => p.Cpu))
                }).ToList();
        }

        public AppUsage Find(string name)
        {
            return Apps.Find(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        private Dictionary<int, ProcessUsage> Read()
        {
            while (true)
            {
                GCHandle pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                try
                {
                    int needed;
                    int status = Native.NtQuerySystemInformation(SystemProcessInformation,
                        pin.AddrOfPinnedObject(), buffer.Length, out needed);
                    if (status == 0) return Parse(pin.AddrOfPinnedObject());
                    if (status != StatusInfoLengthMismatch) return null;
                    // Leave room for processes that start before the next try.
                    buffer = new byte[Math.Max(needed, buffer.Length) + 256 * 1024];
                }
                finally
                {
                    pin.Free();
                }
            }
        }

        /// <summary>Walks SYSTEM_PROCESS_INFORMATION records; offsets are for 64-bit Windows.</summary>
        private Dictionary<int, ProcessUsage> Parse(IntPtr entry)
        {
            var found = new Dictionary<int, ProcessUsage>();
            while (true)
            {
                int next = Marshal.ReadInt32(entry, 0);
                // An exited process that something still has open is listed with no threads.
                bool isRunning = Marshal.ReadInt32(entry, 4) > 0;
                IntPtr name = Marshal.ReadIntPtr(entry, 64);
                if (isRunning && name != IntPtr.Zero && Marshal.ReadInt32(entry, 100) == session)
                {
                    var p = new ProcessUsage
                    {
                        MemoryBytes = Marshal.ReadInt64(entry, 8), // private working set, as in Task Manager
                        CreateTime = Marshal.ReadInt64(entry, 32),
                        CpuTime = Marshal.ReadInt64(entry, 40) + Marshal.ReadInt64(entry, 48),
                        Name = Marshal.PtrToStringUni(name, Marshal.ReadInt16(entry, 56) / 2),
                        Id = (int)Marshal.ReadInt64(entry, 80),
                        ParentId = (int)Marshal.ReadInt64(entry, 88)
                    };
                    found[p.Id] = p;
                }
                if (next == 0) return found;
                entry = IntPtr.Add(entry, next);
            }
        }
    }
}
