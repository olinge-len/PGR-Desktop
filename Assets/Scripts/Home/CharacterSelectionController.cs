using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PGRDesktop.Characters;
using PGRDesktop.Settings;
using UnityEngine;

namespace PGRDesktop.Home
{
    /// <summary>
    /// Owns the selected character and skin: resolves them against the catalog, swaps the live
    /// instance through <see cref="CharacterManager"/>, notifies the interaction driver before the
    /// swap and persists the selection in the user settings.
    /// </summary>
    public sealed class CharacterSelectionController : MonoBehaviour
    {
        private CharacterCatalog catalog;
        private CharacterManager manager;
        private Func<SettingsStore> storeFactory;
        private Func<string, string, string, bool> ownsSkin;
        private PGRDesktop.Scenes.HomeStageController stage;

        public string LastError { get; private set; } = string.Empty;

        public CharacterInstance Current => manager != null ? manager.Current : null;

        public string CurrentCharacterId { get; private set; } = string.Empty;

        public string CurrentSkinId { get; private set; } = string.Empty;

        public CharacterCatalog Catalog => catalog;

        public event Action Changed;

        public void Initialize(CharacterCatalog characterCatalog, CharacterManager characterManager,
            Func<SettingsStore> settingsStoreFactory, PGRDesktop.Scenes.HomeStageController stageController = null,
            Func<string, string, string, bool> ownsSkin = null)
        {
            catalog = characterCatalog ?? throw new ArgumentNullException(nameof(characterCatalog));
            manager = characterManager ?? throw new ArgumentNullException(nameof(characterManager));
            storeFactory = settingsStoreFactory ?? (() => new SettingsStore(Path.Combine(Application.persistentDataPath, "settings.json")));
            stage = stageController;
            this.ownsSkin = ownsSkin;

            var errors = catalog.Validate();
            if (errors.Count > 0)
            {
                Fail("角色清单无效：" + string.Join("; ", errors));
                return;
            }

            if (catalog.Characters.Count == 0)
            {
                LastError = "尚未安装角色，可运行安装包添加。";
                return;
            }

            var settings = LoadSettings();
            var character = catalog.Get(settings.SelectedCharacterId);
            var skin = ResolveSelectableSkin(character, settings.RememberedSkin(character?.Id));
            if (skin == null)
            {
                character = catalog.Characters.FirstOrDefault(HasSelectableSkin);
                skin = ResolveSelectableSkin(character, null);
            }

            if (skin == null)
            {
                LastError = "没有可用角色，请先在商店解锁。";
                return;
            }

            Show(character, skin, persist: false);
        }

        internal bool RotateAssistant()
        {
            var candidates = Characters.Where(character => character.Id != CurrentCharacterId &&
                IsSelectableSkin(character, character.GetSkin(character.DefaultSkinId))).ToArray();
            if (candidates.Length == 0 || Current == null)
                return false;

            var next = candidates[UnityEngine.Random.Range(0, candidates.Length)];
            return Show(next, ResolveSelectableSkin(next, LoadSettings().RememberedSkin(next.Id)), persist: false);
        }

        public bool SelectCharacter(string characterId, bool persist = true)
        {
            if (catalog == null)
            {
                Fail("角色选择尚未初始化");
                return false;
            }

            var character = catalog.Get(characterId);
            if (character == null)
            {
                Fail("未知角色：" + characterId);
                return false;
            }

            var skin = ResolveSelectableSkin(character, LoadSettings().RememberedSkin(character.Id));
            if (skin == null)
            {
                Fail("角色没有可用皮肤：" + characterId);
                return false;
            }

            return Show(character, skin, persist);
        }

        public bool SelectSkin(string skinId, bool persist = true)
        {
            if (catalog == null)
            {
                Fail("角色选择尚未初始化");
                return false;
            }

            var character = catalog.Get(CurrentCharacterId);
            if (character == null)
            {
                Fail("当前没有角色");
                return false;
            }

            var skin = character.GetSkin(skinId);
            if (!IsSelectableSkin(character, skin))
            {
                Fail("涂装不可用：" + skinId);
                return false;
            }

            return Show(character, skin, persist, rememberOutfit: true);
        }

        public bool SelectForCapture(string characterId, string skinId)
        {
            if (catalog == null)
            {
                Fail("角色选择尚未初始化");
                return false;
            }

            var character = catalog.Get(characterId);
            var skin = character != null ? character.GetSkin(skinId) : null;
            if (character == null || skin == null)
            {
                Fail("试渲染角色或皮肤不存在");
                return false;
            }

            return Show(character, skin, persist: false);
        }

