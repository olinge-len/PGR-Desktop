using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PGRDesktop.Characters;
using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Editor
{
    /// <summary>
    /// Renders one portrait per character skin into a private Resources folder so the runtime can show
    /// thumbnails without shipping any extra scene. Thumbnails are private content (git ignored).
    /// </summary>
    public static class CharacterThumbnailBuilder
    {
        public const string ThumbnailFolder = "Assets/Content/Private/Characters/Resources/CharacterThumbnails";
        private const string PortraitFolder = "Assets/Content/Private/Characters/Resources/CharacterPortraits";
        internal const string CatalogPath = "Assets/Content/Private/Characters/CharacterCatalog.asset";
        private const int Width = 384;
        private const int Height = 512;

        [MenuItem("PGR Desktop/Rebuild Character Thumbnails")]
        public static void Rebuild()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CatalogPath);
            if (catalog == null)
            {
                throw new InvalidOperationException("The character catalog must be built before regenerating thumbnails.");
            }

            foreach (var path in BuildAll(catalog))
            {
                Debug.Log("[PGRDesktop] thumbnail: " + path);
            }
        }

        public static List<string> BuildAll(CharacterCatalog catalog, string characterId = null, string skinId = null)
        {
            var messages = new List<string>();
            if (catalog == null || catalog.Characters == null)
            {
                return messages;
            }

            Directory.CreateDirectory(ThumbnailFolder);
            foreach (var character in catalog.Characters)
            {
                if (character == null || character.Skins == null || (characterId != null && character.Id != characterId))
                {
                    continue;
                }

                foreach (var skin in character.Skins)
                {
                    if (skin == null || skin.Prefab == null || (skinId != null && skin.Id != skinId))
                    {
                        continue;
                    }

                    var portrait = $"{PortraitFolder}/{character.Id}_{skin.Id}.png";
                    var characterPortrait = $"{PortraitFolder}/{character.Id}.png";
                    var hasPortraits = File.Exists(portrait) &&
                        (skin.Id != character.DefaultSkinId || File.Exists(characterPortrait));
                    var path = hasPortraits ? portrait : RenderSkin(character.Id, skin.Id, skin.Prefab);
                    if (path != null)
                    {
                        messages.Add(path);
                    }
                }
            }

            AssetDatabase.Refresh();
            return messages;
        }

        private static string RenderSkin(string characterId, string skinId, GameObject prefab)
        {
            var path = ThumbnailFolder + "/" + $"{characterId}_{skinId}.png";
            GameObject instance = null;
            GameObject cameraObject = null;
            RenderTexture renderTexture = null;
            Texture2D texture = null;
            var previous = RenderTexture.active;
            var createdLights = new List<GameObject>();
            try
            {
                instance = (GameObject)UnityEngine.Object.Instantiate(prefab);
                instance.transform.position = new Vector3(1000f, 0f, 1000f);
                instance.transform.rotation = Quaternion.identity;
                var isSelena = characterId == ContentBuilder.SelenaId;
                var isLivJimeng = characterId == ContentBuilder.LivJimengId;
                var useHeadFraming = characterId == ContentBuilder.PyroathId || isSelena || isLivJimeng;
                if (useHeadFraming)
                {
                    var controller = instance.GetComponent<Animator>()?.runtimeAnimatorController;
                    controller?.animationClips.FirstOrDefault(clip => clip.name == "StandAct0101")?.SampleAnimation(instance, 0f);
                    instance.GetComponentInChildren<FaceLightingBasis>()?.Refresh();
                }

                var bounds = ComputeBounds(instance);
                var center = bounds.center;
                var height = Mathf.Max(0.5f, bounds.size.y);
                var distance = height * 1.75f;
                if (useHeadFraming)
                {
                    var head = instance.GetComponentsInChildren<Transform>().First(bone => bone.name == "Bip001Head");
                    height = head.position.y - instance.transform.position.y;
                    center.x = head.position.x;
                    center.y = instance.transform.position.y + height * (isSelena ? 0.76f : isLivJimeng ? 0.78f : 0.66f);
                    if (isSelena || isLivJimeng || skinId == ShimmerLobbyEffects.SkinId)
                        center.z = instance.transform.position.z;
                    distance = height * (isSelena || isLivJimeng ? 1.12f : 2.03f);
                }
                cameraObject = new GameObject("ThumbnailCamera");
                var camera = cameraObject.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.10f, 0.12f, 0.16f, 1f);
                camera.fieldOfView = 34f;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 30f;
                cameraObject.transform.position = new Vector3(center.x, center.y, center.z + distance);
                cameraObject.transform.LookAt(new Vector3(center.x, center.y + height * 0.035f, center.z));

                var lightScale = useHeadFraming ? 0.45f : 1f;
                createdLights.Add(CreateLight("ThumbKey", new Color(1f, 0.96f, 0.92f), 2.4f * lightScale, Quaternion.Euler(18f, 200f, 0f)));
                createdLights.Add(CreateLight("ThumbFill", new Color(0.75f, 0.85f, 1f), 1.1f * lightScale, Quaternion.Euler(10f, 20f, 0f)));
                createdLights.Add(CreateLight("ThumbRim", new Color(1f, 0.9f, 0.9f), 0.9f * lightScale, Quaternion.Euler(-10f, 150f, 0f)));

                renderTexture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                if (isSelena)
                {
                    var descriptor = renderTexture.descriptor;
                    descriptor.msaaSamples = 4;
                    renderTexture.antiAliasing = SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor);
                }
                camera.targetTexture = renderTexture;
                camera.Render();

                RenderTexture.active = renderTexture;
                texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                RenderTexture.active = previous;

                var pixels = texture.GetPixels32();
                var background = pixels[0];
                if (!pixels.Any(pixel => !pixel.Equals(background)))
                    throw new InvalidOperationException("The portrait rendered only its background.");
                File.WriteAllBytes(path, texture.EncodeToPNG());

                AssetDatabase.ImportAsset(path);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                }

                return path;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] thumbnail failed for " + characterId + "/" + skinId + ": " + exception.Message);
                return null;
            }
            finally
            {
                RenderTexture.active = previous;
                if (texture != null)
                    UnityEngine.Object.DestroyImmediate(texture);

                if (cameraObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(cameraObject);
                }

                foreach (var light in createdLights)
                {
                    UnityEngine.Object.DestroyImmediate(light);
                }

                if (instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }

                if (renderTexture != null)
                {
                    renderTexture.Release();
                    UnityEngine.Object.DestroyImmediate(renderTexture);
                }
            }
        }

        private static Bounds ComputeBounds(GameObject instance)
        {
            var renderers = instance.GetComponentsInChildren<Renderer>()
                .Where(renderer => renderer.enabled && (renderer is SkinnedMeshRenderer || renderer is MeshRenderer))
                .ToArray();
            if (renderers.Length == 0)
            {
                return new Bounds(instance.transform.position, Vector3.one);
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        private static GameObject CreateLight(string name, Color color, float intensity, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.rotation = rotation;
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            return go;
        }
    }
}
