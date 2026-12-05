using System;
using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Characters
{
    public sealed class CharacterShaderTrial : MonoBehaviour
    {
        [Serializable]
        public sealed class Entry
        {
            public string RendererName;
            public Material[] LilToon = new Material[0];
            public Material[] PrimoToon = new Material[0];
        }

        public List<Entry> Entries = new List<Entry>();

        public string CurrentMode { get; private set; } = "liltoon";

        private CharacterManager manager;

        private void OnEnable()
        {
            manager = GetComponent<CharacterManager>() ?? GetComponentInChildren<CharacterManager>(true);
            if (manager != null)
            {
                manager.CharacterShown += OnCharacterShown;
            }
        }

        private void OnDisable()
        {
            if (manager != null)
            {
                manager.CharacterShown -= OnCharacterShown;
            }
        }

        private void Start()
        {
            if (manager != null && manager.Current != null)
            {
                ApplyPreferred(manager.Current);
            }
        }

        private void OnCharacterShown(CharacterInstance instance)
        {
            ApplyPreferred(instance);
        }

        public bool ApplyPreferred(CharacterInstance instance)
        {
            if (instance == null)
            {
                return false;
            }

            if (instance.CharacterId == "luxiya" && instance.SkinId == "honglian" &&
                Apply(instance.Root, "primotoon"))
            {
                return true;
            }

            var restored = Apply(instance.Root, "liltoon");
            if (!restored)
            {
                CurrentMode = "liltoon";
            }

            return restored;
        }

        public bool Apply(GameObject root, string mode)
        {
            if (root == null)
            {
                return false;
            }

            string canonicalMode;
            if (string.Equals(mode, "liltoon", StringComparison.OrdinalIgnoreCase))
            {
                canonicalMode = "liltoon";
            }
            else if (string.Equals(mode, "primotoon", StringComparison.OrdinalIgnoreCase))
            {
                canonicalMode = "primotoon";
            }
            else
            {
                return false;
            }

            var bindings = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in Entries)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.RendererName))
                {
                    bindings[entry.RendererName] = entry;
                }
            }

            var changes = new List<KeyValuePair<Renderer, Material[]>>();
            var baseCount = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (IsOverlay(renderer.name))
                {
                    continue;
                }

                baseCount++;
                Entry entry;
                if (!bindings.TryGetValue(renderer.name, out entry))
                {
                    return false;
                }

                var selected = canonicalMode == "primotoon" ? entry.PrimoToon : entry.LilToon;
                if (selected == null || selected.Length != renderer.sharedMaterials.Length)
                {
                    return false;
                }

                var expectedShader = canonicalMode == "primotoon" ? ".festivity/PrimoToon" : "lilToon";
                foreach (var material in selected)
                {
                    if (material == null || material.shader == null ||
                        material.shader.name != expectedShader || !material.shader.isSupported)
                    {
                        return false;
                    }
                }

                changes.Add(new KeyValuePair<Renderer, Material[]>(renderer, selected));
            }

            if (baseCount == 0)
            {
                return false;
            }

            foreach (var change in changes)
            {
                change.Key.sharedMaterials = change.Value;
            }

            CurrentMode = canonicalMode;
            return true;
        }

        private static bool IsOverlay(string rendererName)
        {
            return rendererName.IndexOf("Eye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   rendererName.IndexOf("Cheek", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   rendererName.IndexOf("Alpha", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   rendererName.IndexOf("HairHET", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
