using System;
using PGRDesktop.App;
using PGRDesktop.Characters;
using PGRDesktop.Settings;
using UnityEngine;

namespace PGRDesktop.Home
{
    public sealed partial class HomeUIController
    {
        private IdleWallpaperView idleWallpaper;
        private IdleWallpaperSettings wallpaperSettings = new IdleWallpaperSettings();
        private double wallpaperEligibleSince = double.NaN;
        private double nextWallpaperAttempt;
        private int suppressWallpaperInputThrough = -1;
        private bool holdWallpaperInput;
        private Camera pausedWallpaperCamera;
        private Camera pausedUiCamera;
        private bool wallpaperCameraWasEnabled;
        private bool wallpaperUiCameraWasEnabled;
        private Animator pausedWallpaperAnimator;
        private float wallpaperAnimatorSpeed;
        private bool wallpaperLobbyUiWasEnabled;
        private FocusPowerController wallpaperPacing;

        private bool SuppressWallpaperReturnInput => holdWallpaperInput ||
            Time.frameCount <= suppressWallpaperInputThrough;

        private void ConfigureIdleWallpaper(IdleWallpaperSettings settings) =>
            wallpaperSettings = settings?.Copy() ?? new IdleWallpaperSettings();

        private void PreviewIdleWallpaper(IdleWallpaperSettings settings, IdleWallpaperLibrary library, IdleWallpaperItem preferred)
        {
            if (!ShowIdleWallpaper(settings, library, preview: true, preferred))
                ShowMessage("这张壁纸无法预览，请检查文件或运行 Wallpaper Engine");
        }

        internal static bool WallpaperDue(IdleWallpaperSettings settings, double now, double since, double inputIdle) =>
            !settings.Disabled && Math.Min(now - since, inputIdle) >= settings.IdleMinutes * 60.0;

        private bool EvaluateIdleWallpaper(double now, DesktopActivity activity, bool onDesktop)
        {
            if (double.IsNaN(wallpaperEligibleSince)) wallpaperEligibleSince = now;
            if (holdWallpaperInput && !Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
                holdWallpaperInput = false;
            if (!onDesktop || !activity.LobbyFocused || showingLobbyPreview || lobbyPresentation.IsPlaying ||
                now < nextWallpaperAttempt || !WallpaperDue(wallpaperSettings, now, wallpaperEligibleSince, activity.IdleSeconds))
                return false;
            nextWallpaperAttempt = now + 30;
            return ShowIdleWallpaper(wallpaperSettings, SafeWallpaperLibrary(), preview: false, null);
        }

        internal static IdleWallpaperLibrary SafeWallpaperLibrary()
        {
            try { return IdleWallpaperLibrary.Discover(); }
            catch (Exception ex)
            {
                Debug.LogWarning("[PGRDesktop] Wallpaper Engine library unavailable: " + ex.Message);
                return new IdleWallpaperLibrary();
            }
        }

        internal bool ShowIdleWallpaper(IdleWallpaperSettings settings, IdleWallpaperLibrary library,
            bool preview, IdleWallpaperItem preferred)
        {
            if (idleWallpaper != null || Canvas == null) return false;
            var view = new IdleWallpaperView(transform, settings, library, preview, preferred, () => DismissIdleWallpaper());
            if (!view.Start(Time.unscaledTimeAsDouble))
            {
                view.Dispose();
                return false;
            }
            idleWallpaper = view;
            lobbyTriggers.CancelPointer();
            wallpaperLobbyUiWasEnabled = Canvas.enabled;
            Canvas.enabled = false;
            pausedWallpaperCamera = stage?.FarCamera ?? Camera.main;
            wallpaperCameraWasEnabled = pausedWallpaperCamera != null && pausedWallpaperCamera.enabled;
            if (pausedWallpaperCamera != null) pausedWallpaperCamera.enabled = false;
            pausedUiCamera = Canvas.worldCamera;
            wallpaperUiCameraWasEnabled = pausedUiCamera != null && pausedUiCamera.enabled;
            if (pausedUiCamera != null) pausedUiCamera.enabled = false;
            pausedWallpaperAnimator = LobbyPreviewAnimator;
            if (pausedWallpaperAnimator != null)
            {
                wallpaperAnimatorSpeed = pausedWallpaperAnimator.speed;
                pausedWallpaperAnimator.speed = 0f;
            }
            wallpaperPacing = AppShell.Instance != null ? AppShell.Instance.GetComponent<FocusPowerController>() : null;
            wallpaperPacing?.SetWallpaperFrameRate(settings.FrameRate);
            RefreshNativeDockEnabled();
            return true;
        }

        private void UpdateIdleWallpaper()
        {
            UpdateMiniDock();
            if (Input.GetKeyDown(KeyCode.Escape) ||
                (Application.isFocused && (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))))
            {
                DismissIdleWallpaper();
                return;
            }
            idleWallpaper?.Tick(Time.unscaledTimeAsDouble);
        }

        internal void DismissIdleWallpaper(bool wake = true)
        {
            if (idleWallpaper == null) return;
            var view = idleWallpaper;
            idleWallpaper = null;
            view.Dispose();
            if (Canvas != null) Canvas.enabled = wallpaperLobbyUiWasEnabled;
            if (pausedWallpaperCamera != null) pausedWallpaperCamera.enabled = wallpaperCameraWasEnabled;
            pausedWallpaperCamera = null;
            if (pausedUiCamera != null) pausedUiCamera.enabled = wallpaperUiCameraWasEnabled;
            pausedUiCamera = null;
            if (pausedWallpaperAnimator != null) pausedWallpaperAnimator.speed = wallpaperAnimatorSpeed;
            pausedWallpaperAnimator = null;
            wallpaperPacing?.SetWallpaperFrameRate(null);
            wallpaperPacing = null;
            if (!wake) return;
            RefreshNativeDockEnabled();
            wallpaperEligibleSince = Time.unscaledTimeAsDouble;
            nextWallpaperAttempt = 0;
            suppressWallpaperInputThrough = Time.frameCount + 2;
            holdWallpaperInput = true;
            if (!view.IsPreview)
                lobbyTriggers.WakeFromWallpaper();
        }
    }
}
