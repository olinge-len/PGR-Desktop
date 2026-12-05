using System;

namespace PGRDesktop.Shortcuts
{
    /// <summary>
    /// One configurable home entry. Fields are public so the settings file can be serialized with
    /// Unity's JsonUtility; the stable <see cref="Id"/> is the configuration key and never the label.
    /// </summary>
    [Serializable]
    public sealed class ShortcutDefinition
    {
        public string Id;
        public string DisplayName;
        public ShortcutActionType ActionType;
        public string Target;
        public string Arguments;
        public string IconPath;
        public bool Enabled = true;
        public LauncherCategory Category;
        public string LauncherCategoryId;

        public ShortcutDefinition()
        {
        }

        public ShortcutDefinition(
            string id,
            string displayName,
            ShortcutActionType actionType,
            string target = "",
            string arguments = "",
            string iconPath = "",
            bool enabled = true)
        {
            Id = id;
            DisplayName = displayName;
            ActionType = actionType;
            Target = target ?? string.Empty;
            Arguments = arguments ?? string.Empty;
            IconPath = iconPath ?? string.Empty;
            Enabled = enabled;
        }

        public ShortcutDefinition Clone()
        {
            return new ShortcutDefinition(Id, DisplayName, ActionType, Target, Arguments, IconPath, Enabled)
            {
                Category = Category,
                LauncherCategoryId = LauncherCategoryId
            };
        }

        public bool HasTarget()
        {
            return !string.IsNullOrWhiteSpace(Target);
        }

        public override string ToString()
        {
            return $"{Id} ({ActionType}: {Target})";
        }
    }
}
