using PGRDesktop.App;
using UnityEngine;

namespace PGRDesktop.Home
{
    public sealed partial class HomeUIController
    {
        private bool miniDockEnabled;
        private WindowsMiniDock nativeDock;
        private WindowsDesktopHotkey miniDockHotkey;
        private WindowsPgrPanel pgrPanel;
        private Settings.DesktopUiMode desktopUiMode;

        internal void SetMiniDockLayout(bool enabled)
        {
            SetDesktopUiMode(enabled ? Settings.DesktopUiMode.MiniDock : Settings.DesktopUiMode.Native);
        }

        internal void SetDesktopUiMode(Settings.DesktopUiMode mode)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (mode == Settings.DesktopUiMode.MiniDock && !WindowsMiniDock.IsInstalled)
                mode = Settings.DesktopUiMode.Native;
            if (mode == Settings.DesktopUiMode.PgrPanel && !WindowsPgrPanel.IsInstalled)
                mode = Settings.DesktopUiMode.Native;
#endif
            desktopUiMode = mode;
            miniDockEnabled = mode == Settings.DesktopUiMode.MiniDock;
            UnityEngine.Debug.Log($"[PGRDesktop] desktop UI mode={mode}, dataPath={Application.dataPath}, panelInstalled={WindowsPgrPanel.IsInstalled}");
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (!Application.isBatchMode && miniDockEnabled && nativeDock == null)
                nativeDock = new WindowsMiniDock(ShowMessage);
            if (!Application.isBatchMode && mode == Settings.DesktopUiMode.PgrPanel && pgrPanel == null)
                pgrPanel = new WindowsPgrPanel(ShowMessage);
            RefreshNativeDockEnabled();
            pgrPanel?.SetEnabled(mode == Settings.DesktopUiMode.PgrPanel);
            if (miniDockEnabled && !Application.isBatchMode)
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
            pgrPanel?.Update();
        }

        private void RefreshNativeDockEnabled() =>
            nativeDock?.SetEnabled(miniDockEnabled && !lobbyPresentation.HideDesktopUi && idleWallpaper == null);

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
            pgrPanel?.Dispose();
        }
    }
}
