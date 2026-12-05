using System;
using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Characters
{
    /// <summary>
    /// List of characters and skins. Kept as a ScriptableObject so the runtime references real Unity
    /// assets instead of depending on the original game paths; validation is explicit so a broken
    /// catalog fails in tests rather than at click time.
    /// </summary>
    [CreateAssetMenu(menuName = "PGR Desktop/Character Catalog", fileName = "CharacterCatalog")]
    public sealed class CharacterCatalog : ScriptableObject
    {
        public List<CharacterDefinition> Characters = new List<CharacterDefinition>();

        public IReadOnlyList<CharacterDefinition> All => Characters;

        public CharacterDefinition Get(string characterId)
        {
            return Characters.Find(character => character != null && character.Id == characterId);
        }

        /// <summary>Returns human readable problems; an empty list means the catalog is usable.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            var characterIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var character in Characters)
            {
                if (character == null)
                {
                    errors.Add("角色清单包含空条目");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(character.Id))
                {
                    errors.Add("角色缺少 id：" + (character.DisplayName ?? string.Empty));
                    continue;
                }

                if (!characterIds.Add(character.Id))
                {
                    errors.Add("角色 id 重复：" + character.Id);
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
                        errors.Add("角色包含空皮肤：" + character.Id);
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(skin.Id))
                    {
                        errors.Add("皮肤缺少 id：" + character.Id);
                        continue;
                    }

                    if (!skinIds.Add(skin.Id))
                    {
                        errors.Add($"皮肤 id 重复：{character.Id}/{skin.Id}");
                    }

                    if (skin.Prefab == null)
                    {
                        errors.Add($"皮肤没有 prefab：{character.Id}/{skin.Id}");
                    }
                }

                if (string.IsNullOrWhiteSpace(character.DefaultSkinId) || character.GetSkin(character.DefaultSkinId) == null)
                {
                    errors.Add("默认皮肤不存在：" + character.Id);
                }
            }

            return errors;
        }
    }
}
