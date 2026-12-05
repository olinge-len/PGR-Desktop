using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using PGRDesktop.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PGRDesktop.Tests
{
    public class HomeSceneManagerTests
    {
        private static IEnumerator LoadHome()
        {
            var operation = SceneManager.LoadSceneAsync("Home");
            Assert.IsNotNull(operation);
            yield return operation;
            yield return null;
        }

        private static HomeSceneManager CreateManager(HomeStageController stage, float delay = 0.15f)
        {
            var managerObject = new GameObject("TestSceneManager");
            var manager = managerObject.AddComponent<HomeSceneManager>();
            manager.Stage = stage;
            manager.LoadDelaySeconds = delay;
            return manager;
        }

        [UnityTest]
        public IEnumerator NewerRequestWins_WhenOlderIsStillLoading()
        {
            yield return LoadHome();
            var stage = Object.FindObjectOfType<HomeStageController>();
            if (stage == null || stage.AllScenes.Count < 2)
            {
                Assert.Ignore("private scene content is not imported in this checkout.");
            }

            var manager = CreateManager(stage);
            var first = stage.AllScenes[0].Id;
            var second = stage.AllScenes[1].Id;

            var slow = manager.LoadSceneAsync(first, CancellationToken.None);
            var fast = manager.LoadSceneAsync(second, CancellationToken.None);

            yield return new WaitUntil(() => slow.IsCompleted && fast.IsCompleted);

            Assert.AreEqual(second, manager.CurrentSceneId, "后发起的场景必须胜出");
            foreach (var scene in stage.AllScenes)
            {
                Assert.AreEqual(scene.Id == second, scene.Root.activeInHierarchy,
                    "只允许选中的场景处于激活状态：" + scene.Id);
            }

            Object.Destroy(manager.gameObject);
        }

        [UnityTest]
        public IEnumerator CancelledRequest_DoesNotActivateOldScene()
        {
            yield return LoadHome();
            var stage = Object.FindObjectOfType<HomeStageController>();
            if (stage == null || stage.AllScenes.Count < 2)
            {
                Assert.Ignore("private scene content is not imported in this checkout.");
            }

            var manager = CreateManager(stage);
            var initial = stage.AllScenes[0].Id;
            manager.Stage.Show(initial);
            yield return null;

            var target = stage.AllScenes[1].Id;
            using (var source = new CancellationTokenSource())
            {
                var pending = manager.LoadSceneAsync(target, source.Token);
                source.Cancel();
                yield return new WaitUntil(() => pending.IsCompleted);
            }

            Assert.AreEqual(initial, manager.CurrentSceneId, "取消后不能切换场景");
            Assert.IsFalse(stage.Get(target).Root.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator UnknownScene_ReportsErrorAndKeepsCurrent()
        {
            yield return LoadHome();
            var stage = Object.FindObjectOfType<HomeStageController>();
            if (stage == null)
            {
                Assert.Ignore("private scene content is not imported in this checkout.");
            }

            var manager = CreateManager(stage, 0f);
            var before = manager.CurrentSceneId;

            var task = manager.LoadSceneAsync("does-not-exist");
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.AreEqual(before, manager.CurrentSceneId);
            Assert.IsNotEmpty(manager.LastError);
        }

        [UnityTest]
        public IEnumerator LoadingSameSceneTwice_IsIdempotent()
        {
            yield return LoadHome();
            var stage = Object.FindObjectOfType<HomeStageController>();
            if (stage == null || stage.AllScenes.Count == 0)
            {
                Assert.Ignore("private scene content is not imported in this checkout.");
            }

            var manager = CreateManager(stage);
            var id = stage.AllScenes[0].Id;

            var first = manager.LoadSceneAsync(id);
            yield return new WaitUntil(() => first.IsCompleted);
            var second = manager.LoadSceneAsync(id);
            yield return new WaitUntil(() => second.IsCompleted);

            Assert.AreEqual(id, manager.CurrentSceneId);
            Assert.IsEmpty(manager.LastError);
        }
    }
}
