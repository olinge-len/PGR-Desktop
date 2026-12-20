using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PGRDesktop.Settings;
using PGRDesktop.Characters;

namespace PGRDesktop.Tests
{
    public class ShopProgressTests
    {
        private string directory;
        private string path;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "pgr-progress-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "progress.json");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(directory, true);

        [Test]
        public void PurchasesAndInputTotalsSurviveReload()
        {
            var progress = new ShopProgress(path);
            Assert.AreEqual(10000, progress.Balance);
            Assert.IsTrue(progress.OwnsSkin("pyroath", "default", "default"));
            Assert.IsTrue(progress.OwnsScene("hangar"));
            Assert.IsFalse(progress.OwnsSkin("pyroath", "shimmer", "default"));
            Assert.IsFalse(progress.OwnsSkin("pyroath", "radiance", "default"));
            Assert.IsFalse(progress.OwnsSkin("selena-pianissimo", "default", "default"));
            Assert.IsFalse(progress.OwnsScene("homeland"));

            progress.AddInputs(5027);
            foreach (var product in ShopProduct.Catalog.Where(item => !item.IsGift))
            {
                Assert.IsTrue(progress.TryPurchase(product.Id, out var message), message);
                Assert.IsFalse(progress.TryPurchase(product.Id, out _));
            }
            progress.AddInputs(41);
            progress.Flush();

            var reopened = new ShopProgress(path);
            Assert.AreEqual(68, reopened.Balance);
            Assert.IsTrue(reopened.OwnsSkin("selena-pianissimo", "yaoxian", "default"));
            Assert.IsTrue(reopened.OwnsSkin("selena-pianissimo", "xiguang", "default"));
            Assert.IsTrue(reopened.OwnsSkin("pyroath", LobbyActions.PyroathDawnSkinId, "default"));
            Assert.AreEqual(5068, reopened.TotalInputs);
            Assert.IsTrue(reopened.OwnsSkin("pyroath", "shimmer", "default"));
            Assert.IsTrue(reopened.OwnsSkin("pyroath", "radiance", "default"));
            Assert.IsTrue(reopened.OwnsSkin("selena-pianissimo", "default", "default"));
            Assert.IsTrue(reopened.OwnsScene("homeland"));
            Assert.IsTrue(reopened.OwnsScene(LobbyActions.DawnWeddingSceneId));
            Assert.IsTrue(reopened.Owns("character:liv-jimeng"));
            Assert.IsTrue(reopened.Owns("character:alpha-nimian"));
            Assert.IsTrue(reopened.OwnsSkin("alpha-nimian", "default", "default"));
        }

        [Test]
        public void AlphaNimianCosts1000AndReleasesOnlyItsDefaultOutfit()
        {
            File.WriteAllText(path,
                "{\"Version\":1,\"Balance\":999,\"TotalInputs\":0,\"Purchases\":[]}");
            var progress = new ShopProgress(path);
            Assert.IsFalse(progress.OwnsSkin("alpha-nimian", "default", "default"));
            Assert.AreEqual(1000, ShopProduct.Catalog.Single(item => item.Id == "character:alpha-nimian").Price);
            Assert.IsFalse(progress.TryPurchase("character:alpha-nimian", out _),
                "999 credits must not unlock a 1000-credit character.");

            progress.AddInputs(1);
            Assert.IsTrue(progress.TryPurchase("character:alpha-nimian", out var message), message);
            Assert.AreEqual(0, progress.Balance);
            Assert.IsTrue(progress.OwnsSkin("alpha-nimian", "default", "default"));
            Assert.IsFalse(progress.TryPurchase("character:alpha-nimian", out _),
                "A repeated purchase must not charge again.");

            var reopened = new ShopProgress(path);
            Assert.AreEqual(0, reopened.Balance);
            Assert.IsTrue(reopened.Owns("character:alpha-nimian"));
            Assert.IsTrue(reopened.OwnsSkin("alpha-nimian", "default", "default"));
            Assert.IsFalse(reopened.OwnsSkin("alpha-nimian", "other", "default"));
            Assert.AreEqual(1, ShopProduct.Catalog.Count(item =>
                item.Category == ShopCategory.Character && item.ContentId == "alpha-nimian"));
            Assert.AreEqual("AlphaNimian",
                ShopProduct.Catalog.Single(item => item.Id == "character:alpha-nimian").Art);
        }

        [Test]
        public void WeddingSceneCosts2000AndDoesNotGrantSkinOrDependOnIt()
        {
            var progress = new ShopProgress(path);
            var id = LobbyActions.DawnWeddingSceneId;
            Assert.IsFalse(progress.OwnsScene(id));
            Assert.IsTrue(progress.TryPurchase("scene:" + id, out var message), message);
            var restored = new ShopProgress(path);
            Assert.AreEqual(8000, restored.Balance);
            Assert.IsTrue(restored.OwnsScene(id));
            Assert.IsFalse(restored.OwnsSkin("pyroath", LobbyActions.PyroathDawnSkinId, "default"));
        }

