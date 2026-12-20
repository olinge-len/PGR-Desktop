using System;
using UnityEngine;

namespace PGRDesktop.Characters
{
    // Each lobby cue is a complete, non-looping mix starting at clip time zero.
    public sealed class LobbyAnimationEventReceiver : MonoBehaviour
    {
        public event Action<int> CueRequested;
        private AudioSource source;
        private bool started;

        internal void Prepare(AudioClip timeline)
        {
            StopTimeline();
            if (timeline == null)
                return;
            if (source == null)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = 0.52f;
            }
            source.clip = timeline;
        }

        public void PlaySoundByCueId(int cueId)
        {
            CueRequested?.Invoke(cueId);
            StartTimeline(0f);
        }

        // 0202 and 1006 have named mixes but no frame-zero animation event.
        // Crossfades can also skip the first event. Never restart a running mix.
        internal void StartTimeline(float seconds)
        {
            if (started || source == null || source.clip == null || seconds >= source.clip.length)
                return;
            started = true;
            source.time = Mathf.Max(0f, seconds);
            source.Play();
        }

        internal void StopTimeline()
        {
            started = false;
            if (source == null)
                return;
            source.Stop();
            source.clip = null;
        }

        private void OnDisable() => StopTimeline();
    }
}
