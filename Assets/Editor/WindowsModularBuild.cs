using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PGRDesktop.Characters;
using PGRDesktop.Settings;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PGRDesktop
{
    public static partial class Build
    {
        public const string ModularOutputDirectory = "artifacts/win64-modular";
        private static readonly string[] OptionalVoiceLanguages = { "ja", "ca" };
        private const string CharacterRoot = "Assets/Content/Private/Characters";
        private const string ShopArtRoot = "Assets/Content/Private/Shop/Resources/Shop/";
        internal static bool BuildingModularPlayer { get; private set; }

        public static void WindowsModular()
        {
            var output = Path.GetFullPath(ModularOutputDirectory);
            // Staging replaces exported clips, so prepare their curves before bundling them.
            if (File.Exists(CharacterRoot + "/LivJimeng/source.json"))
                Editor.ContentBuilder.BuildLivJimeng();
            if (File.Exists(CharacterRoot + "/AlphaNimian/source.json"))
                Editor.ContentBuilder.BuildAlphaNimian();

            var source = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CharacterRoot + "/CharacterCatalog.asset");
            if (source == null)
                throw new BuildFailedException("The full character catalog is required for the offline installer.");
            var sourceErrors = source.Validate();
            if (sourceErrors.Count != 0)
                throw new BuildFailedException(string.Join(Environment.NewLine, sourceErrors));

            Directory.CreateDirectory(output);

            var temporary = "Assets/PGRModularBuild_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(temporary));
            var bundleOutput = Path.Combine(Path.GetFullPath("Library"), Path.GetFileName(temporary));
            Directory.CreateDirectory(bundleOutput);
            var relocated = new Stack<(string Source, string Destination)>();
            try
            {
                var assets = AssetDatabase.GetAllAssetPaths().Where(path => !AssetDatabase.IsValidFolder(path)).ToArray();
                var builds = new List<AssetBundleBuild>();
                var entries = new List<CharacterPackManifest.Entry>();
                var shopPaths = new HashSet<string>(StringComparer.Ordinal);
                foreach (var character in source.All)
                {
                    var skins = character.Skins.Where(skin => !skin.PreviewOnly).ToList();
                    if (skins.Count == 0)
                        continue;
                    if (!System.Text.RegularExpressions.Regex.IsMatch(character.Id, "^[a-z0-9]+(?:-[a-z0-9]+)*$") ||
                        skins.All(skin => skin.Id != character.DefaultSkinId))
                        throw new BuildFailedException("Invalid character component: " + character.Id);

                    var single = ScriptableObject.CreateInstance<CharacterCatalog>();
                    single.Characters.Add(new CharacterDefinition(character.Id, character.DisplayName,
                        character.DefaultSkinId, character.DefaultSceneId, skins) { Interactions = character.Interactions });
                    var catalogPath = temporary + "/" + character.Id + ".asset";
                    AssetDatabase.CreateAsset(single, catalogPath);

                    var artwork = ShopProduct.Catalog.Where(product =>
                        (product.Category == ShopCategory.Character && product.ContentId == character.Id) ||
                        (product.Category == ShopCategory.Skin &&
                            product.ContentId.StartsWith(character.Id + "/", StringComparison.Ordinal)))
                        .Select(product => product.Art).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    var characterAssets = new List<string> { catalogPath };
                    var addresses = new List<string> { CharacterPackManifest.CatalogAddress };
                    var voicePrefix = "resources/" + CharacterPackManifest.LobbyResourceFolder(character.Id) + "Voice/";
                    var voices = new List<CharacterPackManifest.VoiceEntry>();
                    var localizedAssets = new Dictionary<string, List<(string asset, string address)>>(StringComparer.Ordinal);
                    foreach (var asset in assets)
                    {
                        var address = GetResourceAddress(asset, character.Id, artwork);
                        if (address == null)
                            continue;
                        var language = OptionalVoiceLanguages.FirstOrDefault(code =>
                            address.StartsWith(voicePrefix + code + "/", StringComparison.OrdinalIgnoreCase));
                        if (language != null)
                        {
                            if (AssetDatabase.GetMainAssetTypeAtPath(asset) != typeof(AudioClip))
                                throw new BuildFailedException("Optional voice resource must be an AudioClip: " + asset);
                            if (!localizedAssets.TryGetValue(language, out var clips))
                                localizedAssets.Add(language, clips = new List<(string asset, string address)>());
                            clips.Add((asset, address));
                            continue;
                        }
                        characterAssets.Add(asset);
                        addresses.Add(address);
                        if (asset.StartsWith(ShopArtRoot, StringComparison.Ordinal))
                            shopPaths.Add(asset);
                    }

                    builds.Add(new AssetBundleBuild
                    {
                        assetBundleName = character.Id + ".bundle",
                        assetNames = characterAssets.ToArray(),
                        addressableNames = addresses.ToArray()
                    });
                    foreach (var language in OptionalVoiceLanguages)
                    {
                        if (!localizedAssets.TryGetValue(language, out var clips))
                            continue;
                        builds.Add(new AssetBundleBuild
                        {
                            assetBundleName = CharacterPackManifest.VoiceBundleName(character.Id, language),
                            assetNames = clips.Select(clip => clip.asset).ToArray(),
                            addressableNames = clips.Select(clip => clip.address).ToArray()
                        });
                        voices.Add(new CharacterPackManifest.VoiceEntry { language = language });
                    }
                    entries.Add(new CharacterPackManifest.Entry
                    {
                        id = character.Id,
                        displayName = character.DisplayName,
                        skins = skins.Select(skin => skin.DisplayName).ToArray(),
                        voices = voices.ToArray()
                    });
                }

                AssetDatabase.SaveAssets();
                var bundles = BuildPipeline.BuildAssetBundles(bundleOutput, builds.ToArray(),
                    BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,
                    BuildTarget.StandaloneWindows64);
                if (bundles == null)
                    throw new BuildFailedException("Character component build failed.");
                foreach (var bundle in bundles.GetAllAssetBundles())
                {
                    if (bundles.GetAllDependencies(bundle).Length > 0)
                        throw new BuildFailedException("Character component depends on another component: " + bundle);
                }

                // Unity includes every Resources folder in the player. Preserve the GUIDs while
                // excluding these inputs from the core build, then restore their authoring paths.
                var resourceFolders = Directory.GetDirectories(CharacterRoot, "Resources", SearchOption.AllDirectories);
                foreach (var folder in resourceFolders)
                {
                    var path = folder.Replace('\\', '/');
                    MoveForBuild(path, path + "_PGRModular", relocated);
                }
                foreach (var asset in shopPaths)
                    MoveForBuild(asset, temporary + "/" + Path.GetFileName(asset), relocated);

                BuildingModularPlayer = true;
                var report = BuildWindowsPlayer(output, BuildOptions.DetailedBuildReport | BuildOptions.CleanBuildCache);
                var leaked = report.packedAssets.SelectMany(packed => packed.contents)
                    .Select(item => item.sourceAssetPath)
                    .FirstOrDefault(path => path != null && (path.StartsWith(CharacterRoot + "/", StringComparison.Ordinal) ||
                        shopPaths.Contains(ShopArtRoot + Path.GetFileName(path)) && path.StartsWith(temporary, StringComparison.Ordinal)));
                if (leaked != null)
                    throw new BuildFailedException("Character asset leaked into the core player: " + leaked);

                var data = Path.Combine(output, "PGRDesktop_Data");
                var destination = Path.Combine(data, CharacterPackManifest.FolderName);
                Directory.CreateDirectory(destination);
                foreach (var entry in entries)
                {
                    entry.bytes = CopyPack(entry.id + ".bundle", bundleOutput, destination);
                    foreach (var voice in entry.voices)
                        voice.bytes = CopyPack(CharacterPackManifest.VoiceBundleName(entry.id, voice.language), bundleOutput, destination);
                }
                File.WriteAllText(Path.Combine(data, CharacterPackManifest.FileName),
                    JsonUtility.ToJson(new CharacterPackManifest { characters = entries.ToArray() }, true));
            }
            finally
            {
                BuildingModularPlayer = false;
                var restoreErrors = new List<string>();
                while (relocated.Count > 0)
                {
                    var move = relocated.Pop();
                    var error = AssetDatabase.MoveAsset(move.Destination, move.Source);
                    if (!string.IsNullOrEmpty(error))
                        restoreErrors.Add(move.Destination + ": " + error);
                }
                if (restoreErrors.Count > 0)
                    throw new BuildFailedException("Could not restore authoring assets: " + string.Join("; ", restoreErrors));
                AssetDatabase.DeleteAsset(temporary);
                Directory.Delete(bundleOutput, true);
            }
        }

        private static long CopyPack(string name, string source, string destination)
        {
            var bundled = Path.Combine(destination, name);
            File.Copy(Path.Combine(source, name), bundled, overwrite: true);
            var bytes = new FileInfo(bundled).Length;
            Debug.Log($"[PGRDesktop] Component {name}: {bytes} bytes");
            return bytes;
        }

        private static string GetResourceAddress(string asset, string characterId, HashSet<string> artwork)
        {
            var resources = asset.IndexOf("/Resources/", StringComparison.Ordinal);
            if (resources < 0)
                return null;
            var path = asset.Substring(resources + "/Resources/".Length);
            path = Path.ChangeExtension(path, null);
            var file = Path.GetFileName(path);
            var matchingPortrait = (path.StartsWith("CharacterPortraits/", StringComparison.Ordinal) ||
                path.StartsWith("CharacterThumbnails/", StringComparison.Ordinal)) &&
                (file == characterId || file.StartsWith(characterId + "_", StringComparison.Ordinal));
            var matchingLobby = path.StartsWith(CharacterPackManifest.LobbyResourceFolder(characterId), StringComparison.Ordinal);
            if ((asset.StartsWith(CharacterRoot + "/", StringComparison.Ordinal) && (matchingPortrait || matchingLobby)) ||
                (asset.StartsWith(ShopArtRoot, StringComparison.Ordinal) && artwork.Contains(file)))
                return "resources/" + path;
            return null;
        }

        private static void MoveForBuild(string source, string destination, Stack<(string, string)> relocated)
        {
            var error = AssetDatabase.MoveAsset(source, destination);
            if (!string.IsNullOrEmpty(error))
                throw new BuildFailedException(source + ": " + error);
            relocated.Push((source, destination));
        }
    }

    // The callback receives the player-build scene copy, leaving the authoring scene intact.
    internal sealed class ModularHomeScene : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (!Build.BuildingModularPlayer)
                return;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var trial in root.GetComponentsInChildren<CharacterShaderTrial>(true))
                    UnityEngine.Object.DestroyImmediate(trial);

                foreach (var manager in root.GetComponentsInChildren<CharacterManager>(true))
                {
                    manager.Catalog = null;
                    var embedded = manager.Parent != null ? manager.Parent.Find("Character") : null;
                    if (embedded != null)
                        UnityEngine.Object.DestroyImmediate(embedded.gameObject);
                }
            }
        }
    }
}
