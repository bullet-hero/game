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
    // WHERE A HEAVY LEVEL'S LOAD TIME ACTUALLY GOES, measured on the real corpus rather than on a
    // generated stand-in - Docs/issues/LOADING_VOLCANO_HANDOFF.md asks for exactly this before
    // anything on that path is changed, because two prior hypotheses about it were falsified by
    // measurement and one of the two existing numbers contradicts the other (§6.1 there).
    //
    // It reads the same bytes the loader reads and calls the same three passes it calls, one at a
    // time, so the answer is per-stage rather than a single wall-clock figure. It asserts almost
    // nothing on purpose: a budget here would be a benchmark assertion on machines that vary, and
    // what is wanted is the breakdown.
    //
    // The corpus is BotCorpusTests' own (TestLevels/BotCorpus, or $BH_BOT_CORPUS), which is not in
    // git - an absent corpus makes this pass with a line saying so, the same way BotCorpusTests
    // handles it.

    [TestFixture]
    public class CorpusLoadCostTests
    {
        private const string CorpusVariable = "BH_BOT_CORPUS";
        private const string DefaultFolder = "TestLevels/BotCorpus";

        /// <summary> Deserialization passes per level; the fastest one is what is reported. </summary>
        private const int Passes = 3;

        // ONE PASS FOR THE PATH NOBODY IS OPTIMISING. The min-of-several above is what keeps a
        // reading of the CURRENT reader honest, and it is worth its cost there. The reflective
        // reader is the frozen baseline that reading is compared against: it is six times slower,
        // nothing is going to move it, and three passes of it were two thirds of this whole
        // fixture's runtime. A ratio drawn against one reading of a number that does not move
        // still says "six times" rather than "once".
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

            // MIN OF SEVERAL PASSES, NOT ONE, and not a mean either. Run to run this machine spreads
            // the same build by twenty per cent and more, which is wide enough to swallow a real
            // optimisation whole - two changes to this very path were already sized from single
            // readings and both turned out to be worth nothing. The minimum is the pass that was
            // interrupted least, which is the only one of the three that is about the code.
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

            // EXPANSION IS A STAGE OF A LOAD NOW, so it is timed like the two below it or this
            // fixture stops answering the question it exists for. A placement's copies are not in
            // the file any more - what the parse no longer reads, this rebuilds, and the trade is
            // only worth knowing as a pair. It runs before the analyzers for the same reason
            // LevelLoaderService runs it there: they have to sweep the level that will play.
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

        // THE NUMBER THE BINARY FORMAT WAS BUILT FOR, on the levels it was built for. Everything
        // above measures the JSON path this project has always had; this measures the same levels
        // through the generated codec, on the same three-pass minimum, so the two figures are
        // comparable to each other rather than to a benchmark somewhere else.
        //
        // It asserts nothing, deliberately, exactly like the pass above: a ratio worth reporting on
        // this machine is not a budget worth failing a build on. The claim it exists to support is
        // in the round trip beside it - what this adds is the size of the prize.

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

            // THE LEVEL IS THE LAST TIMED READ'S OWN RESULT, not a fourth deserialization of the
            // same bytes standing beside three timed ones. The graph is identical either way and
            // the pass that produced it is one of the three being reported, so the free reading is
            // the one that was thrown away.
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

        // THE ONE THAT MATTERS MOST, and it is a byte comparison rather than a round trip. A
        // generated reader that writes and reads its own mistakes agrees with itself perfectly -
        // that is exactly how a change on this path once passed 4494 tests and shipped a game that
        // could not open a level. So the corpus is re-serialized through BOTH paths, the reflective
        // one that wrote every level on disk and the generated one, and the bytes must be equal.
        //
        // It also reports what the generated reader is worth on the format an AUTHOR opens, which
        // .blob does not answer: an author editing volcano still opens the .json.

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
