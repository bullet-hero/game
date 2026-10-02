using System;
using System.IO;
using BH.Services.GameEditor.VideoExport;
using BH.Services.GameEditor.VideoExport.Ffmpeg;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary> RecordingPaths: the per-level folder, the job temp folder and the default output name. </summary>
    public class RecordingPathsTests
    {
        private static readonly Guid Level = new("0f8fad5b-d9cb-469f-a165-70867728950e");
        private static readonly DateTime Now = new(2026, 10, 2, 21, 5, 9);

        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bh-recordings-tests", Path.GetRandomFileName());
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        private static readonly BH.Services.GameEditor.VideoExport.Models.VideoPreset Mp4 =
            FfmpegArguments.ToPreset(FfmpegArguments.Find("h264_mp4"), "libx264");

        private static readonly BH.Services.GameEditor.VideoExport.Models.VideoPreset Sequence =
            FfmpegArguments.ToPreset(FfmpegArguments.Find(FfmpegArguments.SequencePresetId), "png");

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TempDir_SitsUnderTheLevelsDotTmp()
        {
            var job = Guid.NewGuid();
            var expected = Path.Combine(_root, Level.ToString(), ".tmp", job.ToString("N"));

            Assert.AreEqual(expected, RecordingPaths.TempDir(_root, Level, job));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void DefaultOutput_IsNameAndTimestampWithTheExtension()
        {
            var path = RecordingPaths.DefaultOutput(_root, Level, "My Level", Mp4, Now);

            Assert.AreEqual(Path.Combine(_root, Level.ToString(), "My Level_20261002-210509.mp4"), path);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void DefaultOutput_Sequence_IsAFolderName()
        {
            var path = RecordingPaths.DefaultOutput(_root, Level, "My Level", Sequence, Now);

            Assert.AreEqual(Path.Combine(_root, Level.ToString(), "My Level_20261002-210509"), path);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void DefaultOutput_Collision_GetsANumberSuffix()
        {
            var dir = Path.Combine(_root, Level.ToString());
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "L_20261002-210509.mp4"), "");
            File.WriteAllText(Path.Combine(dir, "L_20261002-210509_2.mp4"), "");

            var path = RecordingPaths.DefaultOutput(_root, Level, "L", Mp4, Now);

            Assert.AreEqual(Path.Combine(dir, "L_20261002-210509_3.mp4"), path);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void SweepTemp_RemovesEveryJobButTheKeptOne()
        {
            var keep = Guid.NewGuid();
            var stale = Guid.NewGuid();
            Directory.CreateDirectory(RecordingPaths.TempDir(_root, Level, keep));
            Directory.CreateDirectory(RecordingPaths.TempDir(_root, Level, stale));
            File.WriteAllText(Path.Combine(RecordingPaths.TempDir(_root, Level, stale), "pass1.mp4"), "x");

            Assert.AreEqual(1, RecordingPaths.SweepTemp(_root, Level, keep));
            Assert.IsTrue(Directory.Exists(RecordingPaths.TempDir(_root, Level, keep)));
            Assert.IsFalse(Directory.Exists(RecordingPaths.TempDir(_root, Level, stale)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void SweepTemp_NothingKept_RemovesTheTempRootToo()
        {
            Directory.CreateDirectory(RecordingPaths.TempDir(_root, Level, Guid.NewGuid()));
            File.WriteAllText(Path.Combine(RecordingPaths.LevelDir(_root, Level), "video.mp4"), "x");

            RecordingPaths.SweepTemp(_root, Level, null);

            Assert.IsFalse(Directory.Exists(RecordingPaths.TempRoot(_root, Level)));
            Assert.IsTrue(File.Exists(Path.Combine(RecordingPaths.LevelDir(_root, Level), "video.mp4")),
                "a finished recording is never touched");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void DefaultOutput_SanitizesTheNameAndFallsBackWhenEmpty()
        {
            var bad = RecordingPaths.DefaultOutput(_root, Level, "a/b", Mp4, Now);
            var empty = RecordingPaths.DefaultOutput(_root, Level, "   ", Mp4, Now);

            Assert.AreEqual(Path.Combine(_root, Level.ToString()), Path.GetDirectoryName(bad));
            Assert.AreEqual("a_b_20261002-210509.mp4", Path.GetFileName(bad));
            Assert.AreEqual("level_20261002-210509.mp4", Path.GetFileName(empty));
        }
    }
}