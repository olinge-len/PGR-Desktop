using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PGRDesktop.Characters
{
    internal sealed class PyroathLobbyEffect
    {
        private readonly GameObject instance;
        private readonly List<Action<float>> tracks = new List<Action<float>>();

        public PyroathLobbyEffect(GameObject prefab, Transform parent, TextAsset source)
        {
            instance = Object.Instantiate(prefab, parent, false);
            instance.name = prefab.name;
            Scenes.HomeStageController.SetCharacterLayer(instance.transform);
            foreach (var track in JsonUtility.FromJson<EffectTrack>(source.text).nodes)
            {
                var node = instance.transform.Find(track.path);
                if (node != null)
                {
                    Bind(node, track);
                }
            }
            Sample(0f);
        }

        public void Sample(float time)
        {
            foreach (var track in tracks)
            {
                track(time);
            }
        }

        public void Destroy()
        {
            if (instance != null)
            {
                instance.SetActive(false);
                Object.Destroy(instance);
            }
        }

        private void Bind(Transform node, NodeTrack track)
        {
            if (track.active?.Length > 0)
            {
                tracks.Add(time =>
                {
                    var key = track.active.Length - 1;
                    while (key > 0 && time < track.active[key].time)
                    {
                        key--;
                    }
                    var active = track.active[key].value > 0.5f;
                    if (node.gameObject.activeSelf != active)
                    {
                        node.gameObject.SetActive(active);
                    }
                });
            }

            if (track.scaleX?.Length > 0)
            {
                var x = LobbyTrackKey.CreateCurve(track.scaleX);
                var y = LobbyTrackKey.CreateCurve(track.scaleY);
                var z = LobbyTrackKey.CreateCurve(track.scaleZ);
                tracks.Add(time => node.localScale = new Vector3(x.Evaluate(time), y.Evaluate(time), z.Evaluate(time)));
            }

            var renderer = node.GetComponent<Renderer>();
            if (track.materials?.Length > 0 && renderer != null && renderer.sharedMaterial != null)
            {
                BindMaterial(renderer, track.materials);
            }
        }

        private void BindMaterial(Renderer renderer, MaterialTrack[] properties)
        {
            var block = new MaterialPropertyBlock();
            var samples = new List<Action<float>>();
            var colors = new Dictionary<int, Color>();
            foreach (var property in properties)
            {
                var id = Shader.PropertyToID(property.property);
                if (!renderer.sharedMaterial.HasProperty(id))
                {
                    continue;
                }

                var curve = LobbyTrackKey.CreateCurve(property.keys);
                if (property.component < 0)
                {
                    samples.Add(time => block.SetFloat(id, curve.Evaluate(time)));
                }
                else
                {
                    colors[id] = renderer.sharedMaterial.GetColor(id);
                    samples.Add(time =>
                    {
                        var color = colors[id];
                        color[property.component] = curve.Evaluate(time);
                        colors[id] = color;
                    });
                }
            }

            tracks.Add(time =>
            {
                foreach (var sample in samples)
                {
                    sample(time);
                }
                foreach (var color in colors)
                {
                    block.SetColor(color.Key, color.Value);
                }
                renderer.SetPropertyBlock(block);
            });
        }

        [Serializable]
        private sealed class EffectTrack
        {
            public NodeTrack[] nodes;
        }

        [Serializable]
        private sealed class NodeTrack
        {
            public string path;
            public LobbyTrackKey[] active, scaleX, scaleY, scaleZ;
            public MaterialTrack[] materials;
        }

        [Serializable]
        private sealed class MaterialTrack
        {
            public string property;
            public int component;
            public LobbyTrackKey[] keys;
        }
    }
}
