using BH.SDK.Models;
using BH.Services.GameEditor.Services;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The length metadata.json carries is a COUNT of frames converted to seconds, and the two
    // functions that could do that differ by exactly one frame: a 600-frame level at 60 fps lasts
    // ten seconds, while frame->time would answer 9.983 - the instant its last frame begins. The
    // browser prints this number, so the off-by-one is visible on every card.
    //
    // The mirror that keeps memory and the file agreeing is LevelDurationSyncService, which cannot
    // be reached without a scope; what is pinned here is the derivation both it and the save call.

    /// <summary> The level length denormalised into LevelMeta: a frame COUNT, not a frame's time. </summary>
    public class LevelDurationDenormaliseTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Denormalise_CountsTheFrames_NotTheLastFramesTime()
        {
            var meta = new LevelMeta();

            EditorService.DenormaliseDuration(meta, 600, 60);

            Assert.AreEqual(10f, meta.LevelDuration, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Denormalise_OverwritesAStaleLength()
        {
            var meta = new LevelMeta { LevelDuration = 316.58f };

            EditorService.DenormaliseDuration(meta, 1200, 60);

            Assert.AreEqual(20f, meta.LevelDuration, 1e-4f);
        }

        // Zero on LevelMeta.LevelDuration means UNKNOWN, and a level always has at least one frame -
        // so the mirror can never produce that value by writing a real measurement.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Denormalise_AShortestPossibleLevel_IsNotUnknown()
        {
            var meta = new LevelMeta();

            EditorService.DenormaliseDuration(meta, 1, 60);

            Assert.Greater(meta.LevelDuration, 0f);
        }
    }
}
