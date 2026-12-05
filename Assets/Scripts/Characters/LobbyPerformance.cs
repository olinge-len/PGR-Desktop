using System;
using UnityEngine;

namespace PGRDesktop.Characters
{
    public sealed class LobbyPerformance : MonoBehaviour
    {
        [Serializable]
        public sealed class ActionBinding
        {
            public string Event, State, Label, Mount;
            public AudioClip Voice;
            public GameObject Effect;
            public AnimationClip EffectMotion;
            public TextAsset CameraTrack;
        }

        [SerializeField] private ActionBinding[] actions = Array.Empty<ActionBinding>();

        public void Configure(ActionBinding[] bindings) => actions = bindings;

        internal string ResolveEvent(string lobbyEvent) =>
            Array.Find(actions, action => action.Event == lobbyEvent)?.State ?? lobbyEvent;

        internal ActionBinding FindState(string state) => Array.Find(actions, action => action.State == state);

        internal ActionBinding[] Actions => actions;
    }
}
