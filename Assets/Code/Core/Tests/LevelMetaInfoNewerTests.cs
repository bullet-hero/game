using System.IO;
using BH.Core.Models;
using BH.SDK.Models;
using BH.SDK.Versions;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The forward-compatibility branch a player meets ("Newer version" word and open confirmation), from
    // metadata.json alone. Written against LevelGenerations.Required() symbolically: Required() equals
    // ModelGenerations.Current while all domains match, so only a divergence tells them apart.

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
