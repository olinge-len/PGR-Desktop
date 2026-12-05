using System;
using System.Collections.Generic;
using System.IO;
using PGRDesktop.Characters;
using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Editor
{
    /// <summary>
    /// Merges hand written content pack manifests into a <see cref="CharacterCatalog"/>. Authors add
    /// a pack by dropping a JSON file into Assets/Content/Private/ContentPacks and running the
    /// bootstrap; no C# change is required for new characters and skins.
    /// </summary>
    public static class ContentPackImporter
    {
        public const string PackFolder = "Assets/Content/Private/ContentPacks";

        public static List<string> ImportAll(CharacterCatalog catalog)
        {
            var messages = new List<string>();
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (!Directory.Exists(PackFolder))
            {
                return messages;
            }

            foreach (var path in Directory.GetFiles(PackFolder, "*.json"))
            {
                messages.AddRange(Import(catalog, path.Replace('\\', '/')));
            }

            return messages;
        }

        public static List<string> Import(CharacterCatalog catalog, string manifestPath)
        {
            var messages = new List<string>();
            if (!File.Exists(manifestPath))
            {
                messages.Add("找不到内容清单：" + manifestPath);
                return messages;
            }

            ContentPackManifest manifest;
            try
            {
                manifest = JsonUtility.FromJson<ContentPackManifest>(File.ReadAllText(manifestPath));
            }
            catch (Exception exception)
            {
                messages.Add($"清单不是有效 JSON：{manifestPath}（{exception.Message}）");
                return messages;
            }

            if (manifest == null)
            {
                messages.Add("清单为空：" + manifestPath);
                return messages;
            }

            var errors = manifest.Validate();
            if (errors.Count > 0)
            {
                foreach (var error in errors)
                {
                    messages.Add($"{Path.GetFileName(manifestPath)}: {error}");
                }

                return messages;
            }

            foreach (var manifestCharacter in manifest.Characters)
            {
                var prefabs = new List<SkinDefinition>();
                var missingPrefab = false;
                foreach (var manifestSkin in manifestCharacter.Skins)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(manifestSkin.PrefabAsset);
                    if (prefab == null)
                    {
                        messages.Add($"皮肤 prefab 未找到：{manifestSkin.PrefabAsset}");
                        missingPrefab = true;
                        continue;
                    }

                    prefabs.Add(new SkinDefinition(manifestSkin.Id, manifestSkin.DisplayName, prefab));
                }

                if (missingPrefab)
                {
                    continue;
                }

                var interactions = new List<InteractionRule>();
                foreach (var manifestInteraction in manifestCharacter.Interactions ?? new List<ManifestInteraction>())
                {
                    interactions.Add(new InteractionRule(manifestInteraction.Trigger, manifestInteraction.AnimatorTrigger, manifestInteraction.Cooldown)
                    {
                        ClickCount = manifestInteraction.ClickCount,
                        ClickWindow = manifestInteraction.ClickWindow,
                        Interruptible = manifestInteraction.Interruptible,
                        IdleTimeout = manifestInteraction.IdleTimeout,
                        ChancePerSecond = manifestInteraction.ChancePerSecond
                    });
                }

                var definition = new CharacterDefinition(
                    manifestCharacter.Id,
                    manifestCharacter.DisplayName,
                    manifestCharacter.DefaultSkinId,
                    manifestCharacter.DefaultSceneId,
                    prefabs)
                {
                    Interactions = interactions
                };

                var index = catalog.Characters.FindIndex(existing => existing != null && existing.Id == definition.Id);
                if (index >= 0)
                {
                    catalog.Characters[index] = definition;
                    messages.Add("已更新角色：" + definition.Id);
                }
                else
                {
                    catalog.Characters.Add(definition);
                    messages.Add("已加入角色：" + definition.Id);
                }
            }

            EditorUtility.SetDirty(catalog);
            return messages;
        }
    }
}
