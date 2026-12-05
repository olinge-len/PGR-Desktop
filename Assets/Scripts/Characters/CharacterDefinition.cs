using System;
using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Characters
{
    /// <summary>One selectable character with its skins and default environment.</summary>
    [Serializable]
    public sealed class CharacterDefinition
    {
        public string Id;
        public string DisplayName;
        public string DefaultSkinId;
        public string DefaultSceneId;
        public List<SkinDefinition> Skins = new List<SkinDefinition>();

        public List<InteractionRule> Interactions = new List<InteractionRule>();

        public CharacterDefinition()
        {
        }

        public CharacterDefinition(string id, string displayName, string defaultSkinId, string defaultSceneId, IEnumerable<SkinDefinition> skins)
        {
            Id = id;
            DisplayName = displayName;
            DefaultSkinId = defaultSkinId;
            DefaultSceneId = defaultSceneId;
            Skins = skins != null ? new List<SkinDefinition>(skins) : new List<SkinDefinition>();
        }

        public SkinDefinition GetSkin(string skinId)
        {
            return Skins.Find(skin => skin != null && skin.Id == skinId);
        }

        public SkinDefinition ResolveSkin(string skinId)
        {
            if (!string.IsNullOrWhiteSpace(skinId))
            {
                var requested = GetSkin(skinId);
                if (requested != null)
                {
                    return requested;
                }
            }

            return GetSkin(DefaultSkinId);
        }

        public override string ToString()
        {
            return $"{Id} ({DisplayName}, skins={Skins.Count})";
        }
    }
}
