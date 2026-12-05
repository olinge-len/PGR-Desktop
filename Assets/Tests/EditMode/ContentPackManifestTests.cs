using System.Collections.Generic;
using NUnit.Framework;
using PGRDesktop.Characters;

namespace PGRDesktop.Tests
{
    public class ContentPackManifestTests
    {
        private static ContentPackManifest Valid()
        {
            return new ContentPackManifest
            {
                Version = 1,
                PackId = "sample-pack",
                DisplayName = "示例内容包",
                Characters = new List<ManifestCharacter>
                {
                    new ManifestCharacter
                    {
                        Id = "sample",
                        DisplayName = "示例角色",
                        DefaultSkinId = "base",
                        DefaultSceneId = "hangar",
                        Skins = new List<ManifestSkin>
                        {
                            new ManifestSkin
                            {
                                Id = "base",
                                DisplayName = "默认",
                                PrefabAsset = "Assets/Content/Private/Characters/Sample/Sample.prefab",
                                Source = new ManifestSource { Bundle = "sample.ab", ResourcePath = "assets/product/role/body/sample.ab" }
                            }
                        },
                        Interactions = new List<ManifestInteraction>
                        {
                            new ManifestInteraction { Trigger = InteractionTrigger.Click, AnimatorTrigger = "Click" }
                        }
                    }
                }
            };
        }

        [Test]
        public void ValidManifest_HasNoErrors()
        {
            Assert.IsEmpty(Valid().Validate());
        }

        [Test]
        public void MissingPackId_IsReported()
        {
            var manifest = Valid();
            manifest.PackId = string.Empty;

            Assert.IsTrue(manifest.Validate().Exists(error => error.Contains("PackId")));
        }

        [Test]
        public void DuplicateCharacterIds_AreReported()
        {
            var manifest = Valid();
            manifest.Characters.Add(manifest.Characters[0]);

            Assert.IsTrue(manifest.Validate().Exists(error => error.Contains("角色 Id 重复")));
        }

        [Test]
        public void DuplicateSkinIds_AreReported()
        {
            var manifest = Valid();
            manifest.Characters[0].Skins.Add(manifest.Characters[0].Skins[0]);

            Assert.IsTrue(manifest.Validate().Exists(error => error.Contains("皮肤 Id 重复")));
        }

        [Test]
        public void MissingDefaultSkin_IsReported()
        {
            var manifest = Valid();
            manifest.Characters[0].DefaultSkinId = "missing";

            Assert.IsTrue(manifest.Validate().Exists(error => error.Contains("默认皮肤不存在")));
        }

        [Test]
        public void MissingPrefabAsset_IsReported()
        {
            var manifest = Valid();
            manifest.Characters[0].Skins[0].PrefabAsset = string.Empty;

            Assert.IsTrue(manifest.Validate().Exists(error => error.Contains("PrefabAsset")));
        }

        [Test]
        public void AbsolutePrefabPath_IsRejected()
        {
            var manifest = Valid();
            manifest.Characters[0].Skins[0].PrefabAsset = "D:/private/Sample.prefab";

            Assert.IsTrue(manifest.Validate().Exists(error => error.Contains("相对路径")));
        }

        [Test]
        public void AbsoluteSourcePath_IsRejected()
        {
            var manifest = Valid();
            manifest.Characters[0].Skins[0].Source.ResourcePath = "D:/game/sample.ab";

            Assert.IsTrue(manifest.Validate().Exists(error => error.Contains("游戏内相对路径")));
        }

        [Test]
        public void MissingAnimatorTrigger_IsReported()
        {
            var manifest = Valid();
            manifest.Characters[0].Interactions[0].AnimatorTrigger = string.Empty;

            Assert.IsTrue(manifest.Validate().Exists(error => error.Contains("AnimatorTrigger")));
        }

        [Test]
        public void NegativeInteractionValues_AreReported()
        {
            var manifest = Valid();
            manifest.Characters[0].Interactions[0].Cooldown = -1f;

            Assert.IsTrue(manifest.Validate().Exists(error => error.Contains("不能为负")));
        }

        [Test]
        public void EmptyCharacterList_IsReported()
        {
            var manifest = Valid();
            manifest.Characters.Clear();

            Assert.IsTrue(manifest.Validate().Exists(error => error.Contains("没有角色")));
        }
    }
}
