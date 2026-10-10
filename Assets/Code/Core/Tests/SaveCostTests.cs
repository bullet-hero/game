using System;
using System.Diagnostics;
using System.IO;
using BH.SDK.Models;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Services;
using BH.SDK.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // Save cost per stage, measured in the Editor's Mono (about four times a headless .NET run). Asserts
    // almost nothing, like CorpusLoadCostTests. Stages: Copy (frozen window, TryCaptureSave), GetPeakUsage
    // and FontCharacters (hint sweeps in it), Serialize (the pool's half). Docs/Issues/AUTOSAVE_HISTORY.md

    [TestFixture]
    public class SaveCostTests
    {
        private const string CorpusVariable = "BH_BOT_CORPUS";
        private const string DefaultFolder = "TestLevels/BotCorpus";

        /// <summary> Passes per stage; the fastest one is what is reported. </summary>
        private const int Passes = 3;

        private static DirectoryInfo CorpusRoot
        {
            get
            {
                var overridden = Environment.GetEnvironmentVariable(CorpusVariable);
                if (!string.IsNullOrWhiteSpace(overridden)) return new DirectoryInfo(overridden);

                var project = Directory.GetParent(Application.dataPath);
                return new DirectoryInfo(Path.Combine(project!.FullName, DefaultFolder));
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Extreme)]
        public void Save_OfEveryCorpusLevel_ReportsWhereTheTimeGoes()
        {
            var root = CorpusRoot;
            if (!root.Exists)
            {
                TestContext.WriteLine($"No corpus at {root.FullName} - nothing to measure.");
                return;
            }

            var serializer = new SerializationService();
            var measured = 0;

            foreach (var directory in root.GetDirectories())
            {
                var file = new FileInfo(Path.Combine(directory.FullName, "level.json"));
                if (!file.Exists) continue;

                Measure(serializer, directory.Name, file);
                measured++;
            }

            TestContext.WriteLine($"measured {measured} level(s)");
            Assert.Greater(measured, 0, "the corpus holds no readable level.json");
        }

        private static void Measure(SerializationService serializer, string name, FileInfo file)
        {
            var bytes = File.ReadAllBytes(file.FullName);
            var level = serializer.DeserializeEnvelope<Level>(bytes, SerializationType.Json);
            var watch = new Stopwatch();

            // The heap one snapshot leaves behind is half of why this stage is worth removing rather
            // than merely shortening: under a non-generational collector, what the copy allocates is
            // paid for again by every later collection, on whichever thread happens to trigger one.
            var before = GC.GetTotalMemory(true);
            var retained = level.Copy();
            var copyBytes = GC.GetTotalMemory(false) - before;
            GC.KeepAlive(retained);

            var copyMs = Min(watch, () => level.Copy());
            var peakMs = Min(watch, () => LevelCapacityUtils.GetPeakUsage(level, _ => false));
            var fontMs = Min(watch, () => FontCharacterService.Apply(level.Hints, level.Game));
            var writeMs = Min(watch, () => serializer.SerializeEnvelope(level, SerializationType.Json));

            var objects = level.Game?.Objects?.Count ?? 0;

            TestContext.WriteLine(
                $"[{name}] {bytes.Length / 1024d / 1024d:0.0} MB, {objects} objects | " +
                $"copy {copyMs:0} ms (+{copyBytes / 1024d / 1024d:0.0} MB) | " +
                $"peak usage {peakMs:0} ms | font characters {fontMs:0} ms | " +
                $"serialize {writeMs:0} ms | " +
                $"frozen window: save {copyMs + peakMs + fontMs:0} ms, autosave {copyMs:0} ms");
        }

        private static double Min(Stopwatch watch, Action work)
        {
            var best = double.MaxValue;
            for (var pass = 0; pass < Passes; pass++)
            {
                watch.Restart();
                work();
                watch.Stop();
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
            }

            return best;
        }
    }
}
