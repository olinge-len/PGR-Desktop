using System;
using UnityEngine;

namespace PGRDesktop.Scenes
{
    public sealed class WeddingEnvironment : MonoBehaviour
    {
        [Serializable]
        public sealed class LightingPreset
        {
            public GameObject Directional;
            public SceneLightmapSet Lightmaps;
            public Material Sky;
            public Color Ambient;
            public LobbyCharacterLighting Character;
            public Cubemap SkyCube;
            public Color FogTint;
            public Vector4 FogRange;
            public Color HorizonTint;
            public float SeaDaylight;
        }

        [Serializable]
        public sealed class SceneMotion
        {
            public GameObject Target;
            public AnimationClip Clip;
            public int Preset;
        }

        [Serializable]
        public struct EffectTint
        {
            public Renderer Renderer;
            public Color Day, Night;
        }

        internal static bool IsNight(DateTime localTime) => localTime.Hour >= 19 || localTime.Hour < 6;

        public LightingPreset[] Presets;
        public int DefaultPreset;
        public SceneMotion[] Motion;
        public Renderer[] Water;
        public Renderer[] Atmosphere;
        public GameObject NightStars;
        public EffectTint[] EffectTints;
        public HangarFloorReflection FloorReflection;
        public int CurrentPreset { get; private set; } = -1;
        public LobbyCharacterLighting CurrentLighting => Presets[CurrentPreset < 0 ? DefaultPreset : CurrentPreset].Character;

        public bool SetNight(bool night)
        {
            var index = night ? 1 : 0;
            if (index == CurrentPreset)
                return false;
            CurrentPreset = index;
            return true;
        }

        public void Apply()
        {
            if (CurrentPreset < 0)
                CurrentPreset = DefaultPreset;
            var preset = Presets[CurrentPreset];
            var sun = RenderSettings.sun;
            if (sun != null && sun.transform.IsChildOf(transform))
                RenderSettings.sun = null;
            foreach (var item in Presets)
                item.Directional.SetActive(item == preset);
            // RenderSettings.sun is shared by all stages; don't set it to a stage-local light.
            RenderSettings.skybox = preset.Sky;
            RenderSettings.ambientLight = preset.Ambient;
            if (NightStars != null)
                NightStars.SetActive(CurrentPreset == 1);
            if (Motion != null)
                foreach (var motion in Motion)
                    if (motion.Preset == CurrentPreset)
                        motion.Clip.SampleAnimation(motion.Target, motion.Clip.length);

            preset.Lightmaps.Apply();
            FloorReflection?.Invalidate();
            var block = new MaterialPropertyBlock();
            if (EffectTints != null)
                foreach (var effect in EffectTints)
                {
                    var tint = CurrentPreset == 1 ? effect.Night : effect.Day;
                    effect.Renderer.GetPropertyBlock(block);
                    block.SetColor("_TintColor", tint);
                    effect.Renderer.SetPropertyBlock(block);
                    effect.Renderer.enabled = tint.a > 0.001f;
                }
            // Far islands, hills and decorative meshes don't all have lightmap
            // entries. Atmosphere is a scene pass, not a property of baked meshes.
            foreach (var renderer in Atmosphere)
            {
                renderer.GetPropertyBlock(block);
                block.SetVector("_WeddingHorizon", preset.HorizonTint);
                block.SetFloat("_WeddingBackdrop", renderer.name.Contains("23Shan", StringComparison.Ordinal) ? 1f : 0f);
                block.SetFloat("_WeddingDaylight", preset.SeaDaylight);
                block.SetFloat("_WeddingNightFill", 1f - preset.SeaDaylight);
                block.SetColor("_HazeTint", preset.FogTint);
                block.SetVector("_HazeRange", preset.FogRange);
                block.SetTexture("_EnvironmentCube", preset.Lightmaps.EnvironmentReflection);
                renderer.SetPropertyBlock(block);
            }
            foreach (var renderer in Water)
            {
                renderer.GetPropertyBlock(block);
                block.SetTexture("_EnvironmentCube", preset.SkyCube);
                block.SetColor("_FogTint", preset.FogTint);
                block.SetVector("_FogRange", preset.FogRange);
                block.SetVector("_WeddingHorizon", preset.HorizonTint);
                block.SetFloat("_SeaDaylight", preset.SeaDaylight);
                renderer.SetPropertyBlock(block);
            }
        }

        private void Update()
        {
            if (Motion == null)
                return;
            foreach (var motion in Motion)
                if (motion.Preset < 0 && motion.Clip.length > 0f)
                    motion.Clip.SampleAnimation(motion.Target, Mathf.Repeat(Time.time, motion.Clip.length));
        }
    }
}
