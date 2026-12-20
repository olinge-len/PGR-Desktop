using System;
using UnityEngine;

namespace PGRDesktop.Characters
{
    internal readonly struct DesktopActivity
    {
        public readonly bool LobbyFocused;
        public readonly double IdleSeconds;
        public readonly bool AppClosed;
        public readonly bool ExternalAppFocused;

        public DesktopActivity(bool lobbyFocused, double idleSeconds, bool appClosed = false, bool externalAppFocused = false)
        {
            LobbyFocused = lobbyFocused;
            IdleSeconds = idleSeconds;
            AppClosed = appClosed;
            ExternalAppFocused = externalAppFocused;
        }
    }

    internal sealed class LobbyActionTriggers
    {
        private const double IdleTimeout = 5 * 60;
        private const double AfterCloseTimeout = 40;
        private const double ActiveUseTimeout = 30 * 60;
        private const double InputGrace = 5;
        private const double ClickWindow = 0.55;
        private const int RapidClickCount = 3;
        private const float SingleClickChance = 0.65f;
        private const double GestureWindow = 0.9;
        private const double MinimumHold = 0.16;
        private const float SwingDistance = 0.015f;
        private static readonly string[] BoardStates =
        {
            LobbyActions.Board1, LobbyActions.Board2, LobbyActions.Board3,
            LobbyActions.DawnBoardAction, LobbyActions.DawnWeddingBoardAction
        };

        private readonly Func<string, bool> hasAction;
        private readonly Func<string, bool, bool> play;
        private readonly Func<float> random;
        private bool entered;
        private bool unattendedPlayed;
        private bool unattendedAfterWallpaper;
        private double activeUseSeconds;
        private double startedAt = double.PositiveInfinity;
        private double lastTickAt;
        private double sampledInputAt = double.NegativeInfinity;
        private double closedAt = double.PositiveInfinity;
        private double lastInputAt = double.NegativeInfinity;
        private bool acceptsPointer;
        private double firstClickAt;
        private int clickCount;
        private bool holding;
        private bool pointerMoved;
        private bool dragConsumed;
        private double pressedAt;
        private double lastSwingAt;
        private Vector2 swingOrigin;
        private Vector2 lastSwing;
        private int turns;

        public LobbyActionTriggers(Func<string, bool> hasAction, Func<string, bool, bool> play, Func<float> random)
        {
            this.hasAction = hasAction;
            this.play = play;
            this.random = random;
        }

        public void Tick(double now, DesktopActivity activity, bool onDesktop)
        {
            acceptsPointer = onDesktop && activity.LobbyFocused;
            if (!acceptsPointer)
            {
                CancelPointer();
            }

            if (activity.AppClosed)
            {
                closedAt = now;
            }
            var inputAt = now - activity.IdleSeconds;
            CountActiveUse(now, inputAt);
            if (inputAt > lastInputAt + 0.05)
            {
                lastInputAt = inputAt;
                unattendedPlayed = false;
            }
            if (lastInputAt > closedAt)
            {
                closedAt = double.PositiveInfinity;
            }

            if (!onDesktop)
            {
                return;
            }

            if (!entered && activity.LobbyFocused)
            {
                var hasEntrance = hasAction(LobbyActions.Enter);
                entered = !hasEntrance || play(LobbyActions.Enter, false);
                if (hasEntrance)
                {
                    return;
                }
            }

            if (holding)
                return;
            if (clickCount > 0 && now - firstClickAt >= ClickWindow)
            {
                clickCount = 0;
                PlayRandomBoardAction();
                return;
            }
            if (clickCount > 0)
            {
                return;
            }

            if (unattendedAfterWallpaper)
            {
                if (activity.LobbyFocused && Complete(LobbyActions.Unattended))
                {
                    unattendedAfterWallpaper = false;
                    unattendedPlayed = true;
                }
                return;
            }

            if (now - closedAt >= AfterCloseTimeout && activity.IdleSeconds >= AfterCloseTimeout)
            {
                if (hasAction(LobbyActions.AfterAppClose))
                {
                    if (play(LobbyActions.AfterAppClose, false))
                    {
                        closedAt = double.PositiveInfinity;
                    }
                    return;
                }
                closedAt = double.PositiveInfinity;
            }
            if (!unattendedPlayed && Math.Min(now - startedAt, activity.IdleSeconds) >= IdleTimeout)
            {
                unattendedPlayed = Complete(LobbyActions.Unattended);
                return;
            }
            if (activeUseSeconds >= ActiveUseTimeout && Complete(LobbyActions.ExternalActivity))
            {
                activeUseSeconds = 0;
            }
        }

