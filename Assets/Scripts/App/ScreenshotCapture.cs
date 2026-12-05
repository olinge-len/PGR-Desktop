using System;
using System.Linq;
using UnityEngine;

namespace PGRDesktop.App
{
    public static class ScreenshotCapture
    {
        public static Texture2D CaptureStage(Camera camera, int width, int height, Canvas overlay = null, RectInt? crop = null)
        {
            if (camera == null)
            {
                throw new ArgumentNullException(nameof(camera));
            }

            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            Texture2D texture = null;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                if (overlay != null)
                {
                    RenderOverlay(overlay, target);
                }
                RenderTexture.active = target;
                var region = crop ?? new RectInt(0, 0, width, height);
                texture = new Texture2D(region.width, region.height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(region.x, region.y, region.width, region.height), 0, 0, false);
                texture.Apply(false, false);
                return texture;
            }
            catch
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static void RenderOverlay(Canvas canvas, RenderTexture target)
        {
            if (canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera != null)
            {
                var uiCamera = canvas.worldCamera;
                var previousTarget = uiCamera.targetTexture;
                try
                {
                    uiCamera.targetTexture = target;
                    Canvas.ForceUpdateCanvases();
                    uiCamera.Render();
                }
                finally
                {
                    uiCamera.targetTexture = previousTarget;
                    Canvas.ForceUpdateCanvases();
                }
                return;
            }

            const int uiLayer = 5;
            var previousMode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            var previousPlaneDistance = canvas.planeDistance;
            var objects = canvas.GetComponentsInChildren<Transform>(true);
            var layers = objects.Select(item => item.gameObject.layer).ToArray();
            var cameraObject = new GameObject("Offscreen UI Camera", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave };
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.cullingMask = 1 << uiLayer;
            camera.clearFlags = CameraClearFlags.Depth;
            camera.orthographic = true;
            camera.nearClipPlane = 0.01f;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.targetTexture = target;
            try
            {
                foreach (var item in objects)
                {
                    item.gameObject.layer = uiLayer;
                }
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                Canvas.ForceUpdateCanvases();
                camera.Render();
            }
            finally
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousPlaneDistance;
                for (var index = 0; index < objects.Length; index++)
                {
                    objects[index].gameObject.layer = layers[index];
                }
                camera.targetTexture = null;
                UnityEngine.Object.Destroy(cameraObject);
            }
        }

        public static void MakeOpaque(Texture2D texture)
        {
            if (texture == null)
            {
                throw new ArgumentNullException(nameof(texture));
            }

            var pixels = texture.GetPixels32();
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i].a = 255;
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
        }
    }
}
