using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PGRDesktop.Characters;
using PGRDesktop.Home;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace PGRDesktop.Tests
{
    public class CharacterInteractionTests
    {
        private GameObject character;
        private GameObject hitAreaObject;

#if UNITY_EDITOR
        private const string ControllerPath = "Assets/TempInteraction.controller";

        private static AnimationClip CreateClip(string name, float length)
        {
            var clip = new AnimationClip { name = name, legacy = false };
            var curve = AnimationCurve.Linear(0f, 0f, length, 0.1f);
            clip.SetCurve(string.Empty, typeof(Transform), "localPosition.x", curve);
            return clip;
        }

        private static RuntimeAnimatorController CreateController()
        {
            var controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var idle = CreateClip("IdleClip", 1f);
            var click = CreateClip("ClickClip", 0.2f);
            var repeated = CreateClip("RepeatedClip", 0.2f);

            var idleState = controller.layers[0].stateMachine.AddState("Idle");
            idleState.motion = idle;
            var clickState = controller.layers[0].stateMachine.AddState("Click");
            clickState.motion = click;
            var repeatedState = controller.layers[0].stateMachine.AddState("RepeatedClick");
            repeatedState.motion = repeated;
            return controller;
        }
#endif

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (character != null)
            {
                Object.Destroy(character);
            }

            if (hitAreaObject != null)
            {
                Object.Destroy(hitAreaObject);
            }

#if UNITY_EDITOR
            if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(ControllerPath) != null)
            {
                UnityEditor.AssetDatabase.DeleteAsset(ControllerPath);
            }
#endif
            yield return null;
        }

#if UNITY_EDITOR
        private CharacterInteractionDriver CreateDriver(params InteractionRule[] rules)
        {
            character = new GameObject("InteractionCharacter");
            var animator = character.AddComponent<Animator>();
            animator.runtimeAnimatorController = CreateController();
            var driver = character.AddComponent<CharacterInteractionDriver>();
            driver.Configure(animator, rules);
            return driver;
        }

        [UnityTest]
        public IEnumerator Click_PlaysConfiguredStateAndReturnsToIdle()
        {
            var driver = CreateDriver(new InteractionRule(InteractionTrigger.Click, "Click"));
            yield return null;

            driver.HandleClick();
            yield return null;

            Assert.AreEqual(InteractionState.Reacting, driver.Controller.State);
            Assert.AreEqual("Click", driver.Controller.CurrentRule.AnimatorTrigger);

            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(InteractionState.Idle, driver.Controller.State);
        }

        [UnityTest]
        public IEnumerator BeginSwitch_KeepsSwitchingUntilNotified()
        {
            var driver = CreateDriver(new InteractionRule(InteractionTrigger.Click, "Click"));
            yield return null;

            driver.HandleClick();
            driver.BeginSwitch();
            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(InteractionState.Switching, driver.Controller.State);
            driver.NotifySwitchFinished();
            Assert.AreEqual(InteractionState.Idle, driver.Controller.State);
        }

        [UnityTest]
        public IEnumerator HitAreaClick_ForwardsToDriverOnce()
        {
            var driver = CreateDriver(new InteractionRule(InteractionTrigger.Click, "Click"));
            hitAreaObject = new GameObject("HitArea", typeof(RectTransform));
            var hitArea = hitAreaObject.AddComponent<CharacterHitArea>();
            hitArea.Driver = driver;
            yield return null;

            var clicked = 0;
            hitArea.Clicked += () => clicked++;
            hitArea.OnPointerClick(new PointerEventData(EventSystem.current));
            yield return null;

            Assert.AreEqual(1, clicked);
            Assert.AreEqual(InteractionState.Reacting, driver.Controller.State);
        }
#endif
    }
}
