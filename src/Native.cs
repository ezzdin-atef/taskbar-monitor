using System;
using System.Runtime.InteropServices;

namespace TaskbarMonitor
{
    internal static class Native
    {
        public const int WS_CHILD = 0x40000000;
        public const int WS_VISIBLE = 0x10000000;
        public const int WS_CLIPSIBLINGS = 0x04000000;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;

        public const int WM_MOUSEMOVE = 0x0200;
        public const int WM_LBUTTONUP = 0x0202;
        public const int WM_RBUTTONUP = 0x0205;
        public const int WM_MOUSELEAVE = 0x02A3;

        public const uint GW_HWNDPREV = 3;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int Width, Height; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TRACKMOUSEEVENT
        {
            public int cbSize;
            public int dwFlags;
            public IntPtr hwndTrack;
            public int dwHoverTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORYSTATUSEX
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile;
            public ulong ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESSOR_TIMES
        {
            // KernelTime includes IdleTime.
            public long IdleTime, KernelTime, UserTime, DpcTime, InterruptTime;
            public uint InterruptCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_POWER_THROTTLING_STATE { public uint Version, ControlMask, StateMask; }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOB_CPU_RATE { public uint ControlFlags, CpuRate; }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOB_BASIC_LIMITS
        {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass, SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOB_EXTENDED_LIMITS
        {
            public JOB_BASIC_LIMITS Basic;
            public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }

        public const uint NORMAL_PRIORITY = 0x20, BELOW_NORMAL_PRIORITY = 0x4000;
        public const uint ABOVE_NORMAL_PRIORITY = 0x8000, HIGH_PRIORITY = 0x80;

        /// <summary>Set information, query, and the two rights that joining a job requires.</summary>
        public const uint LimitAccess = 0x0200 | 0x1000 | 0x0100 | 0x0001;

        public const uint EVENT_SYSTEM_FOREGROUND = 3;

        public delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild,
            uint thread, uint time);

        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventProc callback,
            uint process, uint thread, uint flags);

        [DllImport("user32.dll")]
        public static extern bool UnhookWinEvent(IntPtr hook);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int processId);

        [DllImport("kernel32.dll")]
        public static extern IntPtr OpenProcess(uint access, bool inherit, int id);

        [DllImport("kernel32.dll")]
        public static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll")]
        public static extern uint GetPriorityClass(IntPtr process);

        [DllImport("kernel32.dll")]
        public static extern bool SetPriorityClass(IntPtr process, uint priority);

        [DllImport("kernel32.dll")]
        private static extern bool GetProcessInformation(IntPtr process, int infoClass,
            ref PROCESS_POWER_THROTTLING_STATE info, int size);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr security, string name);

        [DllImport("kernel32.dll")]
        public static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JOB_CPU_RATE info, int size);

        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JOB_EXTENDED_LIMITS info, int size);

        /// <summary>The default state (Windows decides) if it cannot be read.</summary>
        public static PROCESS_POWER_THROTTLING_STATE GetPowerThrottling(IntPtr process)
        {
            var state = new PROCESS_POWER_THROTTLING_STATE { Version = 1 };
            if (!GetProcessInformation(process, 4 /* ProcessPowerThrottling */, ref state, Marshal.SizeOf(state)))
                state = new PROCESS_POWER_THROTTLING_STATE { Version = 1 };
            return state;
        }

        public static bool SetPowerThrottling(IntPtr process, PROCESS_POWER_THROTTLING_STATE state)
        {
            return SetProcessInformation(process, 4 /* ProcessPowerThrottling */, ref state, Marshal.SizeOf(state));
        }

        /// <summary>A job that child processes do not join, so an app opened from a limited app is not limited.</summary>
        public static IntPtr CreateLimitJob()
        {
            IntPtr job = CreateJobObject(IntPtr.Zero, null);
            if (job == IntPtr.Zero) return job;
            var limits = new JOB_EXTENDED_LIMITS();
            limits.Basic.LimitFlags = 0x1000; // SILENT_BREAKAWAY_OK
            if (SetInformationJobObject(job, 9 /* ExtendedLimitInformation */, ref limits, Marshal.SizeOf(limits))) return job;
            CloseHandle(job);
            return IntPtr.Zero;
        }

        /// <summary>Caps the job at a percentage of the whole CPU; 0 removes the cap.</summary>
        public static bool SetJobCpuRate(IntPtr job, float percent)
        {
            var rate = new JOB_CPU_RATE();
            if (percent > 0)
            {
                rate.ControlFlags = 1 | 4; // ENABLE | HARD_CAP
                rate.CpuRate = (uint)Math.Max(1, Math.Min(10000, percent * 100));
            }
            return SetInformationJobObject(job, 15 /* CpuRateControlInformation */, ref rate, Marshal.SizeOf(rate));
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessInformation(IntPtr process, int infoClass,
            ref PROCESS_POWER_THROTTLING_STATE info, int size);

        /// <summary>Asks Windows to run this app on efficient cores at low clock speeds (Windows 11).</summary>
        public static void EnableEfficiencyMode()
        {
            var state = new PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = 1, StateMask = 1 };
            SetPowerThrottling(GetCurrentProcess(), state);
        }

        /// <summary>Windows 11 rounded corners; older versions ignore the request.</summary>
        public static void RoundCorners(IntPtr hwnd)
        {
            int round = 2;
            DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
        }

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hwnd, uint command);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string className, string title);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT e);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, ref SIZE size,
            IntPtr hdcSrc, ref POINT ptSrc, int crKey, ref BLENDFUNCTION blend, int flags);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr obj);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER info, uint usage,
            out IntPtr bits, IntPtr section, uint offset);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("kernel32.dll")]
        public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);

        [DllImport("ntdll.dll")]
        public static extern int NtQuerySystemInformation(int infoClass, [Out] PROCESSOR_TIMES[] info,
            int length, out int returnedLength);

        [DllImport("ntdll.dll")]
        public static extern int NtQuerySystemInformation(int infoClass, IntPtr info,
            int length, out int returnedLength);
    }
}
