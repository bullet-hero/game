using System;
using System.Diagnostics;
using System.IO;
using BH.SDK.Models;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Validations;
using BH.SDK.Validations.Graph;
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
                $"rules {ruleMs:0} ms ({ruleIssues.Count} issues) | " +
                $"graph {graphMs:0} ms ({graphIssues.Count} issues) | " +
                $"total {deserializeMs + ruleMs + graphMs:0} ms | resident {resident / 1024d / 1024d:0.0} MB");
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
