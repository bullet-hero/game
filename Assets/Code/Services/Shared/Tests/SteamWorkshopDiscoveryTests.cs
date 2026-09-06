using System.IO;
using BH.Services.Shared.Build;
using BH.Services.Shared.Steam;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The two halves of finding a Steam client without asking it. Both are the fallback route - the
    // query and `AppInstallDir` come first - but they are also the ONLY part of that route that can
    // be tested at all, which is why they were written as pure functions over strings rather than as
    // code that reads the environment for itself.
    //
    // Every path here is built with `Path.Combine` off a rooted prefix rather than written as a
    // Windows or POSIX literal: these run on one machine and describe three platforms, and a literal
    // would pass for the wrong reason on the host and fail everywhere else.

    /// <summary> Where the Steam client is looked for when it cannot be asked. </summary>
    public class SteamWorkshopDiscoveryTests
    {
        private const string Home = "/home/player";
        private const string ProgramFilesX86 = "C:/Program Files (x86)";
        private const string ProgramFiles = "C:/Program Files";

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Candidates_Windows_PrefersTheThirtyTwoBitProgramFiles()
        {
            var candidates = SteamInstallLocations.Candidates(
                GamePlatform.Windows, Home, ProgramFilesX86, ProgramFiles);

            Assert.That(candidates, Is.EqualTo(new[]
            {
                Path.Combine(ProgramFilesX86, "Steam"),
                Path.Combine(ProgramFiles, "Steam"),
            }), "Steam installs itself under the x86 tree by default, so that one is tried first.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Candidates_Linux_PutsTheSymlinkFirst()
        {
            var candidates = SteamInstallLocations.Candidates(
                GamePlatform.Linux, Home, ProgramFilesX86, ProgramFiles);

            Assert.That(candidates[0], Is.EqualTo(Path.Combine(Home, ".steam", "steam")),
                "`.steam/steam` is the link Steam maintains to wherever it really put itself, so it " +
                "outranks the two places that link usually points at.");
            Assert.That(candidates, Has.Count.EqualTo(3), "Default, Flatpak, and the symlink.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Candidates_MacOS_IsTheApplicationSupportFolder()
        {
            var candidates = SteamInstallLocations.Candidates(
                GamePlatform.MacOS, Home, ProgramFilesX86, ProgramFiles);

            Assert.That(candidates, Is.EqualTo(new[]
            {
                Path.Combine(Home, "Library", "Application Support", "Steam"),
            }));
        }

        [TestCase(GamePlatform.Android)]
        [TestCase(GamePlatform.IOS)]
        [TestCase(GamePlatform.Undefined)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Candidates_WhereSteamDoesNotShip_IsEmpty(GamePlatform platform)
        {
            Assert.That(SteamInstallLocations.Candidates(platform, Home, ProgramFilesX86, ProgramFiles),
                Is.Empty, "An empty list is a real answer here, not a failure to look.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Candidates_WithoutAnEnvironment_SkipsWhatItCannotBuild()
        {
            Assert.That(SteamInstallLocations.Candidates(GamePlatform.Windows, Home, null, ""),
                Is.Empty, "A missing environment folder must not become a relative path.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ParseLibraries_ReadsEveryPathAndUnescapesIt()
        {
            const string Vdf = @"""libraryfolders""
{
    ""0""
    {
        ""path""        ""C:\\Program Files (x86)\\Steam""
        ""label""       """"
    }
    ""1""
    {
        ""path""        ""D:\\SteamLibrary""
    }
}";

            Assert.That(SteamLibraryFolders.Parse(Vdf), Is.EqualTo(new[]
            {
                @"C:\Program Files (x86)\Steam",
                @"D:\SteamLibrary",
            }), "Left escaped, every path matches nothing on disk.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ParseLibraries_TheOldFlatShape_YieldsNothingRatherThanGuessing()
        {
            // Steam wrote libraries as `"1"  "D:\\Games"` before the objects arrived. There is no
            // `path` key to read there, and inventing one out of the numeric keys would also claim
            // every other number in the file.
            Assert.That(SteamLibraryFolders.Parse("\"libraryfolders\"\n{\n\t\"1\"\t\"D:\\\\Games\"\n}"),
                Is.Empty);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("not a vdf at all")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ParseLibraries_Garbage_IsNoLibrariesRatherThanAThrow(string vdf)
        {
            Assert.That(SteamLibraryFolders.Parse(vdf), Is.Empty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ParseLibraries_TheSamePathTwice_IsListedOnce()
        {
            const string Vdf = "\"path\" \"D:\\\\Games\" \"path\" \"D:\\\\Games\"";
            Assert.That(SteamLibraryFolders.Parse(Vdf), Has.Count.EqualTo(1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorkshopFolder_InALibrary_IsBesideSteamapps()
        {
            var library = Path.Combine(Path.GetPathRoot(Path.GetTempPath()), "SteamLibrary");
            var expected = Path.GetFullPath(Path.Combine(library, "steamapps", "workshop", "content", "4546060"));

            Assert.That(SteamWorkshopPath.InLibrary(library, 4546060), Is.EqualTo(expected));
            Assert.That(SteamWorkshopPath.InLibrary(library, SteamWorkshopPath.NoAppId), Is.Null);
            Assert.That(SteamWorkshopPath.InLibrary(null, 4546060), Is.Null);
        }
    }
}
