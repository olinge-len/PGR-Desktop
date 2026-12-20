using System;
using UnityEngine;

namespace PGRDesktop.Characters
{
    public sealed class LobbyPerformance : MonoBehaviour
    {
        [Serializable]
        public sealed class EffectBinding
        {
            public GameObject Prefab;
            public string Mount;
            public AnimationClip Motion;
        }

        [Serializable]
        public sealed class ActionBinding
        {
            public string Event, State, Label, Mount;
            public AudioClip Voice;
            public GameObject Effect;
            public AnimationClip EffectMotion;
            public EffectBinding[] AdditionalEffects;
            public TextAsset CameraTrack;
            public string RequiredSceneId;
            public WeddingCinematic Wedding;

            internal bool AllowsScene(string sceneId) =>
                string.IsNullOrEmpty(RequiredSceneId) || string.Equals(RequiredSceneId, sceneId, StringComparison.Ordinal);
        }

        [SerializeField] private ActionBinding[] actions = Array.Empty<ActionBinding>();

        public void Configure(ActionBinding[] bindings) => actions = bindings;

        internal string ResolveEvent(string lobbyEvent) =>
            Array.Find(actions, action => action.Event == lobbyEvent)?.State ?? lobbyEvent;

        internal ActionBinding FindState(string state) => Array.Find(actions, action => action.State == state);

        internal ActionBinding[] Actions => actions;
    }
}
