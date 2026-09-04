using System.Collections.Generic;
using System.Threading;
using BH.Core.Models.Levels;
using BH.Services.Shared.Levels;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // WHETHER A LEVEL MAY BE WRITTEN TO decides two things now: whether the editor opens it in place
    // or offers a copy, and whether the browser offers to delete it. It used to be a private method
    // on one of the two browser hosts, which is why it is worth pinning here rather than there.
    [TestFixture]
    internal class LevelWritabilityTests
    {
        private static readonly IReadOnlyList<ILevelSource> Sources = new ILevelSource[]
        {
            new FakeSource("local", true),
            new FakeSource("builtin", false),
        };

        // The structural half, and it comes first: a level with no folder cannot be written to
        // whatever any source claims about itself.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_RefusesALevelWithNoFolder()
        {
            Assert.IsFalse(LevelWritability.Resolve(false, "local", Sources));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_FollowsTheSource()
        {
            Assert.IsTrue(LevelWritability.Resolve(true, "local", Sources));
            Assert.IsFalse(LevelWritability.Resolve(true, "builtin", Sources));
        }

        // Attribution is SCAN STATE and can be absent, unlike the folder. A level that has one and no
        // resolvable source is what a local level looks like before the scan has labelled it, so the
        // permissive answer is the right one - the destructive caller needs the folder as well, which
        // this has already proven.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        [TestCase(null)]
        [TestCase("")]
        [TestCase("a-source-nobody-registered")]
        public void Resolve_TreatsAnUnattributedLevelAsWritable(string sourceId)
        {
            Assert.IsTrue(LevelWritability.Resolve(true, sourceId, Sources));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_SurvivesAMissingSourceList()
        {
            Assert.IsTrue(LevelWritability.Resolve(true, "local", null));
            Assert.IsFalse(LevelWritability.Resolve(false, "local", null));
        }

        private sealed class FakeSource : ILevelSource
        {
            public FakeSource(string id, bool isWritable)
            {
                Id = id;
                IsWritable = isWritable;
            }

            public string Id { get; }
            public bool IsWritable { get; }

            public UniTask CollectAsync(List<LevelSourceEntry> output, CancellationToken token)
                => UniTask.CompletedTask;
        }
    }
}
