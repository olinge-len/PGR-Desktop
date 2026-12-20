using UnityEngine;

namespace PGRDesktop.Characters
{
    [DisallowMultipleComponent]
    public sealed class LivJimengIdleDisplay : MonoBehaviour
    {
        [SerializeField] private GameObject prop;
        [SerializeField] private AnimationClip propMotion;
        [SerializeField] private GameObject materialEffect;
        [SerializeField] private AnimationClip materialMotion;

        private GameObject propInstance;
        private GameObject materialInstance;
        private float elapsed;
        private bool paused;

        public void Configure(GameObject propPrefab, AnimationClip propClip,
            GameObject materialPrefab, AnimationClip materialClip)
        {
            prop = propPrefab;
            propMotion = propClip;
            materialEffect = materialPrefab;
            materialMotion = materialClip;
        }

        private void OnEnable()
        {
            var bones = GetComponentsInChildren<Transform>(true);
            var propMount = FindBone(bones, "Bip001Prop1");
            if (prop != null && propMount != null)
            {
                propInstance = Instantiate(prop, propMount, false);
                propInstance.AddComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // The source light streak is sized for its original cinematic framing.
                // Keep it close to the wrist in the desktop lobby framing.
                foreach (var system in propInstance.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (system.name != "GLow (1)")
                        continue;
                    var main = system.main;
                    main.startSizeXMultiplier *= 0.05f;
                }
            }
            if (materialEffect != null)
            {
                materialInstance = Instantiate(materialEffect, transform, false);
                materialInstance.AddComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            Sample(0f);
        }

        private void OnDisable()
        {
            DestroyInstance(propInstance);
            DestroyInstance(materialInstance);
        }

        public void Pause()
        {
            paused = true;
            if (propInstance != null)
                propInstance.SetActive(false);
            if (materialInstance != null)
                materialInstance.SetActive(false);
        }

        public void Resume()
        {
            if (!paused)
                return;
            paused = false;
            if (propInstance != null)
                propInstance.SetActive(true);
            if (materialInstance != null)
                materialInstance.SetActive(true);
            Sample(elapsed);
        }

        private void LateUpdate()
        {
            if (paused)
                return;
            elapsed += Time.deltaTime;
            var duration = Mathf.Max(propMotion != null ? propMotion.length : 0f,
                materialMotion != null ? materialMotion.length : 0f);
            if (duration > 0f)
                elapsed %= duration;
            Sample(elapsed);
        }

        private void Sample(float time)
        {
            if (propInstance != null && propMotion != null)
                propMotion.SampleAnimation(propInstance, Mathf.Min(time, propMotion.length));
            if (materialInstance != null && materialMotion != null)
                materialMotion.SampleAnimation(materialInstance, Mathf.Min(time, materialMotion.length));
        }

        private static Transform FindBone(Transform[] bones, string boneName)
        {
            foreach (var bone in bones)
                if (bone.name == boneName)
                    return bone;
            return null;
        }

        private static void DestroyInstance(GameObject instance)
        {
            if (instance == null)
                return;
            instance.SetActive(false);
            Destroy(instance);
        }
    }
}

