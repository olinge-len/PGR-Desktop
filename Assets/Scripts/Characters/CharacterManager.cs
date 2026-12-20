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
                if (skinId != LobbyActions.PyroathRadianceSkinId && skinId != LobbyActions.PyroathDawnSkinId &&
                    !Animator.TryGetComponent<PyroathChestMotion>(out _))
                    Animator.gameObject.AddComponent<PyroathChestMotion>();
            }
            if (Animator != null)
            {
                switch (characterId)
                {
                    case LobbyActions.PyroathCharacterId:
                        FaceLightingBasis.SoftenPortrait(Animator.transform, new Vector4(0.72f, 0.48f, 0.08f, 0.28f));
                        FringeShadow.Attach(Animator.transform, 0.26f,
                            new Vector4(0.004f, 0.019f, 0.082f, 0.15f), new Vector4(0.61f, 1f, 1.03f, 0f));
                        break;
                    case "selena-pianissimo":
                        FaceLightingBasis.SoftenPortrait(Animator.transform, new Vector4(0.88f, 0.60f, 0.09f, 0.30f));
                        FringeShadow.Attach(Animator.transform, 0.19f,
                            new Vector4(0.004f, 0.022f, 0.069f, 0.13f), new Vector4(0.76f, 1f, 0.91f, 0f));
                        break;
                    case LobbyActions.LivJimengCharacterId:
                        if (!Animator.TryGetComponent<PyroathChestMotion>(out _))
                            Animator.gameObject.AddComponent<PyroathChestMotion>();
                        FaceLightingBasis.SoftenPortrait(Animator.transform, new Vector4(0.46f, 0.24f, 0.10f, 0f));
                        FringeShadow.Attach(Animator.transform, 0.15f,
                            new Vector4(0.005f, 0.023f, 0.086f, 0.16f), new Vector4(0.56f, 1f, 0.94f, 0f));
                        break;
                    case "alpha-nimian":
                        if (!Animator.TryGetComponent<AlphaBeltClearance>(out _))
                            Animator.gameObject.AddComponent<AlphaBeltClearance>();
                        if (!Animator.TryGetComponent<PyroathChestMotion>(out _))
                            Animator.gameObject.AddComponent<PyroathChestMotion>();
                        FaceLightingBasis.SoftenPortrait(Animator.transform,
                            new Vector4(0.86f, 0.58f, 0.09f, 0.30f));
                        FringeShadow.Attach(Animator.transform, 0.18f,
                            new Vector4(0.004f, 0.022f, 0.069f, 0.13f), new Vector4(0.76f, 1f, 0.93f, 0f));
                        break;
                }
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
