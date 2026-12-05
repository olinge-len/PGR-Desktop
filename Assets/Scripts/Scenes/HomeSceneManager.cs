using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace PGRDesktop.Scenes
{
    /// <summary>
    /// Asynchronous scene switching on top of <see cref="HomeStageController"/>. Every request gets a
    /// generation; a newer request or a cancelled token means the older one never activates, so a
    /// slow load can never overwrite a newer selection.
    /// </summary>
    public sealed class HomeSceneManager : MonoBehaviour
    {
        public HomeStageController Stage;

        public SceneCatalog Catalog;

        /// <summary>Optional delay used to make the load observable in tests.</summary>
        public float LoadDelaySeconds = 0.05f;

        public string CurrentSceneId => Stage != null ? Stage.CurrentSceneId : string.Empty;

        public string LastError { get; private set; } = string.Empty;

        public event Action<string> SceneLoaded;

        public Task LoadSceneAsync(string sceneId, CancellationToken cancellationToken)
        {
            return LoadInternalAsync(sceneId, cancellationToken);
        }

        public async Task LoadSceneAsync(string sceneId)
        {
            using (var source = new CancellationTokenSource())
            {
                await LoadInternalAsync(sceneId, source.Token);
            }
        }

        private async Task LoadInternalAsync(string sceneId, CancellationToken cancellationToken)
        {
            if (Stage == null)
            {
                LastError = "场景管理器未绑定舞台";
                return;
            }

            if (string.IsNullOrEmpty(sceneId) || Stage.Get(sceneId) == null)
            {
                LastError = "未知场景：" + sceneId;
                return;
            }

            if (Catalog != null)
            {
                var errors = Catalog.Validate();
                if (errors.Count > 0)
                {
                    LastError = "场景清单无效：" + string.Join("; ", errors);
                    return;
                }
            }

            var generation = ++requestGeneration;
            LastError = string.Empty;

            try
            {
                if (LoadDelaySeconds > 0f)
                {
                    await Task.Delay(TimeSpan.FromSeconds(LoadDelaySeconds), cancellationToken);
                }

                cancellationToken.ThrowIfCancellationRequested();
                await Task.Yield();
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (generation != requestGeneration || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (!Stage.Show(sceneId))
            {
                LastError = "切换到场景失败：" + sceneId;
                return;
            }

            SceneLoaded?.Invoke(sceneId);
        }

        private int requestGeneration;
    }
}
