using System;
using NUnit.Framework;
using PGRDesktop.App;

namespace PGRDesktop.Tests
{
    /// <summary>
    /// Task 1: the second application instance must be rejected by the named mutex gate.
    /// </summary>
    public class SingleInstanceGuardTests
    {
        [Test]
        public void FirstGuard_OwnsTheInstance()
        {
            var name = UniqueName();
            using var guard = new SingleInstanceGuard(name);

            Assert.IsTrue(guard.IsOwner);
        }

        [Test]
        public void SecondGuard_OnSameName_DoesNotOwnTheInstance()
        {
            var name = UniqueName();
            using var first = new SingleInstanceGuard(name);
            using var second = new SingleInstanceGuard(name);

            Assert.IsTrue(first.IsOwner);
            Assert.IsFalse(second.IsOwner, "A second instance must not claim ownership.");
        }

        [Test]
        public void Guard_AfterRelease_CanBeClaimedAgain()
        {
            var name = UniqueName();

            using (var first = new SingleInstanceGuard(name))
            {
                Assert.IsTrue(first.IsOwner);
            }

            using var third = new SingleInstanceGuard(name);
            Assert.IsTrue(third.IsOwner, "After the owner releases the mutex a new instance must start normally.");
        }

        [Test]
        public void EmptyName_IsRejected()
        {
            Assert.Throws<ArgumentException>(() => new SingleInstanceGuard(string.Empty));
        }

        private static string UniqueName()
        {
            return @"Local\PGRDesktop.Tests." + Guid.NewGuid().ToString("N");
        }
    }
}
