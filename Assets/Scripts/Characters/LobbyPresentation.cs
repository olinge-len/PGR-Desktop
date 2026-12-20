using System;
using System.Collections.Generic;
using PGRDesktop.Settings;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PGRDesktop.Characters
{
    internal sealed class LobbyPresentation
    {
        private static readonly string ResourceFolder = CharacterPackManifest.LobbyResourceFolder(LobbyActions.PyroathCharacterId);
        private const float BlendDuration = 0.18f;
        private const float ActionBlendDuration = 0.16f;
        private Animator animator;
        private Transform root;
        private Transform livRig, livPelvis, livHead;
        private Vector3 livRigRest;
        private Vector3 livRight;
        private int actionHash;
        private bool enteredAction;
        private float clipDuration;
        private readonly List<AnimatorClipInfo> clipInfo = new List<AnimatorClipInfo>(1);
        private bool ending;
        private float returnTime;
        private float returnFade;

        private AudioSource voice;
        private LobbyAnimationEventReceiver soundEffects;
        private AudioSource trailingVoice;
        private LobbySubtitle subtitle;
        private LobbyVoiceLanguage spokenLanguage;
        private bool useMandarinSubtitle;
        private readonly List<PyroathLobbyEffect> effects = new List<PyroathLobbyEffect>(2);
        private readonly System.Collections.Generic.List<(GameObject Object, AnimationClip Motion)> authoredEffects = new();
        private bool finishVoice;
        private AnimationCurve fadeTrack;
        private CanvasGroup fade;
        private CameraMotion nearCamera, farCamera;
        private VectorTrack translation, rotation;
        private VectorTrack farTranslation, farRotation;
        private AnimationCurve nearLens, farLens;
        private float nearClip, nearFarClip;
        private WeddingCinematic wedding;
        internal bool HideDesktopUi { get; private set; }
        private float cameraBlendRemaining;

        public bool IsPlaying => actionHash != 0;

        public string CurrentSubtitle
        {
            get
            {
                var source = voice != null ? voice : trailingVoice;
                if (subtitle == null || source == null || !source.isPlaying)
                    return string.Empty;

                return subtitle.Evaluate(spokenLanguage, (float)source.timeSamples / source.clip.frequency, useMandarinSubtitle);
            }
        }

        internal static string EvaluateSubtitle(string json, LobbyVoiceLanguage language, float time, bool useMandarin)
            => JsonUtility.FromJson<LobbySubtitle>(json)?.Evaluate(language, time, useMandarin) ?? string.Empty;

        [Serializable]
        private sealed class LobbySubtitle
        {
            public string text, japaneseText, cantoneseText;
            public SubtitleWindow mandarin;
            public SubtitleWindow japanese;
            public SubtitleWindow cantonese;
            public SubtitleSegment[] mandarinSegments, japaneseSegments, cantoneseSegments;

            internal string Evaluate(LobbyVoiceLanguage spokenLanguage, float time, bool useMandarin)
            {
                var window = spokenLanguage switch
                {
                    LobbyVoiceLanguage.Japanese => japanese,
                    LobbyVoiceLanguage.Cantonese => cantonese,
                    _ => mandarin
                };
                var line = useMandarin ? text : spokenLanguage switch
                {
                    LobbyVoiceLanguage.Japanese => japaneseText,
                    LobbyVoiceLanguage.Cantonese => cantoneseText,
                    _ => text
                };
                if (string.IsNullOrEmpty(line))
                    line = text;
                var segments = spokenLanguage switch
                {
                    LobbyVoiceLanguage.Japanese => japaneseSegments,
                    LobbyVoiceLanguage.Cantonese => cantoneseSegments,
                    _ => mandarinSegments
                };
                if (segments != null && segments.Length > 0)
                {
                    for (var i = 0; i < segments.Length; i++)
                    {
                        var segment = segments[i];
                        if (time >= segment.start && time < segment.end)
                            return useMandarin && spokenLanguage != LobbyVoiceLanguage.Mandarin
                                ? mandarinSegments != null && i < mandarinSegments.Length ? mandarinSegments[i].text : line
                                : segment.text;
                    }
                    return string.Empty;
                }
                return time >= window.start && time < window.end ? line : string.Empty;
            }
        }

        public void Play(Animator target, Transform character, string characterId, Camera nearView, Camera farView,
            string state, CanvasGroup screenFade, LobbyVoiceLanguage language = LobbyVoiceLanguage.Mandarin)
        {
            var continuing = root == character;
            var previousNear = continuing && nearView != null ? CameraMotion.Read(nearView) : (CameraMotion.Frame?)null;
            var previousFar = continuing && farView != null ? CameraMotion.Read(farView) : (CameraMotion.Frame?)null;
            Stop();
            animator = target;
            root = character;
            var isLiv = characterId == LobbyActions.LivJimengCharacterId;
            useMandarinSubtitle = isLiv;
            if (isLiv && nearView != null)
            {
                livRig = character.Find("Root");
                livPelvis = livRig != null ? livRig.Find("Bip001") : null;
                livHead = Array.Find(character.GetComponentsInChildren<Transform>(true), item => item.name == "Bip001Head");
                livRigRest = livRig != null ? livRig.localPosition : Vector3.zero;
                livRight = Vector3.ProjectOnPlane(nearView.transform.right, Vector3.up).normalized;
            }
            root.GetComponent<LivJimengIdleDisplay>()?.Pause();
            var isPyroath = characterId == LobbyActions.PyroathCharacterId;
            var bones = isPyroath ? root.GetComponentsInChildren<Transform>(true) : Array.Empty<Transform>();
            actionHash = LobbyActions.StateHash(state);
            nearCamera = new CameraMotion(nearView, previousNear);
            farCamera = new CameraMotion(farView, previousFar);
            cameraBlendRemaining = continuing ? ActionBlendDuration : 0f;

            fade = screenFade;
            var resourcePath = CharacterPackManifest.LobbyResourceFolder(characterId);
            soundEffects = root.GetComponent<LobbyAnimationEventReceiver>();
            if (soundEffects != null)
                soundEffects.Prepare(CharacterPacks.LoadResource<AudioClip>(resourcePath + "Sfx/" + state));
            var authored = root.GetComponent<LobbyPerformance>()?.FindState(state);
            var trackAsset = authored?.CameraTrack;
            if (trackAsset == null && !isLiv)
                trackAsset = CharacterPacks.LoadResource<TextAsset>(resourcePath + "Camera/" + state);
            if (trackAsset != null)
            {
                var track = JsonUtility.FromJson<CameraTrack>(LobbyTrackKey.DecodeSteppedTangents(trackAsset.text));
                translation = new VectorTrack(track.positionX, track.positionY, track.positionZ);
                rotation = new VectorTrack(track.rotationX, track.rotationY, track.rotationZ);
                farTranslation = new VectorTrack(track.farPositionX ?? track.positionX, track.farPositionY ?? track.positionY,
                    track.farPositionZ ?? track.positionZ);
                farRotation = new VectorTrack(track.farRotationX ?? track.rotationX, track.farRotationY ?? track.rotationY,
                    track.farRotationZ ?? track.rotationZ);
                nearLens = track.nearFov?.Length > 0 ? LobbyTrackKey.CreateCurve(track.nearFov) : null;
                farLens = track.farFov?.Length > 0 ? LobbyTrackKey.CreateCurve(track.farFov) : null;
                nearClip = track.nearClip;
                nearFarClip = track.nearFarClip;
                if (track.alpha?.Length > 0)
                {
                    fadeTrack = LobbyTrackKey.CreateCurve(track.alpha);
                }
            }

            if (characterId == "alpha-nimian" && (state == LobbyActions.Enter || state == LobbyActions.Unattended))
            {
                // Alpha's entrance and unattended clips start in a different position.
                // Cover the cut before the first animator update, unless the clip supplies its own fade.
                fadeTrack ??= AnimationCurve.EaseInOut(ActionBlendDuration + 0.10f, 1f, 0.72f, 0f);
                if (fade != null)
                    fade.alpha = Mathf.Clamp01(fadeTrack.Evaluate(0f));
            }

            var voicePath = resourcePath + "Voice/";
            var languageCode = CharacterPackManifest.VoiceLanguageCode(language);
            var clip = languageCode == null ? null :
                CharacterPacks.LoadResource<AudioClip>(voicePath + languageCode + "/" + state);
            spokenLanguage = clip != null ? language : LobbyVoiceLanguage.Mandarin;
            if (clip == null)
                clip = authored?.Voice;
            if (clip == null)
                clip = CharacterPacks.LoadResource<AudioClip>(voicePath + state);
            if (clip != null)
            {
                voice = CreateNode(root, "Lobby Preview Voice").gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                voice.clip = clip;
                var subtitleAsset = CharacterPacks.LoadResource<TextAsset>(resourcePath + "Subtitles/" + state);
                if (subtitleAsset != null)
                    subtitle = JsonUtility.FromJson<LobbySubtitle>(subtitleAsset.text);
            }

            if (authored != null)
            {
                finishVoice = true;
                if (authored.Wedding != null)
                {
                    wedding = Object.Instantiate(authored.Wedding);
                    wedding.Initialize(root);
                    HideDesktopUi = true;
                    return;
                }
                if (authored.Effect != null || authored.AdditionalEffects?.Length > 0)
                {
                    if (authored.Effect != null)
                        BindAuthoredEffect(authored.Effect, authored.Mount, authored.EffectMotion);
                    if (authored.AdditionalEffects != null)
                        foreach (var effect in authored.AdditionalEffects)
                            BindAuthoredEffect(effect.Prefab, effect.Mount, effect.Motion);
                    return;
                }
            }
            if (!isPyroath)
            {
                return;
            }

            switch (state)
            {
                case LobbyActions.TrustIncrease:
                    AddEffect("Lihe", Array.Find(bones, bone => bone.name == "Bip001LHand"));
                    AddEffect("Pingban", root);
                    break;
                case "BoardAct1003":
                    AddEffect("HuoL", Array.Find(bones, bone => bone.name == "Bip001LCalf"));
                    AddEffect("HuoR", Array.Find(bones, bone => bone.name == "Bip001RCalf"), "HuoL");
                    break;
                case "BoardAct1006":
                    AddEffect("Xiaoshi", Array.Find(bones, bone => bone.name == "WeaponCase2"));
                    AddEffect("Sping", root);
                    break;
            }
        }

        private void BindAuthoredEffect(GameObject prefab, string mountName, AnimationClip motion)
        {
            var mount = string.IsNullOrEmpty(mountName) ? root : Array.Find(
                root.GetComponentsInChildren<Transform>(true), bone => bone.name == mountName);
            if (mount == null || prefab == null)
                return;
            var instance = Object.Instantiate(prefab, mount, false);
            instance.name = prefab.name;
            Scenes.HomeStageController.SetCharacterLayer(instance.transform);
            if (motion != null)
                motion.SampleAnimation(instance, 0f);
            authoredEffects.Add((instance, motion));
        }

        private void AddEffect(string suffix, Transform parent, string trackSuffix = null)
        {
            const string effectPrefix = "FxR6LuxiyaBoardAct1001";
            var prefab = CharacterPacks.LoadResource<GameObject>(ResourceFolder + "Effects/" + effectPrefix + suffix);
            var track = CharacterPacks.LoadResource<TextAsset>(ResourceFolder + "EffectTracks/" + effectPrefix + (trackSuffix ?? suffix));
            if (parent != null && prefab != null && track != null)
            {
                effects.Add(new PyroathLobbyEffect(prefab, parent, track));
            }
        }

        public void Update()
        {
            if (actionHash == 0)
            {
                return;
            }

            if (animator == null || !animator.isActiveAndEnabled)
            {
                Stop();
                return;
            }

            var state = animator.GetCurrentAnimatorStateInfo(0);
            var next = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : default;
            if (ending)
            {
                UpdateReturn();
                return;
            }

            if (next.fullPathHash == actionHash)
            {
                state = next;
            }

            if (state.fullPathHash != actionHash)
            {
                if (enteredAction)
                {
                    End(natural: true);
                }
                return;
            }

            if (!enteredAction)
            {
                if (next.fullPathHash == actionHash)
                    animator.GetNextAnimatorClipInfo(0, clipInfo);
                else
                    animator.GetCurrentAnimatorClipInfo(0, clipInfo);
                clipDuration = clipInfo.Count > 0 ? clipInfo[0].clip.length : 0f;
                voice?.Play();
                if (soundEffects != null)
                    soundEffects.StartTimeline(state.normalizedTime * clipDuration);
                enteredAction = true;
            }
            // Animation tracks are in clip seconds, including when a preview is paused.
            var time = state.normalizedTime * clipDuration;
            cameraBlendRemaining = Mathf.Max(0f, cameraBlendRemaining - Time.deltaTime);
            var weight = Mathf.SmoothStep(0f, 1f, 1f - cameraBlendRemaining / ActionBlendDuration);
            var offset = translation?.Sample(time) ?? Vector3.zero;
            var turn = Quaternion.Euler(rotation?.Sample(time) ?? Vector3.zero);
            nearCamera.Sample(offset, turn, weight, nearLens?.Evaluate(time), nearClip, nearFarClip);
            farCamera.Sample(farTranslation?.Sample(time) ?? offset,
                farRotation == null ? turn : Quaternion.Euler(farRotation.Sample(time)), weight, farLens?.Evaluate(time));
            ConstrainLivFraming(state.fullPathHash == LobbyActions.StateHash(LobbyActions.Board2));
            wedding?.Sample(time);
            foreach (var (instance, motion) in authoredEffects)
                if (instance != null && motion != null)
                    motion.SampleAnimation(instance, Mathf.Min(time, motion.length));
            if (fadeTrack != null && fade != null)
            {
                fade.alpha = Mathf.Clamp01(fadeTrack.Evaluate(time));
            }
            foreach (var effect in effects)
            {
                effect.Sample(time);
            }
        }

        private void ConstrainLivFraming(bool dataReport)
        {
            if (livPelvis == null || livRig == null)
                return;
            livRig.localPosition = livRigRest;
            var sideways = Vector3.Dot(livPelvis.position - root.position, livRight);
            var view = nearCamera.View;
            if (view == null)
                return;
            var lateralCorrection = livRight * (0.25f * (float)Math.Tanh(sideways / 0.25f) - sideways);
            if (dataReport)
            {
                // Fit the authored lateral travel into the narrower desktop viewport.
                // Apply after the two authored camera tracks, without adding camera follow.
                var raw = view.WorldToViewportPoint(livPelvis.position);
                if (raw.z > 0f)
                {
                    var fitted = 0.5f + 0.27f * (float)Math.Tanh((raw.x - 0.5f) / 0.27f);
                    lateralCorrection = ViewportCorrection(view, raw, fitted);
                }
            }
            else if (livHead != null)
            {
                var head = view.WorldToViewportPoint(livHead.position + lateralCorrection);
                if (head.z > 0f)
                {
                    // Keep the authored profile while walking up. Only near the lens
                    // does the offset ease toward the centre of our desktop framing.
                    var close = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 2.65f, head.z));
                    var aligned = Mathf.Lerp(head.x, Mathf.Clamp(head.x, 0.475f, 0.525f), close);
                    lateralCorrection += ViewportCorrection(view, head, aligned);
                }
            }
            livRig.localPosition += livRig.parent.InverseTransformVector(lateralCorrection);
        }

        private static Vector3 ViewportCorrection(Camera view, Vector3 point, float targetX)
            => view.ViewportToWorldPoint(new Vector3(targetX, point.y, point.z)) - view.ViewportToWorldPoint(point);

        public void End(bool natural = false)
        {
            if (!natural)
                StopTrailingVoice();
            if (actionHash == 0 || ending)
            {
                return;
            }

            ending = true;
            nearCamera.BeginReturn();
            farCamera.BeginReturn();
            returnFade = fade != null ? fade.alpha : 0f;
            if (voice != null)
            {
                if (natural && finishVoice && voice.isPlaying)
                {
                    trailingVoice = voice;
                    Object.Destroy(voice.gameObject, Mathf.Max(0f, voice.clip.length - voice.time) + 0.1f);
                    voice = null;
                }
                else
                {
                    voice.Stop();
                }
            }
            ClearEffects();
        }

        public void CancelForSceneChange()
        {
            if (animator != null && animator.isActiveAndEnabled)
            {
                animator.Play(LobbyActions.StateHash(LobbyActions.IdleState), 0, 0f);
            }
            // The scene controller has already installed the new camera pose.
            Stop(restoreCameras: false);
        }

        public void Stop(bool restoreCameras = true, bool preserveTrailingVoice = false)
        {
            if (!preserveTrailingVoice)
                StopTrailingVoice();
            if (actionHash == 0)
            {
                return;
            }

            if (voice != null)
            {
                voice.Stop();
                Object.Destroy(voice.gameObject);
            }
            if (fade != null)
            {
                fade.alpha = 0f;
            }
            ClearEffects();
            if (livRig != null)
                livRig.localPosition = livRigRest;
            if (root != null)
                root.GetComponent<LivJimengIdleDisplay>()?.Resume();
            if (restoreCameras)
            {
                nearCamera.Restore();
                farCamera.Restore();
            }
            nearCamera = farCamera = default;
            translation = rotation = null;
            farTranslation = farRotation = null;
            nearLens = farLens = null;
            nearClip = nearFarClip = 0f;
            cameraBlendRemaining = 0f;

            actionHash = 0;
            HideDesktopUi = false;
            enteredAction = false;
            ending = false;
            returnTime = 0f;
            animator = null;
            root = null;
            livRig = livPelvis = livHead = null;
            voice = null;
            finishVoice = false;
            fade = null;
            fadeTrack = null;
        }

        private void ClearEffects()
        {
            if (soundEffects != null)
                soundEffects.StopTimeline();
            soundEffects = null;
            if (wedding != null)
            {
                wedding.gameObject.SetActive(false);
                Object.Destroy(wedding.gameObject);
                wedding = null;
            }
            foreach (var (instance, _) in authoredEffects)
            {
                if (instance == null)
                    continue;
                instance.SetActive(false);
                Object.Destroy(instance);
            }
            authoredEffects.Clear();
            foreach (var effect in effects)
            {
                effect.Destroy();
            }
            effects.Clear();
        }

        private void StopTrailingVoice()
        {
            if (trailingVoice != null)
            {
                trailingVoice.Stop();
                Object.Destroy(trailingVoice.gameObject);
            }
            trailingVoice = null;
            subtitle = null;
        }

        private void UpdateReturn()
        {
            returnTime += Time.deltaTime;
            var weight = Mathf.SmoothStep(0f, 1f, returnTime / BlendDuration);
            nearCamera.Return(weight);
            farCamera.Return(weight);
            if (fade != null)
            {
                fade.alpha = Mathf.Lerp(returnFade, 0f, weight);
            }
            if (returnTime >= BlendDuration)
            {
                Stop(preserveTrailingVoice: true);
            }
        }

        [Serializable]
        private struct SubtitleSegment
        {
            public string text;
            public float start, end;
        }

        [Serializable]
        private struct SubtitleWindow
        {
            public float start;
            public float end;
        }

        private static Transform CreateNode(Transform parent, string name)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            return node;
        }

        private struct CameraMotion
        {
            internal readonly struct Frame
            {
                public readonly Vector3 Position;
                public readonly Quaternion Rotation;
                public readonly float Fov, Near, Far;
                public Frame(Vector3 position, Quaternion rotation, float fov, float near, float far)
                {
                    Position = position;
                    Rotation = rotation;
                    Fov = fov;
                    Near = near;
                    Far = far;
                }
            }

            private readonly Camera camera;
            public Camera View => camera;
            private readonly Frame baseline;
            private Frame blendFrom;
            public static Frame Read(Camera view) =>
                new Frame(view.transform.localPosition, view.transform.localRotation, view.fieldOfView, view.nearClipPlane, view.farClipPlane);

            public CameraMotion(Camera view, Frame? previous)
            {
                camera = view;
                baseline = camera != null ? Read(camera) : new Frame(Vector3.zero, Quaternion.identity, 45f, 0.3f, 100f);
                blendFrom = previous ?? baseline;
                Set(blendFrom);
            }

            public void Sample(Vector3 offset, Quaternion turn, float weight, float? fov, float near = 0f, float far = 0f)
            {
                var pose = new Frame(baseline.Position + baseline.Rotation * offset, baseline.Rotation * turn, fov ?? baseline.Fov,
                    near > 0f ? near : baseline.Near, far > 0f ? far : baseline.Far);
                Blend(blendFrom, pose, weight);
            }

            public void BeginReturn()
            {
                if (camera != null)
                {
                    blendFrom = Read(camera);
                }
            }

            public void Return(float weight) => Blend(blendFrom, baseline, weight);

            public void Restore() => Set(baseline);

            private void Blend(Frame from, Frame to, float weight)
            {
                Set(new Frame(Vector3.Lerp(from.Position, to.Position, weight),
                    Quaternion.Slerp(from.Rotation, to.Rotation, weight), Mathf.Lerp(from.Fov, to.Fov, weight),
                    Mathf.Lerp(from.Near, to.Near, weight), Mathf.Lerp(from.Far, to.Far, weight)));
            }

            private void Set(Frame pose)
            {
                if (camera != null)
                {
                    camera.transform.SetLocalPositionAndRotation(pose.Position, pose.Rotation);
                    camera.fieldOfView = pose.Fov;
                    camera.nearClipPlane = pose.Near;
                    camera.farClipPlane = pose.Far;
                }
            }
        }

        private sealed class VectorTrack
        {
            private readonly AnimationCurve x, y, z;

            public VectorTrack(LobbyTrackKey[] x, LobbyTrackKey[] y, LobbyTrackKey[] z)
            {
                this.x = ActiveAxis(x);
                this.y = ActiveAxis(y);
                this.z = ActiveAxis(z);
            }

            private static AnimationCurve ActiveAxis(LobbyTrackKey[] keys)
            {
                return keys != null && Array.Exists(keys, k => k.value != 0f ||
                    (k.outSlope != 0f && !LobbyTrackKey.IsStepped(k.outSlope)) ||
                    (k.inSlope != 0f && !LobbyTrackKey.IsStepped(k.inSlope)))
                    ? LobbyTrackKey.CreateCurve(keys) : null;
            }

            public Vector3 Sample(float time) => new Vector3(
                x?.Evaluate(time) ?? 0f, y?.Evaluate(time) ?? 0f, z?.Evaluate(time) ?? 0f);
        }

        [Serializable]
        private sealed class CameraTrack
        {
            public LobbyTrackKey[] alpha;
            public LobbyTrackKey[] positionX, positionY, positionZ;
            public LobbyTrackKey[] rotationX, rotationY, rotationZ;
            public LobbyTrackKey[] farPositionX, farPositionY, farPositionZ, farRotationX, farRotationY, farRotationZ;
            public LobbyTrackKey[] nearFov, farFov;
            public float nearClip, nearFarClip;
        }
    }

    [Serializable]
    internal struct LobbyTrackKey
    {
        private const float SteppedTangent = 1e30f;
        public float time, value, inSlope, outSlope;

        // The export writes infinity as a string, which JsonUtility cannot read as a float.
        public static string DecodeSteppedTangents(string json) =>
            json.Replace("\"\\u221e\"", "1e30").Replace("\"\u221e\"", "1e30");

        public static AnimationCurve CreateCurve(LobbyTrackKey[] keys) => new AnimationCurve(Array.ConvertAll(
            keys ?? Array.Empty<LobbyTrackKey>(), key => new Keyframe(key.time, key.value,
                DecodeSlope(key.inSlope), DecodeSlope(key.outSlope))));

        public static bool IsStepped(float slope) => slope == SteppedTangent || float.IsPositiveInfinity(slope);

        private static float DecodeSlope(float slope) => IsStepped(slope) ? float.PositiveInfinity : slope;
    }
}


