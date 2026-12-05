using System;
using UnityEngine;

namespace PGRDesktop.Characters
{
    /// <summary>What made an interaction fire.</summary>
    public enum InteractionTrigger
    {
        Enter,
        Click,
        RepeatedClick,
        IdleTimeout,
        RandomIdle
    }

    /// <summary>State of the character interaction machine.</summary>
    public enum InteractionState
    {
        Entering,
        Idle,
        Reacting,
        Switching,
        Unavailable
    }

    /// <summary>
    /// One data driven reaction: when the trigger fires, request the named animator state. The
    /// animation itself is not edited, so the original clips stay untouched.
    /// </summary>
    [Serializable]
    public sealed class InteractionRule
    {
        public InteractionTrigger Trigger;
        public string AnimatorTrigger = string.Empty;
        public int ClickCount = 2;
        public float ClickWindow = 0.6f;
        public float Cooldown;
        public bool Interruptible = true;

        /// <summary>Only used by <see cref="InteractionTrigger.IdleTimeout"/>.</summary>
        public float IdleTimeout = 20f;

        /// <summary>Only used by <see cref="InteractionTrigger.RandomIdle"/> (probability per second).</summary>
        public float ChancePerSecond;

        public bool IsUsable => !string.IsNullOrWhiteSpace(AnimatorTrigger);

        public InteractionRule()
        {
        }

        public InteractionRule(InteractionTrigger trigger, string animatorTrigger, float cooldown = 0f)
        {
            Trigger = trigger;
            AnimatorTrigger = animatorTrigger ?? string.Empty;
            Cooldown = cooldown;
        }
    }
}
