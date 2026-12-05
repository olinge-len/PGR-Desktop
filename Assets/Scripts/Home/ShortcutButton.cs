using System;
using UnityEngine;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    /// <summary>
    /// One configurable home screen entry. The stable <see cref="ShortcutId"/> is the configuration
    /// key; the visible label may change without breaking user settings.
    /// </summary>
    public sealed class ShortcutButton : MonoBehaviour
    {
        /// <summary>Stable identifier used by the shortcut catalog and user settings.</summary>
        public string ShortcutId { get; private set; }

        /// <summary>Text currently shown to the user.</summary>
        public string DisplayName { get; private set; }

        public Button Button { get; private set; }

        private Sprite defaultIcon;
        private Color defaultIconColor;

        public Text Label { get; private set; }

        public RectTransform RectTransform => (RectTransform)transform;

        /// <summary>Updates the visible label without touching the stable id or the click handler.</summary>
        public void SetLabel(string displayName)
        {
            DisplayName = displayName ?? string.Empty;
            if (Label != null)
            {
                Label.text = DisplayName;
            }
        }

        /// <summary>Applies a user icon; null restores the default art icon.</summary>
        public void SetIcon(Sprite sprite)
        {
            var iconTransform = transform.Find("Icon");
            var iconImage = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
            if (iconImage == null)
            {
                return;
            }

            iconImage.sprite = sprite != null ? sprite : defaultIcon;
            iconImage.color = sprite != null ? Color.white : defaultIconColor;
        }

        public void Initialize(string shortcutId, string displayName, Action<string> onClick)
        {
            ShortcutId = shortcutId;
            DisplayName = displayName;
            Button = gameObject.GetComponent<Button>() ?? gameObject.AddComponent<Button>();
            Label = GetComponentInChildren<Text>();
            var iconTransform = transform.Find("Icon");
            if (iconTransform != null)
            {
                var iconImage = iconTransform.GetComponent<Image>();
                defaultIcon = iconImage != null ? iconImage.sprite : null;
                defaultIconColor = iconImage != null ? iconImage.color : Color.white;
            }
            Button.onClick.RemoveAllListeners();
            if (onClick != null)
            {
                Button.onClick.AddListener(() => onClick(shortcutId));
            }
        }
    }
}
