using System;
using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Characters
{
    /// <summary>
    /// Bridges the pure interaction state machine to a Unity Animator. Animation ends are detected
    /// from the state progress, so the original clips never need animation events.
    /// </summary>
    public sealed class CharacterInteractionDriver : MonoBehaviour
    {
        [SerializeField] private Animator animator;

        [SerializeField] private string idleState = "Idle";

        [SerializeField] private List<InteractionRule> rules = new List<InteractionRule>();

        private InteractionController controller;
        private bool waitingForReaction;

        public InteractionController Controller =>
            controller ?? (controller = new InteractionController());

        public Animator Animator => animator != null ? animator : (animator = GetComponentInChildren<Animator>());

        public string IdleState => idleState;

        public IReadOnlyList<InteractionRule> Rules => rules;

        public event Action<InteractionState> StateChanged;

        private void Awake()
        {
            Build();
        }

        public void Configure(Animator targetAnimator, IReadOnlyList<InteractionRule> interactionRules, string idleStateName = "Idle")
        {
            animator = targetAnimator;
            idleState = string.IsNullOrEmpty(idleStateName) ? "Idle" : idleStateName;
            rules = new List<InteractionRule>();
            if (interactionRules != null)
            {
                foreach (var rule in interactionRules)
                {
                    if (rule != null)
                    {
                        rules.Add(rule);
                    }
                }
            }

            Build();
        }

        private void Build()
        {
            if (controller != null)
            {
                controller.AnimationRequested -= PlayRequestedState;
                controller.StateChanged -= ForwardState;
            }

            controller = new InteractionController();
            controller.Configure(rules);
            controller.AnimationRequested += PlayRequestedState;
            controller.StateChanged += ForwardState;
        }

        private void OnEnable()
        {
            if (controller != null && controller.State != InteractionState.Unavailable)
            {
                Enter();
            }
        }

        public void Enter()
        {
            waitingForReaction = false;
            Controller.NotifyEntered();
            if (Controller.State != InteractionState.Reacting)
            {
                PlayIdle();
            }
        }

        public void HandleClick()
        {
            Controller.NotifyClicked();
        }

        public void BeginSwitch()
        {
            Controller.BeginSwitch();
        }

        public void NotifySwitchFinished()
        {
            Controller.NotifySwitchFinished();
            PlayIdle();
        }

        private void Update()
        {
            if (controller == null || animator == null)
            {
                return;
            }

            controller.Update(Time.deltaTime);
            if (!waitingForReaction || animator.runtimeAnimatorController == null)
            {
                return;
            }

            var info = animator.GetCurrentAnimatorStateInfo(0);
            var finished = info.normalizedTime >= 0.98f && !info.loop;
            if (!finished && controller.CurrentRule != null && !info.IsName(controller.CurrentRule.AnimatorTrigger) && info.normalizedTime > 0f)
            {
                // The state machine moved on to another state; treat the previous reaction as done.
                finished = info.IsName(idleState) && info.normalizedTime > 0.1f;
            }

            if (!finished)
            {
                return;
            }

            waitingForReaction = false;
            controller.NotifyAnimationFinished();
            if (controller.State == InteractionState.Idle)
            {
                PlayIdle();
            }
        }

        private void PlayRequestedState(string stateName)
        {
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(stateName))
            {
                return;
            }

            animator.Play(stateName, 0, 0f);
            waitingForReaction = true;
        }

        private void PlayIdle()
        {
            if (animator != null && animator.runtimeAnimatorController != null && !string.IsNullOrEmpty(idleState))
            {
                animator.Play(idleState, 0, 0f);
            }
        }

        private void ForwardState(InteractionState state)
        {
            StateChanged?.Invoke(state);
        }
    }
}
