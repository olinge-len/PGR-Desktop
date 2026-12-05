using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PGRDesktop.Settings;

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

            progress.AddInputs(27);
            foreach (var product in ShopProduct.Catalog.Where(item => !item.IsGift))
            {
                Assert.IsTrue(progress.TryPurchase(product.Id, out var message), message);
                Assert.IsFalse(progress.TryPurchase(product.Id, out _));
            }
            progress.AddInputs(41);
            progress.Flush();

            var reopened = new ShopProgress(path);
            Assert.AreEqual(6068, reopened.Balance);
            Assert.AreEqual(68, reopened.TotalInputs);
            Assert.IsTrue(reopened.OwnsSkin("pyroath", "shimmer", "default"));
            Assert.IsTrue(reopened.OwnsSkin("pyroath", "radiance", "default"));
            Assert.IsTrue(reopened.OwnsSkin("selena-pianissimo", "default", "default"));
            Assert.IsTrue(reopened.OwnsScene("homeland"));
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
