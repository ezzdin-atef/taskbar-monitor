using System;
using System.Threading;

namespace TaskbarMonitor
{
    /// <summary>
    /// Lets the installer close the running app properly. Killing it instead would leave the
    /// limits it placed on other apps in force.
    /// </summary>
    internal sealed class ExitSignal : IDisposable
    {
        private const string Name = @"Local\TaskbarMonitor.Exit";

        private readonly EventWaitHandle signal = new EventWaitHandle(false, EventResetMode.AutoReset, Name);
        private readonly RegisteredWaitHandle registration;

        /// <summary>Create on the UI thread; <paramref name="exit"/> runs there too.</summary>
        public ExitSignal(Action exit)
        {
            SynchronizationContext ui = SynchronizationContext.Current;
            registration = ThreadPool.RegisterWaitForSingleObject(signal,
                delegate { ui.Post(delegate { exit(); }, null); }, null, Timeout.Infinite, true);
        }

        /// <summary>Asks a running copy to exit. False if none is listening.</summary>
        public static bool Send()
        {
            EventWaitHandle running;
            if (!EventWaitHandle.TryOpenExisting(Name, out running)) return false;
            using (running) return running.Set();
        }

        public void Dispose()
        {
            registration.Unregister(null);
            signal.Dispose();
        }
    }
}
