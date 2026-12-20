using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PGRDesktop.App;
using PGRDesktop.Settings;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace PGRDesktop.Home
{
    internal sealed class IdleWallpaperView : IDisposable
    {
        private readonly Canvas canvas;
        private readonly RawImage image;
        private readonly VideoPlayer video;
        private readonly WallpaperEngineWindow engine = new WallpaperEngineWindow();
        private readonly bool preview;
        private readonly Action close;
        private readonly IdleWallpaperSettings settings;
        private readonly string engineExecutable;
        private readonly List<IdleWallpaperItem> playlist;
        private readonly HashSet<string> broken = new HashSet<string>();
        private Texture2D ownedImage;
        private IdleWallpaperItem current;
        private int next;
        private double changeAt;
        private double readyBy;
        private bool engineRaised;
        private bool runningVideo;
        private bool disposed;

        internal bool IsPreview => preview;

        internal IdleWallpaperView(Transform parent, IdleWallpaperSettings config, IdleWallpaperLibrary library,
            bool preview, IdleWallpaperItem preferred, Action close)
        {
            this.preview = preview;
            this.close = close;
            settings = config;
            engineExecutable = library.EngineExecutable;
            playlist = library.Entries(config).Where(item => item.Selected(config)).ToList();
            if (config.Order == IdleWallpaperOrder.Shuffle)
                for (var i = playlist.Count - 1; i > 0; i--)
                {
                    var pick = UnityEngine.Random.Range(0, i + 1);
                    (playlist[i], playlist[pick]) = (playlist[pick], playlist[i]);
                }
            if (preferred != null)
            {
                playlist.RemoveAll(item => item.Id == preferred.Id);
                playlist.Insert(0, preferred);
            }
            if (playlist.Count == 0) playlist.AddRange(IdleWallpaperLibrary.BuiltIns);

            var go = new GameObject("IdleWallpaper", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;

            var surface = HomeUIController.CreateStretch("ReturnSurface", (RectTransform)go.transform,
                Vector2.zero, Vector2.zero);
            var background = surface.gameObject.AddComponent<Image>();
            background.color = Color.black;
            var button = surface.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = background;
            button.onClick.AddListener(() => close());

            image = HomeUIController.CreateStretch("WallpaperImage", surface, Vector2.zero, Vector2.zero)
                .gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            video = go.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.source = VideoSource.Url;
            video.isLooping = true;
            video.renderMode = VideoRenderMode.APIOnly;
            video.audioOutputMode = settings.PlayVideoAudio ? VideoAudioOutputMode.Direct : VideoAudioOutputMode.None;
            video.prepareCompleted += StartVideo;
            video.errorReceived += VideoError;
        }

        internal bool Start(double now) => Advance(now);

        internal void Tick(double now)
        {
            if (disposed) return;
            if (engine.Opened)
            {
                if (WallpaperEngineWindow.WasClicked())
                {
                    close();
                    return;
                }
                if (!engine.PlayerOrPopupFocused)
                {
                    // Don't leave a topmost scene in front of an unrelated app.
                    broken.Add(current.Id);
                    if (!Advance(now)) close();
                    return;
                }
                if (!engineRaised && engine.Visible)
                {
                    engine.KeepAboveDesktop();
                    engineRaised = true;
                }
                if ((!engineRaised && now >= readyBy) || (engineRaised && !engine.Visible))
                {
                    engine.Dispose();
                    // Keep the same wallpaper's preview if the pop-out is refused or closed.
                }
            }
            if (runningVideo && video.texture != null && image.texture != video.texture)
                image.texture = video.texture;
            else if (runningVideo && video.texture == null && now >= readyBy)
            {
                broken.Add(current.Id);
                if (!Advance(now)) close();
                return;
            }
            if (current != null && broken.Contains(current.Id))
            {
                if (!Advance(now)) close();
                return;
            }
            if (!preview && settings.Order != IdleWallpaperOrder.Fixed && playlist.Count > 1 && now >= changeAt)
            {
                if (!Advance(now)) close();
                return;
            }
            ApplyFit();
        }

        private bool Advance(double now)
        {
            ClearMedia();
            for (var i = 0; i < playlist.Count; i++)
            {
                var item = playlist[next];
                next = (next + 1) % playlist.Count;
                if (broken.Contains(item.Id)) continue;
                current = item;
                if (TryShow(item, now))
                {
                    changeAt = now + settings.RotateSeconds;
                    ApplyFit();
                    return true;
                }
                broken.Add(item.Id);
            }

            // Missing removable media or unavailable Wallpaper Engine must never leave a black idle screen.
            foreach (var builtin in IdleWallpaperLibrary.BuiltIns)
            {
                if (playlist.Exists(item => item.Id == builtin.Id)) continue;
                current = builtin;
                if (TryShow(builtin, now))
                {
                    playlist.Add(builtin);
                    next = playlist.Count - 1;
                    changeAt = now + settings.RotateSeconds;
                    ApplyFit();
                    return true;
                }
            }
            return false;
        }

        private bool TryShow(IdleWallpaperItem item, double now)
        {
            switch (item.Kind)
            {
                case IdleWallpaperKind.BuiltIn:
                    image.texture = Resources.Load<Texture2D>(item.Path);
                    return image.texture != null;
                case IdleWallpaperKind.Image:
                    return LoadImage(item.Path);
                case IdleWallpaperKind.Video:
                    if (!File.Exists(item.Path) || !Uri.TryCreate(item.Path, UriKind.Absolute, out var url) || !url.IsFile)
                        return false;
                    ShowStandbyImage(item);
                    video.url = url.AbsoluteUri;
                    runningVideo = true;
                    readyBy = now + 10;
                    video.Prepare();
                    return true;
                case IdleWallpaperKind.Scene:
                    if (settings.AllowEngineScenes && engine.Open(engineExecutable, item.Path))
                    {
                        ShowStandbyImage(item);
                        readyBy = now + 10;
                        return true;
                    }
                    return LoadImage(item.Preview);
                default:
                    return false;
            }
        }

        private void ShowStandbyImage(IdleWallpaperItem item)
        {
            if (LoadImage(item.Preview)) return;
            image.texture = Resources.Load<Texture2D>(IdleWallpaperLibrary.BuiltIns[0].Path);
        }

        private bool LoadImage(string file)
        {
            if (!IdleWallpaperLibrary.TryLocal(file, out var kind) || kind != IdleWallpaperKind.Image) return false;
            try
            {
                if (!File.Exists(file) || new FileInfo(file).Length > 48L * 1024 * 1024) return false;
                var encoded = File.ReadAllBytes(file);
                if (!IdleImageSize.TryRead(encoded, out var width, out var height) ||
                    width > SystemInfo.maxTextureSize || height > SystemInfo.maxTextureSize ||
                    (long)width * height > 40_000_000)
                    return false;
                ownedImage = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                if (!ImageConversion.LoadImage(ownedImage, encoded, true))
                {
                    Object.Destroy(ownedImage);
                    ownedImage = null;
                    return false;
                }
                image.texture = ownedImage;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                return false;
            }
        }

        private void StartVideo(VideoPlayer source)
        {
            if (!runningVideo || disposed) return;
            if (settings.PlayVideoAudio && source.audioTrackCount > 0)
                source.SetDirectAudioVolume(0, AudioListener.volume);
            source.Play();
        }

        private void VideoError(VideoPlayer source, string message)
        {
            if (runningVideo && current != null) broken.Add(current.Id);
        }

        private void ApplyFit()
        {
            var texture = image.texture;
            var target = image.rectTransform;
            var size = ((RectTransform)target.parent).rect.size;
            if (texture == null || size.x <= 0f || size.y <= 0f) return;
            var aspect = (float)texture.width / texture.height;
            var screen = size.x / size.y;
            image.uvRect = CoverUv(aspect, screen, settings.Fit);
            target.offsetMin = target.offsetMax = Vector2.zero;
            if (settings.Fit != IdleWallpaperFit.Fit) return;
            var margin = aspect > screen ? new Vector2(0f, (size.y - size.x / aspect) / 2f)
                : new Vector2((size.x - size.y * aspect) / 2f, 0f);
            target.offsetMin = margin;
            target.offsetMax = -margin;
        }

        internal static Rect CoverUv(float image, float screen, IdleWallpaperFit fit)
        {
            if (fit != IdleWallpaperFit.Fill || image <= 0f || screen <= 0f) return new Rect(0, 0, 1, 1);
            var x = Mathf.Min(1f, screen / image);
            var y = Mathf.Min(1f, image / screen);
            return new Rect((1f - x) * 0.5f, (1f - y) * 0.5f, x, y);
        }

        private void ClearMedia()
        {
            engine.Dispose();
            engineRaised = false;
            if (runningVideo) video.Stop();
            runningVideo = false;
            video.url = string.Empty;
            image.texture = null;
            if (ownedImage != null) Object.Destroy(ownedImage);
            ownedImage = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ClearMedia();
            canvas.gameObject.SetActive(false);
            Object.Destroy(canvas.gameObject);
        }
    }
}