        [Test]
        public void WeddingActionRequiresTheSceneButOtherActionsStillWorkEverywhere()
        {
            var special = new LobbyPerformance.ActionBinding { RequiredSceneId = LobbyActions.DawnWeddingSceneId };
            Assert.IsFalse(special.AllowsScene("hangar"));
            Assert.IsFalse(special.AllowsScene("homeland"));
            Assert.IsFalse(special.AllowsScene(null));
            Assert.IsTrue(special.AllowsScene(LobbyActions.DawnWeddingSceneId));
            Assert.IsTrue(new LobbyPerformance.ActionBinding().AllowsScene("hangar"));
        }

        [Test]
        public void GiftCanBePurchasedAgainAndOnlyChargesTheBalance()
        {
            File.WriteAllText(path, "{\"Version\":1,\"Balance\":199,\"TotalInputs\":0,\"Purchases\":[\"scene:homeland\"]}");
            var progress = new ShopProgress(path);
            Assert.IsTrue(progress.TryPurchase("gift:trust", out var first), first);
            Assert.AreEqual(99, progress.Balance);
            Assert.IsFalse(progress.TryPurchase("gift:trust", out _));

            progress.AddInputs(1);
            Assert.IsTrue(progress.TryPurchase("gift:trust", out var second), second);
            var reopened = new ShopProgress(path);
            Assert.AreEqual(0, reopened.Balance);
            Assert.AreEqual(1, reopened.TotalInputs);
            Assert.IsFalse(reopened.Owns("gift:trust"));
            Assert.IsTrue(reopened.OwnsScene("homeland"));
        }

        [Test]
        public void BackupContainsTheLatestConfirmedPurchase()
        {
            var progress = new ShopProgress(path);
            Assert.IsTrue(progress.TryPurchase("scene:homeland", out _));
            File.WriteAllText(path, "{ damaged");
            var recovered = new ShopProgress(path);
            Assert.IsTrue(recovered.OwnsScene("homeland"));
            Assert.AreEqual(9000, recovered.Balance);
            recovered.AddInputs(3);
            recovered.Flush();
            Assert.AreEqual(9003, new ShopProgress(path).Balance);
        }

        [Test]
        public void NewerVersionIsReadOnly()
        {
            const string newer = "{\"Version\":2,\"Balance\":1234,\"TotalInputs\":234,\"Purchases\":[\"scene:homeland\"],\"Future\":42}";
            File.WriteAllText(path, newer);
            var progress = new ShopProgress(path);
            Assert.IsFalse(progress.CanWrite);
            Assert.IsTrue(progress.OwnsScene("homeland"));
            Assert.AreEqual(1234, progress.Balance);
            progress.AddInputs(100);
            progress.Flush();
            Assert.IsFalse(progress.TryPurchase("character:selena-pianissimo", out _));
            Assert.AreEqual(newer, File.ReadAllText(path));
        }

        [Test]
        public void FailedCommitDoesNotChargeOrGrantAndCanBeRetried()
        {
            Directory.CreateDirectory(path + ".tmp");
            var progress = new ShopProgress(path);
            progress.AddInputs(20);
            Assert.IsFalse(progress.TryPurchase("scene:homeland", out _));
            Assert.IsFalse(progress.OwnsScene("homeland"));
            Assert.AreEqual(10020, progress.Balance);

            Directory.Delete(path + ".tmp");
            Assert.IsTrue(progress.TryPurchase("scene:homeland", out var message), message);
            var restored = new ShopProgress(path);
            Assert.AreEqual(9020, restored.Balance);
            Assert.AreEqual(20, restored.TotalInputs);
            Assert.IsTrue(restored.OwnsScene("homeland"));
        }

        [Test]
        public void BalanceTooLowCannotPurchaseAndUnknownPurchasesAreRetained()
        {
            File.WriteAllText(path, "{\"Version\":1,\"Balance\":999,\"TotalInputs\":0,\"Purchases\":[\"scene:future\"]}");
            var progress = new ShopProgress(path);
            Assert.IsFalse(progress.TryPurchase("scene:homeland", out _));
            Assert.AreEqual(999, progress.Balance);
            progress.AddInputs(1);
            Assert.IsTrue(progress.TryPurchase("scene:homeland", out var message), message);
            var restored = new ShopProgress(path);
            Assert.IsTrue(restored.OwnsScene("future"));
            Assert.AreEqual(0, restored.Balance);
        }
    }
}
