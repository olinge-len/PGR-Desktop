using System.Collections.Generic;
using NUnit.Framework;
using PGRDesktop.Characters;

namespace PGRDesktop.Tests
{
    public class InteractionControllerTests
    {
        private static InteractionController Create(params InteractionRule[] rules)
        {
            var controller = new InteractionController(() => 0f);
            controller.Configure(rules);
            return controller;
        }

        private static InteractionRule Enter(string state = "Enter")
        {
            return new InteractionRule(InteractionTrigger.Enter, state);
        }

        private static InteractionRule Click(string state = "Click", float cooldown = 0f)
        {
            return new InteractionRule(InteractionTrigger.Click, state, cooldown);
        }

        private static InteractionRule Repeated(int count = 2, float window = 0.6f, string state = "RepeatedClick")
        {
            return new InteractionRule(InteractionTrigger.RepeatedClick, state) { ClickCount = count, ClickWindow = window };
        }

        [Test]
        public void Enter_PlaysOnceThenReturnsToIdle()
        {
            var controller = Create(Enter());
            var requested = new List<string>();
            controller.AnimationRequested += requested.Add;

            controller.NotifyEntered();

            Assert.AreEqual(InteractionState.Reacting, controller.State);
            CollectionAssert.AreEqual(new[] { "Enter" }, requested);

            controller.NotifyAnimationFinished();
            Assert.AreEqual(InteractionState.Idle, controller.State);
        }

        [Test]
        public void Click_EntersReacting()
        {
            var controller = Create(Click());
            var requested = new List<string>();
            controller.AnimationRequested += requested.Add;

            controller.NotifyClicked();

            Assert.AreEqual(InteractionState.Reacting, controller.State);
            CollectionAssert.AreEqual(new[] { "Click" }, requested);
        }

        [Test]
        public void RepeatedClicks_InsideWindow_FireRepeatedRule()
        {
            var controller = Create(Click("Click"), Repeated(2));
            var requested = new List<string>();
            controller.AnimationRequested += requested.Add;

            controller.NotifyClicked();
            controller.Update(0.1f);
            controller.NotifyClicked();

            CollectionAssert.AreEqual(new[] { "Click", "RepeatedClick" }, requested);
            Assert.AreEqual("RepeatedClick", controller.CurrentRule.AnimatorTrigger);
        }

        [Test]
        public void RepeatedClick_IsNotBlockedBySingleClickCooldown()
        {
            var controller = Create(Click("Click", 0.6f), Repeated(2));
            var requested = new List<string>();
            controller.AnimationRequested += requested.Add;

            controller.NotifyClicked();
            controller.Update(0.1f);
            controller.NotifyClicked();

            CollectionAssert.AreEqual(new[] { "Click", "RepeatedClick" }, requested);
        }

        [Test]
        public void Cooldown_BlocksImmediateSecondClick()
        {
            var controller = Create(Click("Click", 1f));
            var requested = new List<string>();
            controller.AnimationRequested += requested.Add;

            controller.NotifyClicked();
            controller.NotifyAnimationFinished();
            controller.NotifyClicked();

            CollectionAssert.AreEqual(new[] { "Click" }, requested);
        }

        [Test]
        public void CoolingDown_AllowsClickAfterCooldown()
        {
            var controller = Create(Click("Click", 0.5f));
            var requested = new List<string>();
            controller.AnimationRequested += requested.Add;

            controller.NotifyClicked();
            controller.NotifyAnimationFinished();
            controller.Update(0.6f);
            controller.NotifyClicked();

            CollectionAssert.AreEqual(new[] { "Click", "Click" }, requested);
        }

        [Test]
        public void BeginSwitch_IgnoresOldAnimationFinished()
        {
            var controller = Create(Click());
            controller.NotifyClicked();
            Assert.AreEqual(InteractionState.Reacting, controller.State);

            controller.BeginSwitch();
            controller.NotifyAnimationFinished();

            Assert.AreEqual(InteractionState.Switching, controller.State, "旧动作完成不能结束切换");
            controller.NotifySwitchFinished();
            Assert.AreEqual(InteractionState.Idle, controller.State);
        }

        [Test]
        public void NoRules_BecomesUnavailable()
        {
            var controller = Create();

            Assert.AreEqual(InteractionState.Unavailable, controller.State);
            controller.NotifyClicked();
            Assert.AreEqual(InteractionState.Unavailable, controller.State);
        }

        [Test]
        public void NonInterruptibleReaction_IgnoresClicks()
        {
            var click = new InteractionRule(InteractionTrigger.Click, "Click") { Interruptible = false };
            var controller = Create(click);
            var requested = new List<string>();
            controller.AnimationRequested += requested.Add;

            controller.NotifyClicked();
            controller.NotifyClicked();

            CollectionAssert.AreEqual(new[] { "Click" }, requested);
        }

        [Test]
        public void IdleTimeout_FiresConfiguredRule()
        {
            var timeout = new InteractionRule(InteractionTrigger.IdleTimeout, "IdleTimeout") { IdleTimeout = 5f };
            var controller = Create(timeout);
            var requested = new List<string>();
            controller.AnimationRequested += requested.Add;

            controller.Update(2f);
            Assert.AreEqual(InteractionState.Idle, controller.State);
            Assert.IsEmpty(requested);

            controller.Update(4f);
            Assert.AreEqual(InteractionState.Reacting, controller.State);
            CollectionAssert.AreEqual(new[] { "IdleTimeout" }, requested);
        }

        [Test]
        public void EnterWithoutRule_StaysIdle()
        {
            var controller = Create(Click());

            controller.NotifyEntered();

            Assert.AreEqual(InteractionState.Idle, controller.State);
        }
    }
}