        private void CountActiveUse(double now, double inputAt)
        {
            if (double.IsPositiveInfinity(startedAt))
            {
                startedAt = lastTickAt = now;
            }

            // Count the covered part of this tick once, even when two input windows overlap.
            var previousWindowEnd = sampledInputAt + InputGrace;
            activeUseSeconds += Math.Max(0, Math.Min(now, previousWindowEnd) - lastTickAt);
            if (inputAt > sampledInputAt)
            {
                var newWindowStart = Math.Max(lastTickAt, Math.Max(previousWindowEnd, inputAt));
                activeUseSeconds += Math.Max(0, Math.Min(now, inputAt + InputGrace) - newWindowStart);
                sampledInputAt = inputAt;
            }
            lastTickAt = now;
        }

        public void Click(double now)
        {
            if (!acceptsPointer || pointerMoved)
            {
                return;
            }

            if (clickCount == 0 || now - firstClickAt >= ClickWindow)
            {
                firstClickAt = now;
                clickCount = 0;
            }
            clickCount++;
            if (clickCount >= RapidClickCount)
            {
                clickCount = 0;
                if (hasAction(LobbyActions.RapidClick))
                {
                    play(LobbyActions.RapidClick, true);
                }
            }
        }

        public void Press(double now, Vector2 position)
        {
            if (!acceptsPointer)
            {
                return;
            }

            holding = true;
            pointerMoved = false;
            dragConsumed = false;
            pressedAt = lastSwingAt = now;
            swingOrigin = position;
            lastSwing = Vector2.zero;
            turns = 0;
        }

        public void Drag(double now, Vector2 position)
        {
            if (!holding || dragConsumed)
            {
                return;
            }

            var delta = position - swingOrigin;
            if (delta.sqrMagnitude < SwingDistance * SwingDistance)
            {
                return;
            }
            pointerMoved = true;
            clickCount = 0;

            if (now - lastSwingAt > GestureWindow)
            {
                lastSwing = Vector2.zero;
                turns = 0;
            }
            var direction = delta.normalized;
            if (lastSwing != Vector2.zero && Vector2.Dot(lastSwing, direction) < 0.15f)
            {
                turns++;
            }
            swingOrigin = position;
            lastSwing = direction;
            lastSwingAt = now;
            if (turns >= 2 && now - pressedAt >= MinimumHold && hasAction(LobbyActions.Shake) &&
                play(LobbyActions.Shake, true))
            {
                dragConsumed = true;
            }
        }

        public void Release() => holding = false;

        internal void WakeFromWallpaper()
        {
            CancelPointer();
            unattendedAfterWallpaper = true;
        }

        public void CancelPointer()
        {
            holding = false;
            pointerMoved = false;
            dragConsumed = false;
            clickCount = 0;
        }

        private bool Complete(string state) => !hasAction(state) || play(state, false);

        private void PlayRandomBoardAction()
        {
            if (random() >= SingleClickChance)
            {
                return;
            }

            // Pick uniformly among the available actions, including characters with a partial set.
            string chosen = null;
            var count = 0;
            foreach (var state in BoardStates)
            {
                if (hasAction(state) && (++count == 1 || random() < 1f / count))
                {
                    chosen = state;
                }
            }
            if (chosen != null)
            {
                play(chosen, false);
            }
        }
    }
}
