using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace TaskbarMonitor.Setup
{
    /// <summary>
    /// Taskbar Monitor setup. Options: /uninstall removes the app, /silent shows no window.
    /// Exit codes: 0 success, 1 failure.
    /// </summary>
    internal static class SetupProgram
    {
        [STAThread]
        private static int Main(string[] args)
        {
            var options = new HashSet<string>(args, StringComparer.OrdinalIgnoreCase);
            bool uninstall = options.Contains("/uninstall") || Installer.IsUninstaller;

            if (options.Contains("/silent")) return RunSilently(uninstall);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var form = new SetupForm(uninstall))
            {
                Application.Run(form);
                return form.Succeeded ? 0 : 1;
            }
        }

        private static int RunSilently(bool uninstall)
        {
            try
            {
                if (uninstall)
                {
                    Installer.Uninstall(false);
                    Installer.DeleteSelfAfterExit();
                }
                else
                {
                    // An update keeps the choices made before; a first install adds only the shortcut.
                    bool isUpdate = Installer.InstalledVersion != null;
                    Installer.Install(Installer.StartsWithWindows, !isUpdate || Installer.HasShortcut);
                    Installer.LaunchApp();
                }
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e.Message);
                if (!uninstall) Installer.RelaunchClosedApp();
                return 1;
            }
        }
    }
}
