using System.IO;
using NUnit.Framework;
using PGRDesktop.App;
using PGRDesktop.Home;
using PGRDesktop.Settings;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class IdleWallpaperTests
    {
        [Test]
        public void OldSettingsDefaultToThirtyMinutesAndAreNotImmediatelyIdle()
        {
            var settings = JsonUtility.FromJson<UserSettings>("{\"Version\":4}");
            settings.Normalize();
            Assert.That(settings.IdleWallpaper.IdleMinutes, Is.EqualTo(30));
            Assert.False(HomeUIController.WallpaperDue(settings.IdleWallpaper, 1799.99, 0, 3000));
            Assert.False(HomeUIController.WallpaperDue(settings.IdleWallpaper, 2000, 0, 1200));
            Assert.True(HomeUIController.WallpaperDue(settings.IdleWallpaper, 1800, 0, 1800));
            settings.IdleWallpaper.Disabled = true;
            Assert.False(HomeUIController.WallpaperDue(settings.IdleWallpaper, 2400, 0, 2400));
        }

        [Test]
        public void FillCropsWithoutStretchingAndHandlesPortraitArt()
        {
            var portrait = IdleWallpaperView.CoverUv(0.5f, 2f, IdleWallpaperFit.Fill);
            Assert.That(portrait, Is.EqualTo(new Rect(0, .375f, 1, .25f)));
            Assert.That(IdleWallpaperView.CoverUv(2, 1, IdleWallpaperFit.Fill), Is.EqualTo(new Rect(.25f, 0, .5f, 1)));
            Assert.That(IdleWallpaperView.CoverUv(2, 1, IdleWallpaperFit.Fit), Is.EqualTo(new Rect(0, 0, 1, 1)));
        }

        [Test]
        public void ScansExternalSteamLibraryPaths()
        {
            var root = Path.GetFullPath("steam");
            var second = Path.GetFullPath("separate library");
            var raw = "\"path\" \"" + second.Replace("\\", "\\\\") + "\"";
            Assert.That(IdleWallpaperLibrary.SteamLibraries(root, raw), Is.EqualTo(new[] { root, second }));
        }

        [Test]
        public void NormalizesAndPersistsAnIndependentWallpaperPlaylist()
        {
            var settings = UserSettings.CreateDefault();
            settings.SelectedCharacterId = "liv-jimeng";
            settings.IdleWallpaper.IdleMinutes = 12;
            settings.IdleWallpaper.LocalFiles = new[] { "test.png", "TEST.PNG", null };
            settings.IdleWallpaper.DisabledImages = new[] { "art:chaos" };
            settings.IdleWallpaper.WorkshopSelection = new[] { "steam:42" };
            settings.IdleWallpaper.FrameRate = 99;
            var copy = JsonUtility.FromJson<UserSettings>(JsonUtility.ToJson(settings));
            copy.Normalize();
            Assert.AreEqual("liv-jimeng", copy.SelectedCharacterId);
            Assert.AreEqual(12, copy.IdleWallpaper.IdleMinutes);
            Assert.AreEqual(15, copy.IdleWallpaper.FrameRate);
            Assert.That(copy.IdleWallpaper.LocalFiles, Is.EqualTo(new[] { "test.png" }));
            Assert.That(copy.IdleWallpaper.WorkshopSelection, Is.EqualTo(new[] { "steam:42" }));
            Assert.False(IdleWallpaperLibrary.BuiltIns[0].Selected(copy.IdleWallpaper));
        }
    }
}
