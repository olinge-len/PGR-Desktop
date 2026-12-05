using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace PGRDesktop.App
{
    internal sealed class WindowsDesktopHotkey : IDisposable
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const int HotkeyId = 1;
        private const uint HotkeyMessage = 0x0312;
        private const uint ControlAltNoRepeat = 0x4003;
        private const uint KeyP = 0x50;
        private const uint RemoveMessage = 1;

        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly Thread listener;
        private volatile bool unavailable;

        public WindowsDesktopHotkey()
        {
            listener = new Thread(Listen) { IsBackground = true, Name = "PGR Desktop return hotkey" };
            listener.Start();
        }

        public bool Unavailable => unavailable;

        private void Listen()
        {
            // A thread-owned hotkey keeps Unity's player message pump from consuming WM_HOTKEY.
            if (!RegisterHotKey(IntPtr.Zero, HotkeyId, ControlAltNoRepeat, KeyP))
            {
                unavailable = true;
                return;
            }
            try
            {
                while (!stop.WaitOne(40))
                {
                    if (PeekMessage(out var message, IntPtr.Zero, HotkeyMessage, HotkeyMessage, RemoveMessage) &&
                        message.WParam == new UIntPtr(HotkeyId))
                    {
                        WindowsMiniDock.ActivateDesktopWindow();
                    }
                }
            }
            finally
            {
                UnregisterHotKey(IntPtr.Zero, HotkeyId);
            }
        }

        public void Dispose()
        {
            stop.Set();
            listener.Join();
            stop.Dispose();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Message
        {
            public IntPtr Window;
            public uint Id;
            public UIntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public int X;
            public int Y;
            public uint Private;
        }

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PeekMessage(out Message message, IntPtr window, uint min, uint max, uint remove);
#else
        public bool Unavailable => false;
        public void Dispose() { }
#endif
    }
}
