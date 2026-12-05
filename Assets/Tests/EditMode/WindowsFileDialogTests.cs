using NUnit.Framework;
using PGRDesktop.App;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class WindowsFileDialogTests
    {
        [Test]
        public void EditorRun_DoesNotOpenNativeDialog()
        {
            // Native dialogs would block batch runs; the editor path must be a no-op.
            Assert.IsFalse(WindowsFileDialog.IsSupported);
            Assert.IsNull(WindowsFileDialog.OpenFile("open", "*.json\0*.json\0"));
            Assert.IsNull(WindowsFileDialog.SaveFile("save", "*.json\0*.json\0"));
        }

        [Test]
        public void PlayerPlatform_IsTheOnlySupportedTarget()
        {
            var expected = Application.platform == RuntimePlatform.WindowsPlayer;
            Assert.AreEqual(expected, WindowsFileDialog.IsSupported);
        }
    }
}
