using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PGRDesktop.Settings;
using UnityEngine;

namespace PGRDesktop.Characters
{
    [Serializable]
    public sealed class CharacterPackManifest
    {
        public const string FolderName = "CharacterPacks";
        public const string FileName = "character-packs.json";
        public const string CatalogAddress = "catalog";

        public Entry[] characters;

        public static string LobbyResourceFolder(string characterId) =>
            characterId == LobbyActions.PyroathCharacterId ? "PyroathLobby/" : $"Lobby/{characterId}/";

        public static string VoiceBundleName(string characterId, string language) => $"{characterId}.voice-{language}.bundle";

        internal static string VoiceLanguageCode(LobbyVoiceLanguage language) => language switch
        {
            LobbyVoiceLanguage.Japanese => "ja",
            LobbyVoiceLanguage.Cantonese => "ca",
            _ => null
        };

        [Serializable]
        public sealed class Entry
        {
            public string id;
            public string displayName;
            public string[] skins;
            public long bytes;
            public VoiceEntry[] voices;
        }

        [Serializable]
        public sealed class VoiceEntry
        {
            public string language;
            public long bytes;
        }
    }

    internal static class CharacterPacks
    {
        private static readonly List<AssetBundle> Bundles = new List<AssetBundle>();
        private static readonly Dictionary<string, AssetBundle> ResourcesByName =
            new Dictionary<string, AssetBundle>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> InstalledVoiceLanguages = new HashSet<string>(StringComparer.Ordinal);
        private static CharacterCatalog catalog;

        public static bool HasVoiceLanguage(LobbyVoiceLanguage language)
        {
            var code = CharacterPackManifest.VoiceLanguageCode(language);
            return code == null || Application.isEditor || InstalledVoiceLanguages.Contains(code);
        }

        // Source scenes keep their authoring catalog. The modular build clears that reference.
        public static CharacterCatalog LoadCatalog()
        {
            if (catalog != null)
                return catalog;

            catalog = ScriptableObject.CreateInstance<CharacterCatalog>();
            try
            {
                var manifestPath = Path.Combine(Application.dataPath, CharacterPackManifest.FileName);
                var entries = JsonUtility.FromJson<CharacterPackManifest>(File.ReadAllText(manifestPath)).characters;
                foreach (var entry in entries)
                    Load(entry);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] 无法读取角色组件清单：" + exception.Message);
            }

            Debug.Log("[PGRDesktop] 已安装角色：" + string.Join(", ", catalog.Characters.ConvertAll(item => item.Id)));
            return catalog;
        }

        private static void Load(CharacterPackManifest.Entry entry)
        {
            AssetBundle bundle = null;
            try
            {
                var path = Path.Combine(Application.dataPath, CharacterPackManifest.FolderName, entry.id + ".bundle");
                var file = new FileInfo(path);
                if (!file.Exists)
                    return;
                if (file.Length != entry.bytes)
                    throw new InvalidDataException("组件文件大小与安装清单不一致");

                bundle = AssetBundle.LoadFromFile(path);
                var component = bundle != null ? bundle.LoadAsset<CharacterCatalog>(CharacterPackManifest.CatalogAddress) : null;
                if (component == null || component.Characters.Count != 1 || component.Get(entry.id) == null ||
                    component.Validate().Count != 0 || catalog.Get(entry.id) != null)
                    throw new InvalidDataException("角色清单无效");

                RegisterResources(bundle, bundle.GetAllAssetNames()
                    .Where(name => name.StartsWith("resources/", StringComparison.OrdinalIgnoreCase)).ToArray());
                catalog.Characters.Add(component.Characters[0]);
                foreach (var voice in entry.voices ?? Array.Empty<CharacterPackManifest.VoiceEntry>())
                    LoadVoice(entry.id, voice);
            }
            catch (Exception exception)
            {
                if (bundle != null && !Bundles.Contains(bundle))
                    bundle.Unload(true);
                Debug.LogWarning($"[PGRDesktop] 角色组件 {entry.id} 无法加载，请使用安装包修复：{exception.Message}");
            }
        }

        private static void LoadVoice(string characterId, CharacterPackManifest.VoiceEntry voice)
        {
            if (voice == null || (voice.language != "ja" && voice.language != "ca"))
                return;

            AssetBundle bundle = null;
            try
            {
                var file = new FileInfo(Path.Combine(Application.dataPath, CharacterPackManifest.FolderName,
                    CharacterPackManifest.VoiceBundleName(characterId, voice.language)));
                if (!file.Exists)
                    return;
                if (file.Length != voice.bytes)
                    throw new InvalidDataException("语音组件文件大小与安装清单不一致");

                bundle = AssetBundle.LoadFromFile(file.FullName);
                var names = bundle != null ? bundle.GetAllAssetNames() : Array.Empty<string>();
                var prefix = $"resources/{CharacterPackManifest.LobbyResourceFolder(characterId)}Voice/{voice.language}/";
                if (names.Length == 0 || names.Any(name => !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("语音组件内容无效");

                RegisterResources(bundle, names);
                InstalledVoiceLanguages.Add(voice.language);
            }
            catch (Exception exception)
            {
                if (bundle != null && !Bundles.Contains(bundle))
                    bundle.Unload(true);
                Debug.LogWarning($"[PGRDesktop] 语音组件 {characterId}/{voice.language} 无法加载，请使用安装包修复：{exception.Message}");
            }
        }

        private static void RegisterResources(AssetBundle bundle, string[] names)
        {
            if (names.Any(ResourcesByName.ContainsKey))
                throw new InvalidDataException("组件中存在重复的资源地址");
            foreach (var name in names)
                ResourcesByName.Add(name, bundle);
            Bundles.Add(bundle);
        }

        public static T LoadResource<T>(string path) where T : UnityEngine.Object
        {
            var address = "resources/" + path;
            if (ResourcesByName.TryGetValue(address, out var bundle))
                return bundle.LoadAsset<T>(address);
            return Resources.Load<T>(path);
        }
    }
}
