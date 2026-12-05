using PGRDesktop.App;
using UnityEngine;

namespace PGRDesktop.Home
{
    public sealed partial class HomeUIController
    {
        private bool miniDockEnabled;
        private WindowsMiniDock nativeDock;
        private WindowsDesktopHotkey miniDockHotkey;

        internal void SetMiniDockLayout(bool enabled)
        {
            miniDockEnabled = enabled;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (!Application.isBatchMode && nativeDock == null && enabled)
            {
                nativeDock = new WindowsMiniDock(ShowMessage);
            }
            nativeDock?.SetEnabled(enabled);
            if (enabled && !Application.isBatchMode)
            {
                miniDockHotkey ??= new WindowsDesktopHotkey();
            }
            else
            {
                miniDockHotkey?.Dispose();
                miniDockHotkey = null;
            }
#endif
            RefreshOverlayState();
        }

        private void UpdateMiniDock()
        {
            nativeDock?.Update();
        }

        private void OpenNativeDockSettings()
        {
            if (nativeDock != null)
            {
                nativeDock.OpenSettings();
            }
        }

        private void ReleaseNativeDock()
        {
            miniDockHotkey?.Dispose();
            nativeDock?.Dispose();
        }
    }
}
