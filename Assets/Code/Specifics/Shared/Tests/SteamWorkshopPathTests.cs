using System.IO;
using BH.Services.Shared.Build;
using BH.Specifics.Shared.Steam;
using NUnit.Framework;

namespace BH.Specifics.Shared.Tests
{
    // Pins the COUNT: going up one or three levels lands on a real, wrong folder and nothing on screen says
    // so. Paths use `Path.Combine` off a rooted prefix: GetFullPath follows the HOST's rules.

    /// <summary> The Steam workshop content folder is two levels up from the install folder. </summary>
    public class SteamWorkshopPathTests
    {
        private const uint AppId = 4546060;

        private static string Root => Path.GetPathRoot(Path.GetTempPath());

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_FromAnInstallFolder_LandsBesideCommon()
        {
            var library = Path.Combine(Root, "SteamLibrary", "steamapps");
            var install = Path.Combine(library, "common", "Bullet Hero");
            var expected = Path.GetFullPath(Path.Combine(library, "workshop", "content", AppId.ToString()));

            Assert.That(SteamWorkshopPath.Resolve(install, AppId), Is.EqualTo(expected));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_TrailingSeparator_ChangesNothing()
        {
            var install = Path.Combine(Root, "SteamLibrary", "steamapps", "common", "Bullet Hero");

            Assert.That(SteamWorkshopPath.Resolve(install + Path.DirectorySeparatorChar, AppId),
                Is.EqualTo(SteamWorkshopPath.Resolve(install, AppId)),
                "Steam is free to hand back a path with or without one.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Result_IsNormalized()
        {
            var install = Path.Combine(Root, "SteamLibrary", "steamapps", "common", "Bullet Hero");
            var resolved = SteamWorkshopPath.Resolve(install, AppId);

            Assert.That(resolved, Does.Not.Contain(".."),
                "An unresolved '..' reaches DirectoryInfo and every log line that prints the path.");
            Assert.That(resolved, Does.Not.Contain("common"),
                "Going up two levels is what leaves the game's own install folder behind.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_NoAppId_IsNull()
        {
            var install = Path.Combine(Root, "SteamLibrary", "steamapps", "common", "Bullet Hero");

            Assert.That(SteamWorkshopPath.Resolve(install, BuildSpec.NoSteamAppId), Is.Null,
                "An unauthored app id must not produce a folder named after zero.");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_WithoutAnInstallFolder_IsNull(string installDirectory)
        {
            Assert.That(SteamWorkshopPath.Resolve(installDirectory, AppId), Is.Null,
                "Steam answers an empty string when it does not know the app - that is not a root path.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_MalformedInstallFolder_IsNullRatherThanThrowing()
        {
            // This runs while the DI container is being built, where an exception is the whole game.
            Assert.That(SteamWorkshopPath.Resolve("\0", AppId), Is.Null);
        }
    }
}
