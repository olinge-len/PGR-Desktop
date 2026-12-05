using System;
using System.Collections.Generic;
using PGRDesktop.Shortcuts;
using UnityEngine;

namespace PGRDesktop.Settings
{
    /// <summary>
    /// Versioned user settings. Public fields so Unity's <see cref="JsonUtility"/> can serialize them.
    /// </summary>
    [Serializable]
    public sealed class UserSettings
    {
        public const int CurrentVersion = 3;

        public const float MinAudioVolume = 0f;
        public const float MaxAudioVolume = 1f;
        public const int MinWindowWidth = 640;
        public const int MinWindowHeight = 480;
        public const int MaxWindowWidth = 7680;
        public const int MaxWindowHeight = 4320;

        public int Version = CurrentVersion;

        public ShortcutDefinition[] Shortcuts;

        public string SelectedCharacterId = string.Empty;

        public string SelectedSkinId = string.Empty;

        public string SelectedSceneId = string.Empty;

        public float AudioVolume = 1f;

        public bool Muted;

        public bool InteractionEnabled = true;

        /// <summary>The desktop launcher is open.</summary>
        public bool HudExpanded;

        public bool MiniDockEnabled;
        public LauncherAppearance LauncherAppearance;

        public string[] LauncherPinnedIds = CreateDefaultLauncherPins();
        public LauncherCategoryName[] LauncherCategories = Array.Empty<LauncherCategoryName>();

        public bool FullScreen = true;

        public int Width = 1920;

        public int Height = 1080;
        public DesktopFilterSettings DesktopFilter;

        public static UserSettings CreateDefault()
        {
            var shortcuts = new List<ShortcutDefinition>(DefaultShortcuts.Create());
            return new UserSettings
            {
                Version = CurrentVersion,
                Shortcuts = shortcuts.ToArray(),
                SelectedCharacterId = string.Empty,
                SelectedSkinId = string.Empty,
                SelectedSceneId = string.Empty,
                AudioVolume = 1f,
                Muted = false,
                InteractionEnabled = true,
                FullScreen = true,
                Width = 1920,
                Height = 1080
            };
        }

        /// <summary>Clamps and fills values that a settings file must never violate.</summary>
        public void Normalize()
        {
            if (Shortcuts == null || Shortcuts.Length == 0)
            {
                Shortcuts = new List<ShortcutDefinition>(DefaultShortcuts.Create()).ToArray();
            }
            else
            {
                var valid = new List<ShortcutDefinition>(Shortcuts.Length);
                foreach (var shortcut in Shortcuts)
                {
                    if (shortcut != null && !string.IsNullOrWhiteSpace(shortcut.Id))
                    {
                        if (!Enum.IsDefined(typeof(LauncherCategory), shortcut.Category))
                        {
                            shortcut.Category = LauncherCategory.Automatic;
                        }
                        valid.Add(shortcut);
                    }
                }

                if (Version < 3)
                {
                    DefaultShortcuts.MigrateLegacySlots(valid);
                }
                Shortcuts = valid.Count == 0 ? new List<ShortcutDefinition>(DefaultShortcuts.Create()).ToArray() : valid.ToArray();
            }

            AudioVolume = Mathf.Clamp(AudioVolume, MinAudioVolume, MaxAudioVolume);
            Width = Mathf.Clamp(Width, MinWindowWidth, MaxWindowWidth);
            Height = Mathf.Clamp(Height, MinWindowHeight, MaxWindowHeight);
            DesktopFilter.Normalize();
            LauncherAppearance.Normalize();
            SelectedCharacterId = SelectedCharacterId ?? string.Empty;
            SelectedSkinId = SelectedSkinId ?? string.Empty;
            SelectedSceneId = SelectedSceneId ?? string.Empty;
            LauncherPinnedIds = LauncherPinnedIds ?? CreateDefaultLauncherPins();
            LauncherCategories = LauncherCategories ?? Array.Empty<LauncherCategoryName>();

            if (Version < 2)
            {
                DefaultShortcuts.UpdateLegacyLabels(Shortcuts);
            }
            Version = Math.Max(Version, CurrentVersion);
        }

        private static string[] CreateDefaultLauncherPins()
        {
            return new[] { DefaultShortcuts.Shop, DefaultShortcuts.Warehouse, DefaultShortcuts.Tasks };
        }
    }

    [Serializable]
    public sealed class LauncherCategoryName
    {
        public string Id;
        public string Name;
    }
}