        public IEnumerable<CharacterDefinition> Characters => catalog != null
            ? catalog.All.Where(HasSelectableSkin)
            : Array.Empty<CharacterDefinition>();

        public IEnumerable<SkinDefinition> Skins => catalog != null && catalog.Get(CurrentCharacterId) is CharacterDefinition character
            ? character.Skins.Where(skin => IsSelectableSkin(character, skin))
            : Array.Empty<SkinDefinition>();

        private bool IsSelectableSkin(CharacterDefinition character, SkinDefinition skin) => skin != null && skin.Prefab != null &&
            !skin.PreviewOnly && (ownsSkin?.Invoke(character.Id, skin.Id, character.DefaultSkinId) ?? true);

        private bool HasSelectableSkin(CharacterDefinition character) => character != null &&
            character.Skins.Any(skin => IsSelectableSkin(character, skin));

        private SkinDefinition ResolveSelectableSkin(CharacterDefinition character, string skinId)
        {
            var skin = character?.GetSkin(skinId);
            if (IsSelectableSkin(character, skin))
                return skin;
            var defaultSkin = character?.GetSkin(character.DefaultSkinId);
            if (IsSelectableSkin(character, defaultSkin))
                return defaultSkin;
            return character?.Skins.FirstOrDefault(option => IsSelectableSkin(character, option));
        }

        private bool Show(CharacterDefinition character, SkinDefinition skin, bool persist, bool rememberOutfit = false)
        {
            if (skin == null || skin.Prefab == null)
            {
                Fail("皮肤资源缺失：" + (skin != null ? skin.Id : "null"));
                return false;
            }

            try
            {
                var driver = Current != null && Current.Root != null
                    ? Current.Root.GetComponent<CharacterInteractionDriver>()
                    : null;
                if (driver != null && driver.isActiveAndEnabled && persist)
                {
                    driver.BeginSwitch();
                }

                var existing = Current;
                if (existing != null && existing.Root != null && existing.CharacterId == character.Id && existing.SkinId == skin.Id)
                {
                    // Already showing the requested pair: keep the instance to avoid a needless swap.
                    BeginIdle(driver);
                }
                else
                {
                    var created = manager.ShowCharacter(character.Id, skin.Id);
                    BindDriver(created);
                    if (stage != null && !string.IsNullOrEmpty(stage.CurrentSceneId))
                    {
                        // Character prefabs carry the builder anchor; reapply the scene anchor so a
                        // switch never leaves the new instance at the prefab origin.
                        stage.Show(stage.CurrentSceneId);
                    }
                }

                CurrentCharacterId = character.Id;
                CurrentSkinId = skin.Id;
                LastError = string.Empty;
                if (persist)
                {
                    SaveSelection(rememberOutfit);
                }

                Changed?.Invoke();
                return true;
            }
            catch (Exception exception)
            {
                Fail(exception.Message);
                return false;
            }
        }

        private void BindDriver(CharacterInstance instance)
        {
            if (instance == null || instance.Root == null)
            {
                return;
            }

            var driver = instance.Root.GetComponent<CharacterInteractionDriver>();
            if (driver == null)
            {
                return;
            }

            if (LobbyActions.Supports(instance.Animator))
            {
                driver.enabled = false;
                return;
            }

            driver.Enter();
            driver.StateChanged += _ => Changed?.Invoke();
        }

        private static void BeginIdle(CharacterInteractionDriver driver)
        {
            if (driver != null && driver.isActiveAndEnabled)
            {
                driver.NotifySwitchFinished();
            }
        }

        private void SaveSelection(bool rememberOutfit)
        {
            try
            {
                var store = SettingsStore();
                var settings = store.Load();
                // Preserve the pre-upgrade pair before replacing the active character.
                if (!settings.CharacterOutfits.Any(entry => entry?.CharacterId == settings.SelectedCharacterId))
                    settings.RememberSkin(settings.SelectedCharacterId, settings.SelectedSkinId);
                if (rememberOutfit)
                    settings.RememberSkin(CurrentCharacterId, CurrentSkinId);
                settings.SelectedCharacterId = CurrentCharacterId;
                settings.SelectedSkinId = CurrentSkinId;
                store.Save(settings);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] could not persist character selection: " + exception.Message);
            }
        }

        private UserSettings LoadSettings()
        {
            try
            {
                return SettingsStore().Load();
            }
            catch (Exception)
            {
                return UserSettings.CreateDefault();
            }
        }

        private SettingsStore SettingsStore()
        {
            return storeFactory();
        }

        private void Fail(string message)
        {
            LastError = message;
            Debug.LogWarning("[PGRDesktop] character selection: " + message);
            Changed?.Invoke();
        }
    }
}
