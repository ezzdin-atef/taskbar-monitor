using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TaskbarMonitor
{
    internal enum UpdateState { Idle, Checking, UpToDate, Available, Installing, Failed }

    /// <summary>
    /// Installs new GitHub releases. An installed copy runs the new installer silently; a portable copy
    /// replaces its own exe. With automatic updates off, it only goes online when the user asks.
    /// Create and use it on the UI thread.
    /// </summary>
    internal sealed class Updater : IDisposable
    {
        private const string LastCheckValue = "LastUpdateCheck";
        // The version last handed over for installing. If it is still newer than this one at the next
        // check, installing it failed, and trying again by itself would restart the app over and over.
        private const string AttemptValue = "UpdateAttempt";
        private const int MaxDownload = 32 * 1024 * 1024;
        private const int Soon = BuildInfo.FirstCheckSeconds * 1000, Hourly = 60 * 60 * 1000;
        private static readonly TimeSpan CheckEvery = TimeSpan.FromHours(6);

        private static readonly string InstalledPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "TaskbarMonitor", "TaskbarMonitor.exe"); // same as in the installer
        private static readonly string DownloadFolder = Path.Combine(Path.GetTempPath(), "TaskbarMonitor-Update");

        private readonly Settings settings;
        private readonly Func<bool> isInUse;
        private readonly Action exit;
        private readonly Timer timer = new Timer();
        private readonly Notification notification = new Notification();
        private bool saidItFailed, isDisposed;

        /// <param name="isInUse">True while the panel or menu is open, so an update does not close it.</param>
        /// <param name="exit">Exits the app so the new version can take over.</param>
        public Updater(Settings settings, Func<bool> isInUse, Action exit)
        {
            this.settings = settings;
            this.isInUse = isInUse;
            this.exit = exit;
            timer.Tick += delegate { Tick(); };
            Resume();
            AnnounceUpdate();
        }

        public event Action Changed;

        public UpdateState State { get; private set; }

        /// <summary>The newest release, once a check has found one that is newer than this version.</summary>
        public Version NewVersion { get; private set; }

        public static Version CurrentVersion
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return new Version(v.Major, v.Minor, v.Build);
            }
        }

        private bool IsWorking { get { return State == UpdateState.Checking || State == UpdateState.Installing; } }

        public void Pause()
        {
            timer.Stop();
        }

        public void Resume()
        {
            timer.Interval = Soon;
            timer.Start();
        }

        // ---- Asked for by the user ----

        public async void Check()
        {
            if (IsWorking) return;
            await FindUpdate();
        }

        public async void Install()
        {
            if (IsWorking || NewVersion == null) return;
            await InstallUpdate(false);
        }

        // ---- Automatic ----

        private async void Tick()
        {
            timer.Interval = Hourly;
            DeleteLeftovers();
            if (!settings.AutoUpdate || IsWorking || !IsCheckDue()) return;
            if (isInUse())
            {
                timer.Interval = Soon;
                return;
            }
            if (!await FindUpdate() || !settings.AutoUpdate) return;

            if (NewVersion.ToString().Equals(ReadValue(AttemptValue)))
            {
                if (saidItFailed) return;
                saidItFailed = true;
                Announce("Taskbar Monitor " + NewVersion + " is available",
                    "It could not be installed automatically. Click to download it.", NewVersion);
                return;
            }
            await InstallUpdate(true);
        }

        private static bool IsCheckDue()
        {
            long ticks;
            if (!long.TryParse(ReadValue(LastCheckValue), out ticks)) return true;
            long elapsed = DateTime.UtcNow.Ticks - ticks;
            return elapsed < 0 || elapsed >= CheckEvery.Ticks; // negative after the clock was set back
        }

        /// <summary>After an update, says so once.</summary>
        private void AnnounceUpdate()
        {
            Version attempt;
            if (!Version.TryParse(ReadValue(AttemptValue), out attempt) || attempt > CurrentVersion) return;
            WriteValue(AttemptValue, null);
            if (attempt == CurrentVersion)
                Announce("Taskbar Monitor was updated", "You now have version " + attempt + ". Click to see what is new.", attempt);
        }

        private void Announce(string title, string text, Version version)
        {
            using (Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                notification.Show(icon, title, text, delegate { OpenReleasePage(version); });
        }

        private static void OpenReleasePage(Version version)
        {
            try
            {
                using (Process.Start(new ProcessStartInfo(BuildInfo.Releases + "/tag/v" + version) { UseShellExecute = true })) { }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // No browser is set up.
            }
        }

        // ---- Steps ----
        // An update problem of any kind must not take the monitor down with it, so both catch everything.

        private async Task<bool> FindUpdate()
        {
            SetState(UpdateState.Checking);
            try
            {
                Version latest = await Task.Run(() => FetchLatestVersion());
                WriteValue(LastCheckValue, DateTime.UtcNow.Ticks.ToString());
                NewVersion = latest > CurrentVersion ? latest : null;
                SetState(NewVersion != null ? UpdateState.Available : UpdateState.UpToDate);
                return NewVersion != null;
            }
            catch (Exception e)
            {
                Trace.WriteLine("Update check failed: " + e);
                NewVersion = null;
                SetState(UpdateState.Failed);
                return false;
            }
        }

        private async Task InstallUpdate(bool isAutomatic)
        {
            Version version = NewVersion;
            SetState(UpdateState.Installing);
            try
            {
                bool isInstalled = string.Equals(Application.ExecutablePath, InstalledPath, StringComparison.OrdinalIgnoreCase);
                string name = (isInstalled ? "TaskbarMonitor-Setup-" : "TaskbarMonitor-Portable-") + version + ".exe";
                byte[] file = await Task.Run(() => FetchVerified(version, name));
                if (isDisposed) return;
                if (isAutomatic && (isInUse() || !settings.AutoUpdate))
                {
                    // Opened or switched off during the download. Look again shortly.
                    WriteValue(LastCheckValue, null);
                    timer.Interval = Soon;
                    SetState(UpdateState.Available);
                    return;
                }

                if (isInstalled) await RunInstaller(version, file);
                else ReplacePortable(version, file);
            }
            catch (Exception e)
            {
                Trace.WriteLine("Update failed: " + e);
                SetState(UpdateState.Failed);
            }
        }

        /// <summary>The installer closes this app, replaces it and starts it again.</summary>
        private static async Task RunInstaller(Version version, byte[] file)
        {
            Directory.CreateDirectory(DownloadFolder);
            string path = Path.Combine(DownloadFolder, "TaskbarMonitor-Setup.exe");
            File.WriteAllBytes(path, file);
            WriteValue(AttemptValue, version.ToString());
            using (Process setup = Process.Start(new ProcessStartInfo(path, "/silent") { UseShellExecute = false }))
            {
                await Task.Run(() => setup.WaitForExit());
                // Normally this app has been closed by now.
                throw new InvalidOperationException("The installer ended with code " + setup.ExitCode + ".");
            }
        }

        /// <summary>
        /// A running exe cannot be overwritten, but it can be renamed out of the way. The new version keeps
        /// the old file name, even one with a version in it, so shortcuts and Start with Windows still work.
        /// </summary>
        private void ReplacePortable(Version version, byte[] file)
        {
            string path = Application.ExecutablePath, fresh = path + ".new", old = path + ".old";
            File.WriteAllBytes(fresh, file); // fails here, changing nothing, if the folder is read-only
            File.Delete(old);
            WriteValue(AttemptValue, version.ToString());
            File.Move(path, old);
            try
            {
                File.Move(fresh, path);
                using (Process.Start(new ProcessStartInfo(path, Program.UpdatedOption) { UseShellExecute = false })) { }
            }
            catch
            {
                File.Delete(path);
                File.Move(old, path);
                throw;
            }
            exit();
        }

        /// <summary>Files that were still in use when the new version started.</summary>
        private static void DeleteLeftovers()
        {
            try
            {
                File.Delete(Application.ExecutablePath + ".old");
                File.Delete(Application.ExecutablePath + ".new");
                if (Directory.Exists(DownloadFolder)) Directory.Delete(DownloadFolder, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void SetState(UpdateState state)
        {
            if (isDisposed) return;
            State = state;
            if (Changed != null) Changed();
        }

        // ---- Download (runs in the background) ----

        /// <summary>
        /// GitHub redirects releases/latest to the newest release's page, whose address ends in its tag.
        /// Unlike the GitHub API, this has no hourly limit per IP address and needs no JSON parser.
        /// </summary>
        private static Version FetchLatestVersion()
        {
            HttpWebRequest request = CreateRequest(BuildInfo.Releases + "/latest");
            request.Method = "HEAD";
            using (WebResponse response = request.GetResponse())
            {
                string tag = response.ResponseUri.Segments[response.ResponseUri.Segments.Length - 1];
                Version version;
                if (!tag.StartsWith("v") || !Version.TryParse(tag.Substring(1), out version)
                    || version.Build < 0 || version.Revision >= 0)
                    throw new InvalidDataException("Not a release tag: " + tag);
                return version;
            }
        }

        /// <summary>
        /// Downloads a release file and checks it against the release's SHA256SUMS.txt, which must be signed
        /// with the private half of the update key. The checksum alone would not stop someone who can change
        /// the release. File names include the version, so an old signed release cannot pass for a new one.
        /// </summary>
        private static byte[] FetchVerified(Version version, string name)
        {
            string folder = BuildInfo.Releases + "/download/v" + version + "/";
            byte[] sums = Fetch(folder + "SHA256SUMS.txt");
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.FromXmlString(BuildInfo.UpdateKey);
                if (!rsa.VerifyData(sums, "SHA256", Fetch(folder + "SHA256SUMS.txt.sig")))
                    throw new InvalidDataException("The release is not signed with the update key.");
            }
            string expected = FindHash(Encoding.ASCII.GetString(sums), name);
            byte[] file = Fetch(folder + name);
            using (SHA256 sha = SHA256.Create())
            {
                string actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
                if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(name + " does not match its checksum.");
            }
            return file;
        }

        /// <summary>Each line is a hash, a space, a space or asterisk, and the file name.</summary>
        private static string FindHash(string sums, string name)
        {
            foreach (string line in sums.Split('\n'))
            {
                string[] parts = line.Trim().Split(new[] { ' ' }, 2);
                if (parts.Length == 2 && parts[1].TrimStart(' ', '*') == name) return parts[0];
            }
            throw new InvalidDataException("No checksum for " + name + ".");
        }

        private static byte[] Fetch(string url)
        {
            using (WebResponse response = CreateRequest(url).GetResponse())
            using (Stream body = response.GetResponseStream())
            using (var result = new MemoryStream())
            {
                if (response.ResponseUri.Scheme != new Uri(url).Scheme)
                    throw new InvalidDataException("Redirected away from a secure connection.");
                var buffer = new byte[16 * 1024];
                int read;
                while ((read = body.Read(buffer, 0, buffer.Length)) > 0)
                {
                    result.Write(buffer, 0, read);
                    if (result.Length > MaxDownload) throw new InvalidDataException("The download is too large.");
                }
                return result.ToArray();
            }
        }

        private static HttpWebRequest CreateRequest(string url)
        {
            // Apps built with this compiler otherwise default to old protocols that GitHub refuses.
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "TaskbarMonitor";
            request.Timeout = request.ReadWriteTimeout = 30000;
            request.KeepAlive = false;
            return request;
        }

        // ---- Registry ----

        private static string ReadValue(string name)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Settings.SettingsKey))
                return key == null ? null : key.GetValue(name) as string;
        }

        private static void WriteValue(string name, string value)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Settings.SettingsKey))
            {
                if (value == null) key.DeleteValue(name, false);
                else key.SetValue(name, value);
            }
        }

        public void Dispose()
        {
            isDisposed = true;
            timer.Dispose();
            notification.Dispose();
        }
    }
}
