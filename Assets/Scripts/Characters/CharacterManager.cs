using System;
using UnityEngine;

namespace PGRDesktop.Characters
{
    /// <summary>A live character in the stage. Owns nothing; <see cref="CharacterManager"/> destroys it.</summary>
    public sealed class CharacterInstance
    {
        public CharacterInstance(string characterId, string skinId, GameObject root)
        {
            CharacterId = characterId;
            SkinId = skinId;
            Root = root;
            Animator = root != null ? root.GetComponentInChildren<Animator>() : null;
            if (characterId == LobbyActions.PyroathCharacterId && Animator != null)
            {
                if (skinId != LobbyActions.PyroathRadianceSkinId &&
                    !Animator.TryGetComponent<PyroathChestMotion>(out _))
                    Animator.gameObject.AddComponent<PyroathChestMotion>();
                var face = Animator.GetComponentInChildren<FaceLightingBasis>();
                if (face != null && !face.TryGetComponent<FringeShadow>(out _))
                    face.gameObject.AddComponent<FringeShadow>();
            }
            HitCollider = root != null ? root.GetComponentInChildren<Collider>() : null;
        }

        public string CharacterId { get; }

        public string SkinId { get; }

        public GameObject Root { get; }

        public Animator Animator { get; }

        public Collider HitCollider { get; }

        public bool IsValid => Root != null;
    }

    /// <summary>
    /// Owns the single visible character: resolves the catalog, instantiates the skin prefab, keeps
    /// at most one instance alive and cleans up on failure.
    /// </summary>
    public sealed class CharacterManager : MonoBehaviour
    {
        public CharacterCatalog Catalog;

        public Transform Parent;

        public CharacterInstance Current { get; private set; }

        public event Action<CharacterInstance> CharacterShown;

        public CharacterInstance ShowCharacter(string characterId, string skinId)
        {
            if (Catalog == null)
            {
                throw new InvalidOperationException("角色清单未配置");
            }

            var errors = Catalog.Validate();
            if (errors.Count > 0)
            {
                throw new InvalidOperationException("角色清单无效：" + string.Join("; ", errors));
            }

            var definition = Catalog.Get(characterId);
            if (definition == null)
            {
                throw new ArgumentException("未知角色：" + characterId, nameof(characterId));
            }

            var skin = definition.ResolveSkin(skinId);
            if (skin == null || skin.Prefab == null)
            {
                throw new ArgumentException($"角色 {characterId} 没有可用的皮肤 {skinId}", nameof(skinId));
            }

            Clear();

            var parent = Parent != null ? Parent : transform;
            var root = Instantiate(skin.Prefab, parent, false);
            root.name = "Character";
            Current = new CharacterInstance(definition.Id, skin.Id, root);
            CharacterShown?.Invoke(Current);
            return Current;
        }

        /// <summary>
        /// Registers a character that already exists in the scene (composed by the builder) as the
        /// current instance, so the first ShowCharacter does not duplicate it.
        /// </summary>
        public CharacterInstance Adopt(GameObject root, string characterId, string skinId)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            Current = new CharacterInstance(characterId, skinId, root);
            CharacterShown?.Invoke(Current);
            return Current;
        }

        public void Clear()
        {
            if (Current != null && Current.Root != null)
            {
                if (Application.isPlaying)
                {
                    Current.Root.SetActive(false);
                    Destroy(Current.Root);
                }
                else
                {
                    DestroyImmediate(Current.Root);
                }
            }

            Current = null;
        }
    }
}
