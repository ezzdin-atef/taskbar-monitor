using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarMonitor.Setup
{
    /// <summary>
    /// Installs for the current user only, so no administrator rights are needed.
    /// Failures the user can act on are thrown as <see cref="SetupException"/>.
    /// </summary>
    internal static class Installer
    {
        public const string AppName = "Taskbar Monitor";
        private const string ProcessName = "TaskbarMonitor";
        private const string InstanceMutex = @"Local\TaskbarMonitor.SingleInstance"; // held by the running app
        private const string SettingsKey = @"Software\TaskbarMonitor";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "TaskbarMonitor"; // the same entry the app's own setting uses
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\TaskbarMonitor";

        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "TaskbarMonitor");
        private static readonly string AppPath = Path.Combine(Folder, "TaskbarMonitor.exe");
        private static readonly string NewAppPath = AppPath + ".new";
        private static readonly string UninstallerPath = Path.Combine(Folder, "Uninstall.exe");
        private static readonly string ShortcutPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");

        private static bool closedApp;

        public static string Version
        {
            get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); }
        }

        /// <summary>The installed version, or null.</summary>
        public static string InstalledVersion
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallKey))
                    return key == null || !File.Exists(AppPath) ? null : key.GetValue("DisplayVersion") as string;
            }
        }

        public static bool IsUninstaller
        {
            get { return SamePath(Application.ExecutablePath, UninstallerPath); }
        }

        public static bool StartsWithWindows
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue(RunName) != null;
            }
        }

        public static bool HasShortcut { get { return File.Exists(ShortcutPath); } }

        public static void Install(bool startWithWindows, bool shortcut)
        {
            CloseRunningApp();

            Directory.CreateDirectory(Folder);
            // Written next to the old exe first, so running out of disk space cannot leave a broken app.
            using (Stream app = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.exe"))
            using (FileStream file = File.Create(NewAppPath))
                app.CopyTo(file);
            if (File.Exists(AppPath)) File.Replace(NewAppPath, AppPath, null);
            else File.Move(NewAppPath, AppPath);
            if (!IsUninstaller) File.Copy(Application.ExecutablePath, UninstallerPath, true);

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (startWithWindows) key.SetValue(RunName, Quote(AppPath));
                else key.DeleteValue(RunName, false);
            }
            if (shortcut) CreateShortcut();
            else File.Delete(ShortcutPath);

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", AppName);
                key.SetValue("DisplayVersion", Version);
                key.SetValue("DisplayIcon", AppPath);
                key.SetValue("Publisher", "Ezzdin Atef");
                key.SetValue("URLInfoAbout", "https://github.com/ezzdin-atef/taskbar-monitor");
                key.SetValue("InstallLocation", Folder);
                key.SetValue("UninstallString", Quote(UninstallerPath) + " /uninstall");
                key.SetValue("QuietUninstallString", Quote(UninstallerPath) + " /uninstall /silent");
                key.SetValue("EstimatedSize",
                    (int)((new FileInfo(AppPath).Length + new FileInfo(UninstallerPath).Length) / 1024));
                key.SetValue("NoModify", 1);
                key.SetValue("NoRepair", 1);
            }
        }

        public static void Uninstall(bool removeSettings)
        {
            CloseRunningApp();

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                // A portable copy elsewhere may own this entry; leave that one alone.
                if (Quote(AppPath).Equals(key.GetValue(RunName))) key.DeleteValue(RunName, false);
            }
            File.Delete(ShortcutPath);
            File.Delete(AppPath);
            File.Delete(NewAppPath);
            if (removeSettings) Registry.CurrentUser.DeleteSubKeyTree(SettingsKey, false);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        }

        /// <summary>
        /// Removes the uninstaller and its folder once this program has ended, since a running exe
        /// cannot delete itself. rmdir without /s only removes the folder if nothing else is in it.
        /// </summary>
        public static void DeleteSelfAfterExit()
        {
            if (!IsUninstaller)
            {
                File.Delete(UninstallerPath);
                if (Directory.Exists(Folder) && Directory.GetFileSystemEntries(Folder).Length == 0) Directory.Delete(Folder);
                return;
            }
            string command = string.Format("/d /c ping -n 3 127.0.0.1 >nul & del \"{0}\" & rmdir \"{1}\"", UninstallerPath, Folder);
            using (Process.Start(new ProcessStartInfo("cmd.exe", command)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WorkingDirectory = Path.GetTempPath()
            })) { }
        }

        /// <summary>After a failed update, brings back the app that was closed for it.</summary>
        public static void RelaunchClosedApp()
        {
            if (closedApp && File.Exists(AppPath)) LaunchApp();
        }

        public static void LaunchApp()
        {
            using (Process.Start(new ProcessStartInfo(AppPath) { UseShellExecute = false, WorkingDirectory = Folder })) { }
        }

        /// <summary>
        /// Asks a running copy to exit and waits for it. It is never killed: the limits it places on
        /// other apps are only lifted when it exits normally.
        /// </summary>
        private static void CloseRunningApp()
        {
            if (!IsAppRunning()) return;
            if (ExitSignal.Send())
            {
                for (int i = 0; i < 50 && IsAppRunning(); i++) Thread.Sleep(100);
                closedApp = !IsAppRunning();
                if (closedApp) return;
            }
            throw new SetupException("Taskbar Monitor is still running. Right-click it in the taskbar, choose Exit, then try again.");
        }

        private static bool IsAppRunning()
        {
            // Finds the portable version too, whatever its file is called.
            Mutex instance;
            if (Mutex.TryOpenExisting(InstanceMutex, out instance))
            {
                instance.Dispose();
                return true;
            }
            // The installed exe stays locked until its process has fully ended.
            int session = Process.GetCurrentProcess().SessionId;
            bool running = false;
            foreach (Process p in Process.GetProcessesByName(ProcessName))
                using (p) running |= p.SessionId == session;
            return running;
        }

        private static void CreateShortcut()
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(ShortcutPath);
            link.TargetPath = AppPath;
            link.WorkingDirectory = Folder;
            link.Description = "Live CPU and memory usage in the taskbar";
            link.Save();
        }

        private static string Quote(string path) { return "\"" + path + "\""; }

        private static bool SamePath(string a, string b)
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class SetupException : Exception
    {
        public SetupException(string message) : base(message) { }
    }
}
