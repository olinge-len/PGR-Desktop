using System;
using UnityEngine;

namespace PGRDesktop.Characters
{
    /// <summary>One wearable variant of a character. The prefab is a private asset reference.</summary>
    [Serializable]
    public sealed class SkinDefinition
    {
        public string Id;
        public string DisplayName;
        public GameObject Prefab;
        public bool PreviewOnly;

        public SkinDefinition()
        {
        }

        public SkinDefinition(string id, string displayName, GameObject prefab)
        {
            Id = id;
            DisplayName = displayName;
            Prefab = prefab;
        }

        public bool IsValid => !string.IsNullOrWhiteSpace(Id) && Prefab != null;
    }
}
