using System;
using System.IO;
using System.Threading;
using PGRDesktop.Scenes;
using PGRDesktop.Settings;
using UnityEngine;

namespace PGRDesktop.Home
{
    /// <summary>
    /// Selection layer for the scene page: starts async switches, cancels the previous request and
    /// persists the chosen scene id in the user settings.
    /// </summary>
    public sealed class SceneSelectionController : MonoBehaviour
    {
        private HomeSceneManager manager;
        private CancellationTokenSource pending;
        private Func<SettingsStore> storeFactory;
        private Func<string, bool> ownsScene;

        public string CurrentSceneId => manager != null ? manager.CurrentSceneId : string.Empty;

        public string LastError { get; private set; } = string.Empty;

        public event Action<string> SceneChanged;

        public void Initialize(HomeSceneManager sceneManager, Func<SettingsStore> settingsStoreFactory,
            Func<string, bool> ownsScene = null)
        {
            manager = sceneManager ?? throw new ArgumentNullException(nameof(sceneManager));
            storeFactory = settingsStoreFactory ?? (() => new SettingsStore(Path.Combine(Application.persistentDataPath, "settings.json")));
            this.ownsScene = ownsScene;
        }

        public async void Select(string sceneId)
        {
            if (manager == null)
            {
                LastError = "场景选择尚未初始化";
                return;
            }

            if (manager.Stage?.Get(sceneId) != null && ownsScene?.Invoke(sceneId) == false)
            {
                LastError = "场景尚未解锁：" + sceneId;
                return;
            }

            pending?.Cancel();
            pending?.Dispose();
            pending = new CancellationTokenSource();
            var token = pending.Token;

            await manager.LoadSceneAsync(sceneId, token);

            if (token.IsCancellationRequested)
            {
                return;
            }

            if (!string.IsNullOrEmpty(manager.LastError))
            {
                LastError = manager.LastError;
                return;
            }

            LastError = string.Empty;
            SaveSelection(sceneId);
            SceneChanged?.Invoke(manager.CurrentSceneId);
        }

        private void OnDestroy()
        {
            pending?.Cancel();
            pending?.Dispose();
        }

        private void SaveSelection(string sceneId)
        {
            try
            {
                var store = storeFactory();
                var settings = store.Load();
                settings.SelectedSceneId = sceneId;
                store.Save(settings);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] could not persist the selected scene: " + exception.Message);
            }
        }
    }
}
