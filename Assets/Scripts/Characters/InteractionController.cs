using System;
using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Characters
{
    /// <summary>
    /// Pure interaction state machine. Time is injected through <see cref="Update"/> so the logic can
    /// be unit tested without a scene; the Unity driver only forwards input and animation events.
    /// </summary>
    public sealed class InteractionController
    {
        private readonly List<InteractionRule> rules = new List<InteractionRule>();
        private readonly Func<float> randomValue;
        private readonly Dictionary<InteractionTrigger, InteractionRule> rulesByTrigger =
            new Dictionary<InteractionTrigger, InteractionRule>();

        private float clickWindowRemaining;
        private int clicks;
        private float clickCooldownRemaining;
        private float repeatedCooldownRemaining;
        private float idleTime;
        private float reactionTime;

        public InteractionController(Func<float> randomValue = null)
        {
            this.randomValue = randomValue ?? (() => UnityEngine.Random.value);
        }

        public InteractionState State { get; private set; } = InteractionState.Idle;

        public InteractionRule CurrentRule { get; private set; }

        public event Action<string> AnimationRequested;

        public event Action<InteractionState> StateChanged;

        public IReadOnlyList<InteractionRule> Rules => rules;

        public void Configure(IReadOnlyList<InteractionRule> value)
        {
            rules.Clear();
            rulesByTrigger.Clear();
            if (value != null)
            {
                foreach (var rule in value)
                {
                    if (rule == null || !rule.IsUsable)
                    {
                        continue;
                    }

                    rules.Add(rule);
                    if (!rulesByTrigger.ContainsKey(rule.Trigger))
                    {
                        rulesByTrigger[rule.Trigger] = rule;
                    }
                }
            }

            CurrentRule = null;
            clicks = 0;
            clickWindowRemaining = 0f;
            clickCooldownRemaining = 0f;
            repeatedCooldownRemaining = 0f;
            idleTime = 0f;
            reactionTime = 0f;
            SetState(rules.Count == 0 ? InteractionState.Unavailable : InteractionState.Idle);
        }

        public void NotifyEntered()
        {
            if (State == InteractionState.Unavailable)
            {
                return;
            }

            idleTime = 0f;
            if (rulesByTrigger.TryGetValue(InteractionTrigger.Enter, out var rule))
            {
                React(rule);
            }
            else
            {
                SetState(InteractionState.Idle);
            }
        }

        public void NotifyClicked()
        {
            if (State == InteractionState.Unavailable || State == InteractionState.Switching)
            {
                return;
            }

            if (State == InteractionState.Reacting && CurrentRule != null && !CurrentRule.Interruptible)
            {
                return;
            }

            clicks = clickWindowRemaining > 0f ? clicks + 1 : 1;
            clickWindowRemaining = Mathf.Max(clickWindowRemaining, PreferredWindow());

            if (rulesByTrigger.TryGetValue(InteractionTrigger.RepeatedClick, out var repeated) &&
                clicks >= Mathf.Max(2, repeated.ClickCount) &&
                repeatedCooldownRemaining <= 0f)
            {
                repeatedCooldownRemaining = Mathf.Max(0f, repeated.Cooldown);
                React(repeated);
                clicks = 0;
                clickWindowRemaining = 0f;
                return;
            }

            if (rulesByTrigger.TryGetValue(InteractionTrigger.Click, out var single) && clickCooldownRemaining <= 0f)
            {
                React(single);
            }
        }

        public void Update(float deltaTime)
        {
            if (deltaTime <= 0f || State == InteractionState.Unavailable)
            {
                return;
            }

            clickCooldownRemaining = Mathf.Max(0f, clickCooldownRemaining - deltaTime);
            repeatedCooldownRemaining = Mathf.Max(0f, repeatedCooldownRemaining - deltaTime);
            if (clickWindowRemaining > 0f)
            {
                clickWindowRemaining = Mathf.Max(0f, clickWindowRemaining - deltaTime);
                if (clickWindowRemaining <= 0f)
                {
                    clicks = 0;
                }
            }

            if (State == InteractionState.Reacting)
            {
                reactionTime += deltaTime;
            }

            if (State != InteractionState.Idle)
            {
                return;
            }

            idleTime += deltaTime;
            if (rulesByTrigger.TryGetValue(InteractionTrigger.IdleTimeout, out var timeout) &&
                timeout.IdleTimeout > 0f &&
                idleTime >= timeout.IdleTimeout)
            {
                React(timeout);
                return;
            }

            if (rulesByTrigger.TryGetValue(InteractionTrigger.RandomIdle, out var random) &&
                random.ChancePerSecond > 0f &&
                randomValue() < random.ChancePerSecond * deltaTime)
            {
                React(random);
            }
        }

        public void NotifyAnimationFinished()
        {
            if (State == InteractionState.Reacting || State == InteractionState.Entering)
            {
                SetState(InteractionState.Idle);
                idleTime = 0f;
                reactionTime = 0f;
            }
        }

        /// <summary>Starts a character switch: in flight animation callbacks are ignored until finished.</summary>
        public void BeginSwitch()
        {
            if (State == InteractionState.Unavailable)
            {
                return;
            }

            SetState(InteractionState.Switching);
        }

        /// <summary>Called by the driver once the new character is in its idle state.</summary>
        public void NotifySwitchFinished()
        {
            if (State == InteractionState.Switching)
            {
                SetState(InteractionState.Idle);
                idleTime = 0f;
            }
        }

        public void MarkUnavailable()
        {
            SetState(InteractionState.Unavailable);
        }

        private float PreferredWindow()
        {
            return rulesByTrigger.TryGetValue(InteractionTrigger.RepeatedClick, out var repeated)
                ? Mathf.Max(0.05f, repeated.ClickWindow)
                : 0.5f;
        }

        private void React(InteractionRule rule)
        {
            CurrentRule = rule;
            clickCooldownRemaining = Mathf.Max(clickCooldownRemaining, rule.Cooldown);
            SetState(InteractionState.Reacting);
            reactionTime = 0f;
            idleTime = 0f;
            AnimationRequested?.Invoke(rule.AnimatorTrigger);
        }

        private void SetState(InteractionState next)
        {
            if (State == next)
            {
                return;
            }

            State = next;
            StateChanged?.Invoke(next);
        }
    }
}
