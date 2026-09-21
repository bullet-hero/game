using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Utils;
using BH.SDK.Validations;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // THE ACCEPTANCE TEST FOR EVERY CHANGE TO THE RULE WALK, written before any such change exists:
    // the standard the serialization generators were held to is "the output must not change", and
    // nothing in this project could state what the validation output IS.
    //
    // Two things about it are decisions rather than mechanics:
    //
    // - THE CORPUS IS MUTATED BEFORE IT IS ANALYZED. Measured 2026-09-03: all three corpus levels
    //   report ZERO findings, so an unmutated baseline pins nothing at all - not the order, not the
    //   traces, not even that the walk reached anything. The mutation breaks a rule on EVERY object
    //   and on the first key of every non-empty track, which turns a real 19 341-object level into
    //   an ordered report covering its whole tree. It never breaks a COLLECTION rule: a failing one
    //   suppresses the descent into that collection (RuleAnalyzer's hasInvalidRule), which would
    //   shrink the very coverage this is built for.
    // - THE BASELINE IS A COUNT PLUS A DIGEST, not the text. Volcano mutated this way reports on the
    //   order of a hundred thousand findings, and megabytes of generated fixture in git is how a
    //   baseline stops being read. The first lines are kept verbatim so a mismatch can be read
    //   rather than merely observed.
    //
    // The baselines live OUTSIDE Assets/ (Docs/validation-baselines/) on purpose: they are test
    // data rather than content, and importing them would give each one a .meta file and a TextAsset
    // nothing references.

    [TestFixture]
    public class ValidationParityTests
    {
        private const string CorpusVariable = "BH_BOT_CORPUS";
        private const string DefaultFolder = "TestLevels/BotCorpus";
        private const string BaselineFolder = "Docs/validation-baselines";

        /// <summary> How much of the report a baseline keeps verbatim, so a mismatch can be read. </summary>
        private const int KeptLines = 200;

        private static DirectoryInfo ProjectRoot => Directory.GetParent(Application.dataPath);

        private static DirectoryInfo CorpusRoot
        {
            get
            {
                var overridden = Environment.GetEnvironmentVariable(CorpusVariable);
                if (!string.IsNullOrWhiteSpace(overridden)) return new DirectoryInfo(overridden);
                return new DirectoryInfo(Path.Combine(ProjectRoot.FullName, DefaultFolder));
            }
        }

        // READ AND MUTATED ONCE FOR THE WHOLE FIXTURE. Both tests below analyze exactly the same
        // levels, the mutation is a fixed rewrite rather than anything drawn, and an analysis reads
        // its level without writing to it - so parsing the corpus a second time bought nothing and
        // cost more than either test's own work. What is shared is deliberately the MUTATED graph
        // and not a serializer or an analyzer: those hold per-call caches and pools, and one test
        // warming another one's is exactly the kind of shared state that makes a run order matter.
        private readonly List<(string Name, Level Level)> _corpus = new();
        private bool _corpusRootExists;

        [OneTimeSetUp]
        public void ReadCorpus()
        {
            var root = CorpusRoot;
            _corpusRootExists = root.Exists;
            if (!_corpusRootExists) return;

            var serializer = new SerializationService();

            foreach (var directory in root.GetDirectories())
            {
                var file = new FileInfo(Path.Combine(directory.FullName, "level.json"));
                if (!file.Exists) continue;

                var level = serializer.DeserializeEnvelope<Level>(
                    File.ReadAllBytes(file.FullName), SerializationType.Json);

                // EXPANDED BEFORE IT IS MUTATED, because validation never meets a level that is
                // not. A placement's copies are rebuilt on read (LevelLoaderService does this
                // between the deserializer and the analyzers, and for this reason), so analyzing
                // the bytes alone would measure a level three quarters of which is not there -
                // and the baseline would lock that in.
                PrefabVirtualizationUtils.Expand(level);

                Mutate(level);
                _corpus.Add((directory.Name, level));
            }
        }

        /// <summary> A mutated volcano is tens of megabytes of live graph; it has no business
        /// outliving the fixture that reads it. </summary>
        [OneTimeTearDown]
        public void DropCorpus() => _corpus.Clear();

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Extreme)]
        public void Analyze_OfEveryMutatedCorpusLevel_MatchesItsBaseline()
        {
            if (!_corpusRootExists)
            {
                TestContext.WriteLine("No corpus at " + CorpusRoot.FullName + " - nothing to compare.");
                return;
            }

            var analyzer = new RuleAnalyzer();
            var settings = new RuleAnalyzerSettings();
            var written = new List<string>();
            var compared = 0;

            foreach (var (name, level) in _corpus)
            {
                var issues = analyzer.Analyze(level, settings);
                var report = Canonical(issues);

                if (Compare(name, report, out var note)) compared++;
                else written.Add(note);
            }

            TestContext.WriteLine("compared " + compared + " level(s)");
            if (written.Count > 0)
            {
                Assert.Inconclusive("baselines written, review and commit them:\n"
                                    + string.Join("\n", written));
            }

            Assert.Greater(compared, 0, "the corpus holds no readable level.json");
        }

        // THE OTHER HALF OF THE ACCEPTANCE, and the one that survives the baseline files being
        // regenerated. Those were written by the reflective walk before a generated one existed, so
        // them still matching IS the proof - but only as long as nobody regenerates them for an
        // unrelated reason. This asks the same question without git history: the same level, the
        // same settings, both walks, compared as text.
        //
        // useGeneratedWalk is what makes it expressible, and it is the same shape and the same
        // reason as SerializationSettings.useGeneratedCodecs.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Extreme)]
        public void Analyze_OfEveryMutatedCorpusLevel_AgreesBetweenBothWalks()
        {
            if (!_corpusRootExists)
            {
                TestContext.WriteLine("No corpus at " + CorpusRoot.FullName + " - nothing to compare.");
                return;
            }

            var analyzer = new RuleAnalyzer();
            var generated = new RuleAnalyzerSettings { useGeneratedWalk = true };
            var reflective = new RuleAnalyzerSettings { useGeneratedWalk = false };
            var compared = 0;

            foreach (var (name, level) in _corpus)
            {
                var fromGenerated = Canonical(analyzer.Analyze(level, generated));
                var fromReflection = Canonical(analyzer.Analyze(level, reflective));

                Assert.That(fromGenerated, Is.EqualTo(fromReflection),
                    "[" + name + "] the two walks disagree");

                TestContext.WriteLine("[" + name + "] both walks agree, digest "
                                      + Fnv1A64(fromGenerated).ToString("x16"));
                compared++;
            }

            Assert.Greater(compared, 0, "the corpus holds no readable level.json");
        }

        // WHAT THE MUTATION MAY AND MAY NOT BREAK. Every rule reached here sits on a LEAF - a string
        // or an int - so a failure suppresses no descent and the walk still reaches everything below
        // it. Breaking a collection rule instead (a duplicate keyframe, an over-long list) sets
        // hasInvalidRule on the property holding the collection, and the walk then skips the whole
        // subtree under it, which is the opposite of what a coverage oracle wants.

        private static void Mutate(Level level)
        {
            var overLong = new string('x', ValueRules.MaxEditorName + 1);

            MutateScope(level.Game.Objects, overLong, FrameRules.NoFrame);

            foreach (var prefab in level.Resources.Prefabs.Values)
            {
                if (prefab == null) continue;
                MutateScope(prefab.Objects, overLong, FrameRules.NoFrame);
            }
        }

        private static void MutateScope(Dictionary<ObjectId, RectObject> objects, string name, int frame)
        {
            if (objects == null) return;

            foreach (var obj in objects.Values)
            {
                if (obj == null) continue;

                obj.Name = name; // RuleStringMax
                obj.Layer = ValueRules.MaxLayer + 1; // RuleInRange

                // RuleLevelFrame on the first key of each track. One key rather than all of them:
                // every key would multiply the report by the level's whole keyframe count, and the
                // first one already proves the walk entered that list at index 0 with the right path.
                //
                // BELOW the timeline, not past its end: the rule bounds a frame on the left only,
                // since a level's end is a number the author drags and content parked beyond it is
                // legal. A frame of NoFrame is the one an authored level can never hold.
                BreakFirst(obj.Positions, frame);
                BreakFirst(obj.Rotations, frame);
                BreakFirst(obj.Scales, frame);
                BreakFirst(obj.Sizes, frame);
                BreakFirst(obj.AnchorsMin, frame);
                BreakFirst(obj.AnchorsMax, frame);
                BreakFirst(obj.Pivots, frame);
            }
        }

        /// <summary> Pushes one key off the timeline's left edge. The value is below every legal
        /// frame, so it stays unique inside its track and RuleCollectionUnique keeps passing. </summary>
        private static void BreakFirst<T>(List<T> track, int frame)
            where T : BH.SDK.Models.Keyframes.Keyframe
        {
            if (track == null || track.Count == 0) return;
            if (track[0] == null) return;
            track[0].Frame = frame;
        }

        /// <summary> One line per finding, in the order the analyzer returned them. </summary>
        private static string Canonical(List<RuleIssue> issues)
        {
            var builder = new StringBuilder(issues.Count * 64);
            foreach (var issue in issues)
            {
                builder.Append(issue.Rule.RuleNameKey).Append('\t')
                    .Append(issue.Rule.Group).Append('\t')
                    .Append(issue.GetPath()).Append('\n');
            }

            return builder.ToString();
        }

        /// <summary> True when a baseline existed and matched; false when one had to be written. </summary>
        private static bool Compare(string name, string report, out string note)
        {
            var folder = new DirectoryInfo(Path.Combine(ProjectRoot.FullName, BaselineFolder));
            var file = new FileInfo(Path.Combine(folder.FullName, name + ".txt"));

            var count = 0;
            foreach (var symbol in report)
            {
                if (symbol == '\n') count++;
            }

            var digest = Fnv1A64(report);
            var body = Format(name, count, digest, report);

            if (!file.Exists)
            {
                folder.Create();
                File.WriteAllText(file.FullName, body);
                note = file.FullName;
                return false;
            }

            var expected = File.ReadAllText(file.FullName);
            if (expected == body)
            {
                TestContext.WriteLine("[" + name + "] " + count + " findings, digest "
                                      + digest.ToString("x16") + " - matches baseline");
                note = null;
                return true;
            }

            var actual = new FileInfo(file.FullName + ".actual");
            File.WriteAllText(actual.FullName, body);

            note = null;
            Assert.Fail("[" + name + "] validation output changed.\n"
                        + "expected: " + Head(expected) + "\n"
                        + "actual:   " + Head(body) + "\n"
                        + "full actual written to " + actual.FullName);
            return true;
        }

        /// <summary> The count and digest lines of a baseline body, for a one-line mismatch report. </summary>
        private static string Head(string body)
        {
            var lines = body.Split('\n');
            return lines.Length >= 4 ? lines[2] + ", " + lines[3] : body;
        }

        private static string Format(string name, int count, ulong digest, string report)
        {
            var builder = new StringBuilder();
            builder.Append("# validation baseline: ").Append(name).Append('\n');
            builder.Append("# delete this file and re-run ")
                .Append("BH.Core.Tests.ValidationParityTests to regenerate\n");
            builder.Append("count ").Append(count).Append('\n');
            builder.Append("digest ").Append(digest.ToString("x16")).Append('\n');
            builder.Append("--- first ").Append(KeptLines).Append(" lines ---\n");

            var kept = 0;
            var start = 0;
            while (kept < KeptLines && start < report.Length)
            {
                var end = report.IndexOf('\n', start);
                if (end < 0) break;

                builder.Append(report, start, end - start + 1);
                start = end + 1;
                kept++;
            }

            return builder.ToString();
        }

        /// <summary> FNV-1a over the report's UTF-16 code units. Not a cryptographic digest - what
        /// is being detected is a change, and the change is never adversarial. </summary>
        private static ulong Fnv1A64(string text)
        {
            const ulong offset = 14695981039346656037;
            const ulong prime = 1099511628211;

            var hash = offset;
            foreach (var symbol in text)
            {
                hash ^= (byte)(symbol & 0xFF);
                hash *= prime;
                hash ^= (byte)(symbol >> 8);
                hash *= prime;
            }

            return hash;
        }
    }
}