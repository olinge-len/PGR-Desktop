using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Home
{
    /// <summary>
    /// Resolves home screen art. When the locally extracted (git ignored) game UI sprites exist under
    /// Resources/HomeUI they are used; otherwise the procedural placeholders keep the app usable on a
    /// clean checkout. Text is always rendered dynamically so labels stay editable.
    /// </summary>
    public static class HomeArt
    {
        public const string ResourceRoot = "HomeUI/";

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static string[] Roles =
        {
            "plate_white", "plate_black", "plate_blue", "plate_gray", "frame_active",
            "icon_members", "icon_tasks", "icon_research", "icon_shop", "icon_warehouse", "icon_settings",
            "icon_notice", "icon_mail", "icon_activity", "icon_guide", "icon_chat", "icon_chevron", "icon_dorm", "icon_guild",
            "banner_art", "exp_bar", "exp_bg", "badge_ring", "rank_diamond", "line", "tip_bar", "bg_shadow",
            "UiMainSecondBtn01", "UiMainBtnIconOpen", "UiMainSecondOffBg"
        };

        /// <summary>True when at least one real UI sprite is available.</summary>
        public static bool HasPrivateArt
        {
            get
            {
                foreach (var role in Roles)
                {
                    if (Load(role) != null)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public static Sprite Get(string role)
        {
            return Load(role);
        }

        /// <summary>Dynamic UI font: the extracted Chinese game font when present, else the OS fallback.</summary>
        public static Font UiFont => Resources.Load<Font>(ResourceRoot + "FontZh") ?? PlaceholderArt.UiFont;

        public static Sprite IconDorm => Load("icon_dorm") ?? Load("icon_members");

        public static Sprite IconGuild => Load("icon_guild") ?? Load("icon_tasks");

        public static Sprite SecondTab => Load("UiMainSecondBtn01") ?? Load("plate_black") ?? PlaceholderArt.PanelSprite;

        public static Sprite IconOpen => Load("UiMainBtnIconOpen") ?? Load("icon_chevron");

        public static Sprite PlateWhite => Load("plate_white") ?? PlaceholderArt.PanelSprite;

        public static Sprite PlateBlack => Load("plate_black") ?? PlaceholderArt.PanelSprite;

        public static Sprite PlateBlue => Load("plate_blue") ?? PlaceholderArt.PanelSprite;

        public static Sprite PlateGray => Load("plate_gray") ?? PlaceholderArt.PanelSprite;

        public static Sprite FrameActive => Load("frame_active") ?? PlaceholderArt.PanelSprite;

        public static Sprite BadgeRing => Load("badge_ring") ?? PlaceholderArt.PanelSprite;

        public static Sprite BannerArt => Load("banner_art") ?? PlaceholderArt.BackgroundSprite;

        public static Sprite ExpBar => Load("exp_bar");

        public static Sprite ExpBackground => Load("exp_bg");

        public static Sprite Line => Load("line");

        public static Sprite TipBar => Load("tip_bar");

        public static Sprite BackgroundShadow => Load("bg_shadow");

        public static Sprite IconFor(string shortcutId)
        {
            switch (shortcutId)
            {
                case "members":
                    return Load("icon_members");
                case "tasks":
                    return Load("icon_tasks");
                case "research":
                    return Load("icon_research");
                case "shop":
                    return Load("icon_shop");
                case "warehouse":
                    return Load("icon_warehouse");
                case "settings":
                    return Load("icon_settings");
                default:
                    return null;
            }
        }

        private static Sprite Load(string role)
        {
            if (Cache.TryGetValue(role, out var cached))
            {
                return cached;
            }

            var sprite = Resources.Load<Sprite>(ResourceRoot + role);
            Cache[role] = sprite;
            return sprite;
        }
    }
}
