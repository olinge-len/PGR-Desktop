using System;
using UnityEngine;

namespace PGRDesktop.Scenes
{
    /// <summary>One home environment entry used by the scene catalog and selection UI.</summary>
    [Serializable]
    public sealed class SceneDefinition
    {
        public string Id;
        public string DisplayName;
        public string SceneName;
        public string CharacterAnchorPath;
        public string CameraPath;

        public SceneDefinition()
        {
        }

        public SceneDefinition(string id, string displayName, string sceneName, string characterAnchorPath = "", string cameraPath = "")
        {
            Id = id;
            DisplayName = displayName;
            SceneName = sceneName;
            CharacterAnchorPath = characterAnchorPath;
            CameraPath = cameraPath;
        }

        public bool IsValid => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(SceneName);
    }
}
