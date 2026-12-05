using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace PGRDesktop.App
{
    /// <summary>Counts physical presses while the desktop app is running, including in the background.</summary>
    internal sealed class WindowsInputCounter : IDisposable
    {
        private long presses;

        public long Drain() => Interlocked.Exchange(ref presses, 0);

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const int KeyboardHook = 13;
        private const int MouseHook = 14;
        private const uint QuitMessage = 0x0012;
        private readonly HashSet<uint> heldKeys = new HashSet<uint>();
        private readonly object lifetime = new object();
        private readonly Thread thread;
        private readonly HookCallback keyboardCallback;
        private readonly HookCallback mouseCallback;
        private uint threadId;
        private bool disposed;
        private volatile bool failed;
        public bool Failed => failed;

        public WindowsInputCounter()
        {
            keyboardCallback = KeyboardInput;
            mouseCallback = MouseInput;
            thread = new Thread(Listen) { IsBackground = true, Name = "PGR Desktop input counter" };
            thread.Start();
        }

        public void Dispose()
        {
            lock (lifetime)
            {
                if (disposed)
                    return;
                disposed = true;
                if (threadId != 0)
                    PostThreadMessage(threadId, QuitMessage, UIntPtr.Zero, IntPtr.Zero);
            }
            thread.Join(500);
        }

        private void Listen()
        {
            lock (lifetime)
            {
                if (disposed)
                    return;
                PeekMessage(out _, IntPtr.Zero, 0, 0, 0);
                threadId = GetCurrentThreadId();
            }

            var module = GetModuleHandle(null);
            var keyboard = SetWindowsHookEx(KeyboardHook, keyboardCallback, module, 0);
            var mouse = SetWindowsHookEx(MouseHook, mouseCallback, module, 0);
            try
            {
                if (keyboard == IntPtr.Zero || mouse == IntPtr.Zero)
                {
                    failed = true;
                    return;
                }
                // Low-level hook callbacks are delivered to this thread's message queue.
                while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { }
            }
            finally
            {
                if (keyboard != IntPtr.Zero)
                    UnhookWindowsHookEx(keyboard);
                if (mouse != IntPtr.Zero)
                    UnhookWindowsHookEx(mouse);
                heldKeys.Clear();
                lock (lifetime)
                    threadId = 0;
            }
        }

        private IntPtr KeyboardInput(int code, IntPtr message, IntPtr data)
        {
            if (code == 0)
            {
                var flags = Marshal.ReadInt32(data, 8);
                if ((flags & 0x10) == 0) // LLKHF_INJECTED
                {
                    var key = (uint)Marshal.ReadInt32(data) << 16 |
                        (uint)Marshal.ReadInt32(data, 4) << 1 | (uint)(flags & 1);
                    if ((flags & 0x80) != 0)
                        heldKeys.Remove(key);
                    else if (heldKeys.Add(key))
                        Interlocked.Increment(ref presses);
                }
            }
            return CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        private IntPtr MouseInput(int code, IntPtr message, IntPtr data)
        {
            if (code == 0 && (Marshal.ReadInt32(data, 12) & 1) == 0) // LLMHF_INJECTED
            {
                switch (message.ToInt32())
                {
                    case 0x0201: // WM_LBUTTONDOWN
                    case 0x0204: // WM_RBUTTONDOWN
                    case 0x0207: // WM_MBUTTONDOWN
                    case 0x020B: // WM_XBUTTONDOWN
                        Interlocked.Increment(ref presses);
                        break;
                }
            }
            return CallNextHookEx(IntPtr.Zero, code, message, data);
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

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SetWindowsHookEx(int id, HookCallback callback, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool PeekMessage(out Message message, IntPtr window, uint min, uint max, uint remove);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetMessage(out Message message, IntPtr window, uint min, uint max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool PostThreadMessage(uint thread, uint message, UIntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string name);
#else
        public bool Failed => false;
        public void Dispose() { }
#endif
    }
}
