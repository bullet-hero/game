using System;
using BH.Services.Shared.Launch;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // A level id is what the format calls a level and a folder is what a person can actually see, so
    // the matcher answers both against one string. It never guesses which was meant: a target that
    // parses as a Guid is an id and nothing else, and everything else is a location.

    /// <summary> Which level `--level &lt;target&gt;` names. </summary>
    public class LaunchTargetMatcherTests
    {
        private static readonly Guid Id = new("5f2b0e6a-1c3d-4b5e-8a9f-0d1e2f3a4b5c");
        private static readonly Guid Other = new("11111111-2222-3333-4444-555555555555");
        private const string Location = @"C:\Users\me\AppData\LocalLow\BH\levels\Volcano";

        [TestCase("5f2b0e6a-1c3d-4b5e-8a9f-0d1e2f3a4b5c")]
        [TestCase("5F2B0E6A-1C3D-4B5E-8A9F-0D1E2F3A4B5C")]
        [TestCase("{5f2b0e6a-1c3d-4b5e-8a9f-0d1e2f3a4b5c}")]
        [TestCase("5f2b0e6a1c3d4b5e8a9f0d1e2f3a4b5c")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Matches_ByLevelId_InEverySpellingOfAGuid(string target)
        {
            Assert.IsTrue(LaunchTargetMatcher.Matches(Id, Location, target));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Matches_ByLevelId_RefusesAnotherLevel()
        {
            Assert.IsFalse(LaunchTargetMatcher.Matches(Other, Location, Id.ToString()));
        }

        // A guid target is never also tried as a path: a level whose FOLDER happens to be named like
        // an id would otherwise answer for a completely different level's id.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Matches_WithAGuidTarget_DoesNotFallBackToTheLocation()
        {
            Assert.IsFalse(LaunchTargetMatcher.Matches(Other, @"C:\levels\" + Id, Id.ToString()));
        }

        [TestCase(@"C:\Users\me\AppData\LocalLow\BH\levels\Volcano")]
        [TestCase("C:/Users/me/AppData/LocalLow/BH/levels/Volcano")]
        [TestCase(@"C:\Users\me\AppData\LocalLow\BH\levels\Volcano\")]
        [TestCase(@"c:\users\me\appdata\locallow\bh\levels\volcano")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Matches_ByLocation_ThroughSeparatorsCaseAndATrailingSlash(string target)
        {
            Assert.IsTrue(LaunchTargetMatcher.Matches(Id, Location, target));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Matches_ByLocation_RefusesAnotherFolder()
        {
            Assert.IsFalse(LaunchTargetMatcher.Matches(Id, Location, @"C:\levels\Cave"));
        }

        // A prefix is not a match: `...\levels\Volcano` must not answer for `...\levels\Volcano 2`.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Matches_ByLocation_RefusesAFolderThatMerelyStartsTheSame()
        {
            Assert.IsFalse(LaunchTargetMatcher.Matches(Id, Location + " 2", Location));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Matches_WithNoTarget_MatchesNothing(string target)
        {
            Assert.IsFalse(LaunchTargetMatcher.Matches(Id, Location, target));
        }

        // A level the game ships is addressed by a URI rather than by a path, and it still has an id.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Matches_WithNoLocation_StillMatchesById()
        {
            Assert.IsTrue(LaunchTargetMatcher.Matches(Id, null, Id.ToString()));
            Assert.IsFalse(LaunchTargetMatcher.Matches(Id, null, @"C:\levels\Volcano"));
        }
    }
}
