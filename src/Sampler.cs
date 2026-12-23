using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TaskbarMonitor
{
    /// <summary>Reads CPU and RAM usage. Every percentage is 0-100.</summary>
    public sealed class Sampler
    {
        public const int HistoryLength = 60;
        private const int SystemProcessorPerformanceInformation = 8;

        private Native.PROCESSOR_TIMES[] previous;

        public float Cpu { get; private set; }
        public float[] Cores { get; private set; }
        public float Ram { get; private set; }
        public ulong RamUsedBytes { get; private set; }
        public ulong RamTotalBytes { get; private set; }
        public List<float> CpuHistory { get; private set; }
        public List<float> RamHistory { get; private set; }

        public Sampler()
        {
            Cores = new float[Environment.ProcessorCount];
            CpuHistory = new List<float>();
            RamHistory = new List<float>();
            previous = ReadProcessorTimes();
            ReadMemory();
        }

        /// <summary>CPU usage is the average since the previous call.</summary>
        public void Sample()
        {
            Native.PROCESSOR_TIMES[] current = ReadProcessorTimes();
            if (current != null && previous != null)
            {
                long allBusy = 0, allTotal = 0;
                for (int i = 0; i < current.Length; i++)
                {
                    long total = (current[i].KernelTime - previous[i].KernelTime)
                               + (current[i].UserTime - previous[i].UserTime);
                    long busy = total - (current[i].IdleTime - previous[i].IdleTime);
                    Cores[i] = Percent(busy, total);
                    allBusy += busy;
                    allTotal += total;
                }
                Cpu = Percent(allBusy, allTotal);
            }
            if (current != null) previous = current;

            ReadMemory();
            Push(CpuHistory, Cpu);
            Push(RamHistory, Ram);
        }

        /// <summary>Forgets the last reading, so a long pause is not averaged into the next one.</summary>
        public void Restart()
        {
            previous = ReadProcessorTimes();
        }

        private static Native.PROCESSOR_TIMES[] ReadProcessorTimes()
        {
            var times = new Native.PROCESSOR_TIMES[Environment.ProcessorCount];
            int size = Marshal.SizeOf(typeof(Native.PROCESSOR_TIMES)) * times.Length;
            int returned;
            int status = Native.NtQuerySystemInformation(SystemProcessorPerformanceInformation, times, size, out returned);
            return status == 0 ? times : null;
        }

        private void ReadMemory()
        {
            var status = new Native.MEMORYSTATUSEX();
            status.dwLength = (uint)Marshal.SizeOf(status);
            if (!Native.GlobalMemoryStatusEx(ref status)) return;
            RamTotalBytes = status.ullTotalPhys;
            RamUsedBytes = status.ullTotalPhys - status.ullAvailPhys;
            Ram = Percent((long)RamUsedBytes, (long)RamTotalBytes);
        }

        private static float Percent(long part, long whole)
        {
            if (whole <= 0) return 0;
            return Math.Max(0f, Math.Min(100f, (float)(100.0 * part / whole)));
        }

        private static void Push(List<float> history, float value)
        {
            history.Add(value);
            if (history.Count > HistoryLength) history.RemoveAt(0);
        }
    }
}
