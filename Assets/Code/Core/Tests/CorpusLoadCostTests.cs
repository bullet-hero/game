using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using BH.SDK.Models;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Utils;
using BH.SDK.Validations;
using BH.SDK.Validations.Graph;
using BH.SDK.Versions;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // Per-stage load cost on the real corpus (Docs/Issues/LOADING_VOLCANO_HANDOFF.md). Asserts almost
    // nothing on purpose: a budget would be a benchmark assertion. An absent corpus passes with a line.

    [TestFixture]
    public class CorpusLoadCostTests
    {
        private const string CorpusVariable = "BH_BOT_CORPUS";
        private const string DefaultFolder = "TestLevels/BotCorpus";

        /// <summary> Deserialization passes per level; the fastest one is what is reported. </summary>
        private const int Passes = 3;

        // One pass: the frozen reflective baseline is about six times slower and nothing will move it.
        private const int BaselinePasses = 1;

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
        public void Load_OfEveryCorpusLevel_ReportsWhereTheTimeGoes()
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

            // MIN of several passes, not a mean: a 20%+ run-to-run spread swallows a real optimisation.
            var baseline = Collected();
            var watch = new Stopwatch();

            Level level = null;
            var deserializeMs = double.MaxValue;
            var passes = new double[Passes];

            for (var pass = 0; pass < Passes; pass++)
            {
                watch.Restart();
                level = serializer.DeserializeEnvelope<Level>(bytes, SerializationType.Json);
                watch.Stop();

                passes[pass] = watch.Elapsed.TotalMilliseconds;
                if (passes[pass] < deserializeMs) deserializeMs = passes[pass];
            }

            // Expansion is a timed stage of a load, run before the analyzers like LevelLoaderService does.
            watch.Restart();
            var expansion = PrefabVirtualizationUtils.Expand(level);
            watch.Stop();
            var expandMs = watch.Elapsed.TotalMilliseconds;

            // The live heap the parsed level LEAVES BEHIND, which is the one number the handoff's
            // GC hypothesis needs: every later pass over the same level marks all of it.
            var resident = Collected() - baseline;

            var analyzer = new RuleAnalyzer();
            var settings = new RuleAnalyzerSettings();

            watch.Restart();
            var ruleIssues = analyzer.Analyze(level, settings);
            watch.Stop();
            var ruleMs = watch.Elapsed.TotalMilliseconds;

            watch.Restart();
            var graphIssues = new LevelGraphAnalyzer().Analyze(level);
            watch.Stop();
            var graphMs = watch.Elapsed.TotalMilliseconds;

            var objects = level.Game?.Objects?.Count ?? 0;

            TestContext.WriteLine(
                $"[{name}] {bytes.Length / 1024d / 1024d:0.0} MB, {objects} objects | " +
                $"deserialize {deserializeMs:0} ms (passes {string.Join("/", System.Array.ConvertAll(passes, ms => ms.ToString("0")))}) | " +
                $"expand {expandMs:0} ms ({expansion.Expanded} rebuilt, {expansion.Count} issues) | " +
                $"rules {ruleMs:0} ms ({ruleIssues.Count} issues) | " +
                $"graph {graphMs:0} ms ({graphIssues.Count} issues) | " +
                $"total {deserializeMs + expandMs + ruleMs + graphMs:0} ms | " +
                $"resident {resident / 1024d / 1024d:0.0} MB");
        }

        // The generated (blob) codec on the same levels and the same three-pass minimum; asserts nothing,
        // it reports the size of the prize.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Extreme)]
        public void Load_OfEveryCorpusLevel_ComparesJsonAgainstBlob()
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

                Compare(serializer, directory.Name, file);
                measured++;
            }

            Assert.Greater(measured, 0, "the corpus holds no readable level.json");
        }

        private static void Compare(SerializationService serializer, string name, FileInfo file)
        {
            var json = File.ReadAllBytes(file.FullName);

            var blobSerializer = serializer.GetDataSerializer(SerializationType.Blob);
            var attribute = typeof(Level).GetCustomAttribute<ModelGenerationAttribute>();

            var watch = new Stopwatch();

            // The level is the last timed read's own result, not a fourth deserialization.
            var jsonMs = double.MaxValue;
            Level level = null;
            for (var pass = 0; pass < Passes; pass++)
            {
                watch.Restart();
                level = serializer.DeserializeEnvelope<Level>(json, SerializationType.Json);
                watch.Stop();
                jsonMs = Math.Min(jsonMs, watch.Elapsed.TotalMilliseconds);
            }

            var writeMs = double.MaxValue;
            byte[] blob = null;
            for (var pass = 0; pass < Passes; pass++)
            {
                watch.Restart();
                blob = blobSerializer.SerializeEnvelope(attribute.Domain,
                    new EnvelopeData(attribute.Generation, level));
                watch.Stop();
                writeMs = Math.Min(writeMs, watch.Elapsed.TotalMilliseconds);
            }

            var blobMs = double.MaxValue;
            Level back = null;
            for (var pass = 0; pass < Passes; pass++)
            {
                watch.Restart();
                back = (Level)blobSerializer.DeserializeEnvelope(blob, typeof(Level)).RawPayload;
                watch.Stop();
                blobMs = Math.Min(blobMs, watch.Elapsed.TotalMilliseconds);
            }

            // The round trip is checked here rather than assumed: a fast reader that loses data is
            // not a faster reader. Equals walks the whole graph.
            var identical = level.Equals(back);

            TestContext.WriteLine(
                $"[{name}] json {json.Length / 1024d / 1024d:0.0} MB in {jsonMs:0} ms | " +
                $"blob {blob.Length / 1024d / 1024d:0.0} MB in {blobMs:0} ms " +
                $"(write {writeMs:0} ms) | speedup {jsonMs / blobMs:0.0}x | " +
                $"size {(double)blob.Length / json.Length:0.00}x | round trip {(identical ? "equal" : "DIFFERENT")}");

            Assert.IsTrue(identical, $"[{name}] the blob round trip changed the level");
        }

        // A BYTE comparison, not a round trip: a generated reader agrees with its own mistakes (4494 tests
        // once passed over a game that could not open a level).

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Extreme)]
        public void EveryCorpusLevel_IsWrittenAndReadIdenticallyByBothJsonPaths()
        {
            var root = CorpusRoot;
            if (!root.Exists)
            {
                TestContext.WriteLine($"No corpus at {root.FullName} - nothing to measure.");
                return;
            }

            var reflective = SerializationService.CreateWithoutGeneratedCodecs();
            var generated = new SerializationService();
            var measured = 0;

            foreach (var directory in root.GetDirectories())
            {
                var file = new FileInfo(Path.Combine(directory.FullName, "level.json"));
                if (!file.Exists) continue;

                CompareJson(reflective, generated, directory.Name, file);
                measured++;
            }

            Assert.Greater(measured, 0, "the corpus holds no readable level.json");
        }

        private static void CompareJson(SerializationService reflective, SerializationService generated,
            string name, FileInfo file)
        {
            var bytes = File.ReadAllBytes(file.FullName);
            var watch = new Stopwatch();

            var oldMs = double.MaxValue;
            Level oldLevel = null;
            for (var pass = 0; pass < BaselinePasses; pass++)
            {
                watch.Restart();
                oldLevel = reflective.DeserializeEnvelope<Level>(bytes, SerializationType.Json);
                watch.Stop();
                oldMs = Math.Min(oldMs, watch.Elapsed.TotalMilliseconds);
            }

            var newMs = double.MaxValue;
            Level newLevel = null;
            for (var pass = 0; pass < Passes; pass++)
            {
                watch.Restart();
                newLevel = generated.DeserializeEnvelope<Level>(bytes, SerializationType.Json);
                watch.Stop();
                newMs = Math.Min(newMs, watch.Elapsed.TotalMilliseconds);
            }

            // Written by both, from the SAME graph, and compared as text - the strongest statement
            // available about a format: a level saved by this build is the file the last one wrote.
            var oldWriteMs = double.MaxValue;
            string oldText = null;
            for (var pass = 0; pass < BaselinePasses; pass++)
            {
                watch.Restart();
                oldText = reflective.SerializeData(oldLevel);
                watch.Stop();
                oldWriteMs = Math.Min(oldWriteMs, watch.Elapsed.TotalMilliseconds);
            }

            var newWriteMs = double.MaxValue;
            string newText = null;
            for (var pass = 0; pass < Passes; pass++)
            {
                watch.Restart();
                newText = generated.SerializeData(oldLevel);
                watch.Stop();
                newWriteMs = Math.Min(newWriteMs, watch.Elapsed.TotalMilliseconds);
            }

            TestContext.WriteLine(
                $"[{name}] read {oldMs:0} -> {newMs:0} ms ({oldMs / newMs:0.0}x) | " +
                $"write {oldWriteMs:0} -> {newWriteMs:0} ms ({oldWriteMs / newWriteMs:0.0}x)");

            Assert.AreEqual(oldText, newText, $"[{name}] the two writers disagree byte for byte");
            Assert.IsTrue(oldLevel.Equals(newLevel), $"[{name}] the two readers disagree");
        }

        private static long Collected()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            return GC.GetTotalMemory(true);
        }
    }
}
