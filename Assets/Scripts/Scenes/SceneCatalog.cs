using System;
using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Scenes
{
    /// <summary>
    /// Ordered list of switchable environments. A ScriptableObject so the runtime references real
    /// assets; <see cref="Validate"/> keeps broken entries out of the selection UI.
    /// </summary>
    [CreateAssetMenu(menuName = "PGR Desktop/Scene Catalog", fileName = "SceneCatalog")]
    public sealed class SceneCatalog : ScriptableObject
    {
        public List<SceneDefinition> Scenes = new List<SceneDefinition>();

        public IReadOnlyList<SceneDefinition> All => Scenes;

        public SceneDefinition Get(string id)
        {
            return Scenes.Find(scene => scene != null && scene.Id == id);
        }

        public List<string> Validate()
        {
            var errors = new List<string>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var scene in Scenes)
            {
                if (scene == null)
                {
                    errors.Add("场景清单包含空条目");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(scene.Id))
                {
                    errors.Add("场景缺少 id");
                    continue;
                }

                if (!ids.Add(scene.Id))
                {
                    errors.Add("场景 id 重复：" + scene.Id);
                }

                if (string.IsNullOrWhiteSpace(scene.SceneName))
                {
                    errors.Add("场景缺少 SceneName：" + scene.Id);
                    continue;
                }

                if (!names.Add(scene.SceneName))
                {
                    errors.Add("场景 SceneName 重复：" + scene.SceneName);
                }
            }

            return errors;
        }
    }
}
