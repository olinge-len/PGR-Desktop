using System;
using System.Threading;

namespace PGRDesktop.App
{
    /// <summary>
    /// Process-wide single instance gate backed by a named mutex.
    /// The editor does not use this guard (see <see cref="AppShell"/>), so PlayMode tests are unaffected.
    /// </summary>
    public sealed class SingleInstanceGuard : IDisposable
    {
        private Mutex mutex;

        public SingleInstanceGuard(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("A mutex name is required.", nameof(name));
            }

            mutex = new Mutex(initiallyOwned: true, name, out var createdNew);
            IsOwner = createdNew;
        }

        /// <summary>True when this process created the mutex, meaning no other instance is running.</summary>
        public bool IsOwner { get; }

        public void Dispose()
        {
            if (mutex == null)
            {
                return;
            }

            if (IsOwner)
            {
                try
                {
                    mutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // The mutex was already released or abandoned; nothing to do.
                }
            }

            mutex.Dispose();
            mutex = null;
        }
    }
}
