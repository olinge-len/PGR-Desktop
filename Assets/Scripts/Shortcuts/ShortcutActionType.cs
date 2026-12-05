namespace PGRDesktop.Shortcuts
{
    /// <summary>Optional category override for a shortcut in the launcher.</summary>
    public enum LauncherCategory
    {
        Automatic = 0,
        Productivity = 1,
        Utilities = 2,
        Creativity = 3,
        Developer = 4,
        Entertainment = 5,
        Games = 6,
        Accessibility = 7,
        Other = 8
    }

    /// <summary>What activating a home entry should do.</summary>
    public enum ShortcutActionType
    {
        /// <summary>Start an executable with optional arguments.</summary>
        Application,

        /// <summary>Open a file with its registered program.</summary>
        File,

        /// <summary>Open a folder in Explorer.</summary>
        Folder,

        /// <summary>Open an http/https address.</summary>
        Web,

        /// <summary>Open an in-app page (settings, characters, scenes).</summary>
        Internal
    }

    /// <summary>In-app pages reachable from a shortcut or from the home UI.</summary>
    public enum InternalPage
    {
        Settings,
        Characters,
        Scenes,
        Shop
    }
}
