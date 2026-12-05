using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PGRDesktop.Characters
{
    internal sealed class LobbyPresentation
    {
        private const string ResourceFolder = "PyroathLobby/";
        private const float BlendDuration = 0.18f;
        private const float ActionBlendDuration = 0.16f;
        private Animator animator;
        private Transform root;
        private int actionHash;
        private bool enteredAction;
        private float clipDuration;
        private readonly List<AnimatorClipInfo> clipInfo = new List<AnimatorClipInfo>(1);
        private bool ending;
        private float returnTime;
        private float returnFade;

        private AudioSource voice;
        private AudioSource trailingVoice;
        private readonly List<PyroathLobbyEffect> effects = new List<PyroathLobbyEffect>(2);
        private GameObject authoredEffect;
        private AnimationClip authoredEffectMotion;
        private bool finishVoice;
        private AnimationCurve fadeTrack;
        private CanvasGroup fade;
        private CameraMotion nearCamera, farCamera;
        private VectorTrack translation, rotation;
        private float cameraBlendRemaining;

        public bool IsPlaying => actionHash != 0;

        public void Play(Animator target, Transform character, string characterId, Camera nearView, Camera farView,
            string state, CanvasGroup screenFade)
        {
            var continuing = root == character;
            var previousNear = continuing && nearView != null ? new Pose(nearView.transform.localPosition, nearView.transform.localRotation) : (Pose?)null;
            var previousFar = continuing && farView != null ? new Pose(farView.transform.localPosition, farView.transform.localRotation) : (Pose?)null;
            Stop();
            animator = target;
            root = character;
            var isPyroath = characterId == LobbyActions.PyroathCharacterId;
            var bones = isPyroath ? root.GetComponentsInChildren<Transform>(true) : Array.Empty<Transform>();
            actionHash = LobbyActions.StateHash(state);
            nearCamera = new CameraMotion(nearView, previousNear);
            farCamera = new CameraMotion(farView, previousFar);
            cameraBlendRemaining = continuing ? ActionBlendDuration : 0f;

            fade = screenFade;
            var resourcePath = isPyroath ? ResourceFolder : $"Lobby/{characterId}/";
            var authored = root.GetComponent<LobbyPerformance>()?.FindState(state);
            var trackAsset = authored?.CameraTrack;
            if (trackAsset == null)
                trackAsset = Resources.Load<TextAsset>(resourcePath + "Camera/" + state);
            if (trackAsset != null)
            {
                var track = JsonUtility.FromJson<CameraTrack>(LobbyTrackKey.DecodeSteppedTangents(trackAsset.text));
                translation = new VectorTrack(track.positionX, track.positionY, track.positionZ);
                rotation = new VectorTrack(track.rotationX, track.rotationY, track.rotationZ);
                if (track.alpha?.Length > 0)
                {
                    fadeTrack = LobbyTrackKey.CreateCurve(track.alpha);
                }
            }

            var clip = authored?.Voice;
            if (clip == null)
                clip = Resources.Load<AudioClip>(resourcePath + "Voice/" + state);
            if (clip != null)
            {
                voice = CreateNode(root, "Lobby Preview Voice").gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;
                voice.clip = clip;
            }

            if (authored != null)
            {
                finishVoice = true;
                if (authored.Effect != null)
                {
                    BindAuthoredPerformance(authored);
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

        private void BindAuthoredPerformance(LobbyPerformance.ActionBinding action)
        {
            var mount = string.IsNullOrEmpty(action.Mount) ? root : Array.Find(
                root.GetComponentsInChildren<Transform>(true), bone => bone.name == action.Mount);
            authoredEffect = Object.Instantiate(action.Effect, mount, false);
            authoredEffect.name = action.Effect.name;
            authoredEffectMotion = action.EffectMotion;
            Scenes.HomeStageController.SetCharacterLayer(authoredEffect.transform);
            authoredEffectMotion?.SampleAnimation(authoredEffect, 0f);
        }

        private void AddEffect(string suffix, Transform parent, string trackSuffix = null)
        {
            const string effectPrefix = "FxR6LuxiyaBoardAct1001";
            var prefab = Resources.Load<GameObject>(ResourceFolder + "Effects/" + effectPrefix + suffix);
            var track = Resources.Load<TextAsset>(ResourceFolder + "EffectTracks/" + effectPrefix + (trackSuffix ?? suffix));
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
                enteredAction = true;
            }
            // Animation tracks are in clip seconds, including when a preview is paused.
            var time = state.normalizedTime * clipDuration;
            cameraBlendRemaining = Mathf.Max(0f, cameraBlendRemaining - Time.deltaTime);
            var weight = Mathf.SmoothStep(0f, 1f, 1f - cameraBlendRemaining / ActionBlendDuration);
            var offset = translation?.Sample(time) ?? Vector3.zero;
            var turn = Quaternion.Euler(rotation?.Sample(time) ?? Vector3.zero);
            nearCamera.Sample(offset, turn, weight);
            farCamera.Sample(offset, turn, weight);
            if (authoredEffectMotion != null)
                authoredEffectMotion.SampleAnimation(authoredEffect, Mathf.Min(time, authoredEffectMotion.length));
            if (fadeTrack != null && fade != null)
            {
                fade.alpha = Mathf.Clamp01(fadeTrack.Evaluate(time));
            }
            foreach (var effect in effects)
            {
                effect.Sample(time);
            }
        }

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
            if (restoreCameras)
            {
                nearCamera.Restore();
                farCamera.Restore();
            }
            nearCamera = farCamera = default;
            translation = rotation = null;
            cameraBlendRemaining = 0f;

            actionHash = 0;
            enteredAction = false;
            ending = false;
            returnTime = 0f;
            animator = null;
            root = null;
            voice = null;
            finishVoice = false;
            fade = null;
            fadeTrack = null;
        }

        private void ClearEffects()
        {
            if (authoredEffect != null)
            {
                authoredEffect.SetActive(false);
                Object.Destroy(authoredEffect);
            }
            authoredEffect = null;
            authoredEffectMotion = null;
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

        private static Transform CreateNode(Transform parent, string name)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            return node;
        }

        private struct CameraMotion
        {
            private readonly Transform camera;
            private readonly Pose baseline;
            private Pose blendFrom;

            public CameraMotion(Camera view, Pose? previous)
            {
                camera = view != null ? view.transform : null;
                baseline = camera != null ? new Pose(camera.localPosition, camera.localRotation) : Pose.identity;
                blendFrom = previous ?? baseline;
                Set(blendFrom);
            }

            public void Sample(Vector3 offset, Quaternion turn, float weight)
            {
                var pose = new Pose(baseline.position + baseline.rotation * offset, baseline.rotation * turn);
                Blend(blendFrom, pose, weight);
            }

            public void BeginReturn()
            {
                if (camera != null)
                {
                    blendFrom = new Pose(camera.localPosition, camera.localRotation);
                }
            }

            public void Return(float weight) => Blend(blendFrom, baseline, weight);

            public void Restore() => Set(baseline);

            private void Blend(Pose from, Pose to, float weight)
            {
                Set(new Pose(Vector3.Lerp(from.position, to.position, weight),
                    Quaternion.Slerp(from.rotation, to.rotation, weight)));
            }

            private void Set(Pose pose)
            {
                if (camera != null)
                {
                    camera.SetLocalPositionAndRotation(pose.position, pose.rotation);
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
