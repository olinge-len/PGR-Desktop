using System.Collections.Generic;
using NUnit.Framework;
using PGRDesktop.Characters;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class LobbyActionTriggerTests
    {
        private readonly List<string> played = new List<string>();
        private LobbyActionTriggers triggers;
        private bool canPlay;

        [SetUp]
        public void SetUp()
        {
            played.Clear();
            canPlay = true;
            triggers = new LobbyActionTriggers(_ => true, Record, () => 0.4f);
        }

        [Test]
        public void EntranceWaitsForTheHomePageAndPlaysOnce()
        {
            Tick(0, home: false);
            Tick(1, focused: false);
            Assert.IsEmpty(played);
            Tick(2);
            Tick(3, focused: false);
            Tick(4);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter }, played);
        }

        [Test]
        public void ReturningFromWallpaperPlaysUnattendedOnceEvenAfterFreshInput()
        {
            Tick(0);
            triggers.Click(1);
            triggers.WakeFromWallpaper();
            Tick(2, focused: false);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter }, played);
            canPlay = false;
            Tick(3);
            canPlay = true;
            Tick(4);
            Tick(5);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter, LobbyActions.Unattended }, played);
        }

        [Test]
        public void SingleClickWaitsAndThreeClicksTakePriority()
        {
            Tick(0);
            triggers.Click(1);
            Tick(1.54);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter }, played);
            Tick(1.56);
            triggers.Click(2);
            triggers.Click(2.16);
            triggers.Click(2.32);
            Tick(2.7);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter, LobbyActions.Board2, LobbyActions.RapidClick }, played);
        }

        [Test]
        public void SingleClickCanMissOrChooseAnAvailableBoardAction()
        {
            var roll = 0.99f;
            triggers = new LobbyActionTriggers(state => state == LobbyActions.Board3, Record, () => roll);
            Tick(0);
            triggers.Click(1);
            Tick(1.6);
            Assert.IsEmpty(played);
            roll = 0.1f;
            triggers.Click(2);
            Tick(2.6);
            CollectionAssert.AreEqual(new[] { LobbyActions.Board3 }, played);
        }

        [TestCase("BoardAct0204")]
        [TestCase("BoardAct0205")]
        public void SingleClickCanPlayAnAvailableDawnBoardAction(string action)
        {
            var available = false;
            triggers = new LobbyActionTriggers(state => available && state == action, Record, () => 0.1f);
            Tick(0);
            triggers.Click(1);
            Tick(1.6);
            Assert.IsEmpty(played);
            available = true;
            triggers.Click(2);
            Tick(2.6);
            CollectionAssert.AreEqual(new[] { action }, played);
        }

        [Test]
        public void ShakeNeedsDirectionChangesWhileHeldAndConsumesTheClick()
        {
            Tick(0);
            triggers.Press(1, Vector2.zero);
            triggers.Drag(1.1, new Vector2(0.06f, 0f));
            triggers.Drag(1.2, new Vector2(0.12f, 0f));
            triggers.Drag(1.3, new Vector2(0.06f, 0f));
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter }, played);
            triggers.Drag(1.4, new Vector2(0.12f, 0f));
            triggers.Drag(1.5, Vector2.zero);
            triggers.Release();
            triggers.Click(1.6);
            Tick(2.3);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter, LobbyActions.Shake }, played);
        }

        [Test]
        public void AClickFollowedByAHeldDragCannotStartABoardActionMidGesture()
        {
            Tick(0);
            triggers.Click(1);
            triggers.Press(1.45, Vector2.zero);
            Tick(1.56);
            triggers.Drag(1.6, Vector2.right * 0.05f);
            Tick(1.65);
            triggers.Drag(1.7, Vector2.zero);
            triggers.Drag(1.8, Vector2.right * 0.05f);
            triggers.Release();
            triggers.Click(1.9);
            Tick(2.5);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter, LobbyActions.Shake }, played);
        }

        [Test]
        public void InputDuringFirstSecondAfterCloseCancelsIdleAction()
        {
            Tick(0);
            Tick(10, closed: true);
            Tick(10.5);
            Tick(50.5, idle: 40);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter }, played);
        }

        [Test]
        public void FiveMinutesOfIdleRetriesWhenBusyAndRearmsOnInput()
        {
            Tick(0);
            Tick(60, idle: 60);
            Tick(299, idle: 299);
            canPlay = false;
            Tick(300, idle: 300);
            Assert.AreEqual(1, played.Count);
            canPlay = true;
            Tick(301, idle: 301);
            Tick(315, idle: 315);
            Tick(320);
            Tick(620, idle: 300);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter, LobbyActions.Unattended, LobbyActions.Unattended }, played);
        }

        [Test]
        public void ClosingAnAppThenFortyQuietSecondsFiresOnce()
        {
            Tick(0);
            Tick(10, focused: false);
            Tick(11, focused: false, closed: true);
            Tick(50, idle: 39);
            Assert.AreEqual(1, played.Count);
            Tick(51, idle: 40);
            Tick(60, idle: 49);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter, LobbyActions.AfterAppClose }, played);
            Tick(311, idle: 300);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter, LobbyActions.AfterAppClose, LobbyActions.Unattended }, played);
        }

        [Test]
        public void SwitchingFocusIsNotAnAppCloseAndInputCancelsTheCloseTimer()
        {
            Tick(0);
            Tick(1, focused: false);
            Tick(2);
            Tick(42, idle: 40);
            Tick(43, closed: true);
            Tick(45);
            Tick(85, idle: 40);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter }, played);
        }

        [Test]
        public void ActiveUseReachesThirtyMinutesAndRestartsAtZero()
        {
            Tick(0);
            // Simulate 29:50, then advance the last ten seconds at normal polling intervals.
            for (var second = 1; second <= 1790; second++)
            {
                Tick(second, focused: second < 900, home: second < 1000 || second >= 1500);
            }
            for (var tenth = 17901; tenth < 18000; tenth++)
            {
                Tick(tenth / 10.0, focused: false);
            }
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter }, played);
            Tick(1800, focused: false);
            for (var second = 1801; second < 3600; second++)
            {
                Tick(second, focused: false);
            }
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter, LobbyActions.ExternalActivity }, played);
            Tick(3600, focused: false);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter, LobbyActions.ExternalActivity, LobbyActions.ExternalActivity }, played);
        }

        [Test]
        public void ActiveUsePausesWithoutInputAndRetriesWhenBusy()
        {
            Tick(0);
            for (var second = 1; second <= 1785; second++)
            {
                Tick(second);
            }
            Tick(1890, idle: 105);
            Tick(1891);
            for (var second = 1892; second <= 1900; second++)
            {
                Tick(second);
            }
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter }, played);

            canPlay = false;
            Tick(1901);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter }, played);
            canPlay = true;
            Tick(1902);
            CollectionAssert.AreEqual(new[] { LobbyActions.Enter, LobbyActions.ExternalActivity }, played);
        }

        [Test]
        public void AlphaKeepsDesktopEventAndSourceStateSeparate()
        {
            var holder = new GameObject("AlphaBindingTest");
            try
            {
                var performance = holder.AddComponent<LobbyPerformance>();
                performance.Configure(new[]
                {
                    new LobbyPerformance.ActionBinding
                    {
                        Event = LobbyActions.ExternalActivity, State = LobbyActions.AfterAppClose
                    },
                    new LobbyPerformance.ActionBinding
                    {
                        Event = LobbyActions.AfterAppClose, State = LobbyActions.ExternalActivity
                    }
                });
                Assert.AreEqual(LobbyActions.AfterAppClose,
                    performance.ResolveEvent(LobbyActions.ExternalActivity));
                Assert.AreEqual(LobbyActions.ExternalActivity,
                    performance.ResolveEvent(LobbyActions.AfterAppClose));
                Assert.AreEqual(LobbyActions.AfterAppClose,
                    performance.FindState(LobbyActions.AfterAppClose)?.State);
                Assert.AreEqual(LobbyActions.ExternalActivity,
                    performance.FindState(LobbyActions.ExternalActivity)?.State);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        private bool Record(string state, bool interrupt)
        {
            if (!canPlay)
            {
                return false;
            }
            played.Add(state);
            Assert.AreEqual(state == LobbyActions.Shake || state == LobbyActions.RapidClick, interrupt);
            return true;
        }

        private void Tick(double now, double idle = 0, bool focused = true, bool closed = false, bool home = true)
        {
            triggers.Tick(now, new DesktopActivity(focused, idle, closed), home);
        }
    }
}
