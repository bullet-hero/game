using BH.SDK.Models;
using BH.Services.GameEditor.Services;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // metadata.json length is a frame COUNT in seconds (600 frames at 60 fps is 10 s, not frame->time's
    // 9.983).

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
