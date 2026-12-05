using System;
using System.Collections.Generic;
using System.Linq;

namespace PGRDesktop.Characters
{
    /// <summary>
    /// JSON authoring format for a content pack. One file may describe characters, their skins and
    /// their interaction rules; the Unity importer resolves prefab names against project assets.
    /// Field names are stable because authors edit this file by hand.
    /// </summary>
    [Serializable]
    public sealed class ContentPackManifest
    {
        public int Version = 1;
        public string PackId = string.Empty;
        public string DisplayName = string.Empty;
        public List<ManifestCharacter> Characters = new List<ManifestCharacter>();

        public List<string> Validate()
        {
            var errors = new List<string>();
            if (Version < 1)
            {
                errors.Add("清单版本无效");
            }

            if (string.IsNullOrWhiteSpace(PackId))
            {
                errors.Add("缺少 PackId");
            }

            if (Characters == null || Characters.Count == 0)
            {
                errors.Add("清单没有角色");
                return errors;
            }

            var characterIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var character in Characters)
            {
                if (character == null)
                {
                    errors.Add("包含空角色条目");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(character.Id))
                {
                    errors.Add("角色缺少 Id");
                    continue;
                }

                if (!characterIds.Add(character.Id))
                {
                    errors.Add("角色 Id 重复：" + character.Id);
                }

                if (character.Skins == null || character.Skins.Count == 0)
                {
                    errors.Add("角色没有皮肤：" + character.Id);
                    continue;
                }

                var skinIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var skin in character.Skins)
                {
                    if (skin == null)
                    {
                        errors.Add("包含空皮肤：" + character.Id);
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(skin.Id))
                    {
                        errors.Add("皮肤缺少 Id：" + character.Id);
                        continue;
                    }

                    if (!skinIds.Add(skin.Id))
                    {
                        errors.Add($"皮肤 Id 重复：{character.Id}/{skin.Id}");
                    }

                    if (string.IsNullOrWhiteSpace(skin.PrefabAsset))
                    {
                        errors.Add($"皮肤缺少 PrefabAsset：{character.Id}/{skin.Id}");
                    }

                    if (skin.PrefabAsset != null && (skin.PrefabAsset.Contains(":") || skin.PrefabAsset.StartsWith("/") || skin.PrefabAsset.StartsWith("\\\\")))
                    {
                        errors.Add($"PrefabAsset 必须是项目内相对路径：{character.Id}/{skin.Id}");
                    }

                    ValidateSource(skin.Source, character.Id + "/" + skin.Id, errors);
                }

                if (string.IsNullOrWhiteSpace(character.DefaultSkinId) ||
                    character.Skins.All(skin => skin == null || skin.Id != character.DefaultSkinId))
                {
                    errors.Add("默认皮肤不存在：" + character.Id);
                }

                if (character.Interactions != null)
                {
                    foreach (var interaction in character.Interactions)
                    {
                        if (interaction == null)
                        {
                            errors.Add("包含空互动：" + character.Id);
                            continue;
                        }

                        if (!Enum.IsDefined(typeof(InteractionTrigger), interaction.Trigger))
                        {
                            errors.Add($"互动触发类型非法：{character.Id}/{interaction.Trigger}");
                        }

                        if (string.IsNullOrWhiteSpace(interaction.AnimatorTrigger))
                        {
                            errors.Add("互动缺少 AnimatorTrigger：" + character.Id);
                        }

                        if (interaction.ClickCount < 0 || interaction.ClickWindow < 0f || interaction.Cooldown < 0f)
                        {
                            errors.Add("互动数值不能为负：" + character.Id);
                        }
                    }
                }
            }

            return errors;
        }

        private static void ValidateSource(ManifestSource source, string owner, List<string> errors)
        {
            if (source == null)
            {
                errors.Add("皮肤缺少 Source：" + owner);
                return;
            }

            if (string.IsNullOrWhiteSpace(source.Bundle))
            {
                errors.Add("Source 缺少 Bundle：" + owner);
            }

            if (string.IsNullOrWhiteSpace(source.ResourcePath))
            {
                errors.Add("Source 缺少 ResourcePath：" + owner);
                return;
            }

            if (source.ResourcePath.Contains(":") || source.ResourcePath.StartsWith("/") || source.ResourcePath.StartsWith("\\\\"))
            {
                errors.Add("ResourcePath 必须是游戏内相对路径（不得写入绝对路径）：" + owner);
            }
        }
    }

    [Serializable]
    public sealed class ManifestCharacter
    {
        public string Id = string.Empty;
        public string DisplayName = string.Empty;
        public string DefaultSkinId = string.Empty;
        public string DefaultSceneId = string.Empty;
        public List<ManifestSkin> Skins = new List<ManifestSkin>();
        public List<ManifestInteraction> Interactions = new List<ManifestInteraction>();
    }

    [Serializable]
    public sealed class ManifestSkin
    {
        public string Id = string.Empty;
        public string DisplayName = string.Empty;
        public string PrefabAsset = string.Empty;
        public ManifestSource Source = new ManifestSource();
    }

    [Serializable]
    public sealed class ManifestSource
    {
        public string Bundle = string.Empty;
        public string ResourcePath = string.Empty;
        public string Sha1 = string.Empty;
    }

    [Serializable]
    public sealed class ManifestInteraction
    {
        public InteractionTrigger Trigger;
        public string AnimatorTrigger = string.Empty;
        public int ClickCount = 2;
        public float ClickWindow = 0.6f;
        public float Cooldown;
        public bool Interruptible = true;
        public float IdleTimeout = 20f;
        public float ChancePerSecond;
    }
}
