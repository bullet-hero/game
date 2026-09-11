using System.IO;
using BH.Core.Models;
using BH.SDK.Models;
using BH.SDK.Versions;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // THE ONE BRANCH OF FORWARD COMPATIBILITY A PLAYER ACTUALLY MEETS, and nothing covered it: the
    // level card's "Newer version" word and the confirmation before opening both come from this one
    // comparison, answered off metadata.json alone so that neither costs a read of level.json.
    //
    // WHAT THESE CASES CAN AND CANNOT PIN. They pin the BOUNDARY - the claim this build stamps is
    // never newer than itself, one above always is. What they cannot pin today is WHICH number the
    // boundary is taken from: LevelGenerations.Required() and ModelGenerations.Current are equal
    // while every domain sits at the same generation, so an implementation that reads the wrong one
    // still passes. That is exactly why they are written against Required() symbolically rather than
    // against a literal - the day a domain diverges, these fail instead of quietly measuring the
    // maximum across settings.json and the statistics files.

    [TestFixture]
    public class LevelMetaInfoNewerTests
    {
        private static LevelMetaInfo WithClaim(int minGeneration)
        {
            var meta = new LevelMeta { MinGeneration = minGeneration };
            return new LevelMetaInfo(new DirectoryInfo("."), meta);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALevelThisBuildWouldWrite_IsNotNewerThanItself()
        {
            Assert.IsFalse(WithClaim(LevelGenerations.Required()).NewerThanThisBuild);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OneGenerationAboveWhatThisBuildNeeds_IsNewer()
        {
            Assert.IsTrue(WithClaim(LevelGenerations.Required() + 1).NewerThanThisBuild);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        // Invalid rather than zero, since zero is a real generation - the frozen snapshots are
        // written at it. A file making no claim predates the key or came from another tool, and
        // reading it is what this build was going to do anyway.
        public void ALevelMakingNoClaim_IsNotNewer()
        {
            Assert.IsFalse(WithClaim(ModelGenerations.Invalid).NewerThanThisBuild);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        // A scan that found no metadata at all hands the browser a default struct, and the card is
        // drawn from it before anything else answers. Asking it this question must not throw.
        public void AnInfoWithNoMetadata_IsNotNewer()
        {
            Assert.IsFalse(default(LevelMetaInfo).NewerThanThisBuild);
        }
    }
}
