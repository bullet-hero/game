using System.Collections.Generic;
using System.IO;
using System.Linq;
using BH.Core.Utils;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Game.Tests
{
    // The corpus lives outside Assets/ and out of git, beside the project. A level is staged under its
    // folder NAME before playing (ResourceManager resolves LevelPath by it). Docs/Bots/README.md section 5

    /// <summary>
    /// Discovery and staging of the levels the bot is expected to clear.
    /// </summary>
    public static class BotCorpus
    {
        /// <summary> Prefix the staged copy carries, so a crashed run leaves something identifiable
        /// behind rather than something that looks like the player's own level. </summary>
        public const string StagePrefix = "__bot_";

        /// <summary> Points the corpus somewhere else entirely - a shared drive, a folder beside the
        /// game's own saves. </summary>
        public const string CorpusVariable = "BH_BOT_CORPUS";

        /// <summary> Default location, beside the project rather than inside it: git-ignored, and
        /// invisible to Unity, so no importer ever looks at a level's song. </summary>
        private const string DefaultFolder = "TestLevels/BotCorpus";

        /// <summary> Levels are dropped in here - one folder per level, exactly as the game writes
        /// them into the save folder. </summary>
        public static DirectoryInfo Root
        {
            get
            {
                var overridden = System.Environment.GetEnvironmentVariable(CorpusVariable);
                if (!string.IsNullOrWhiteSpace(overridden)) return new DirectoryInfo(overridden);

                var project = Directory.GetParent(Application.dataPath);
                return new DirectoryInfo(Path.Combine(project!.FullName, DefaultFolder));
            }
        }

        // An empty source is a non-runnable (red) test, so an empty corpus gets a passing sentinel case.

        // `.Returns(null)` on every case is not decoration: a [UnityTest] returns an IEnumerator, and
        // NUnit refuses a non-void method whose case declares no expected result ("Method has non-void
        // return value, but no result is expected"). The coroutine is the test, not its answer.

        // The seed is the second axis, not a repeat count: it moves only the bot's wander phase and the
        // level's own randomness. Docs/Bots/README.md section 5

        // Two seeds, not eight to ten: the corpus levels author almost no random values. Add seeds back
        // for a specific question. Docs/Bots/README.md section 5 ("The noise floor")

        /// <summary> The seeds every level is played at. Any values; they only have to be fixed. </summary>
        public static readonly int[] Seeds =
        {
            1234, 8675309,
        };

        // The bot is the third axis and all three run. The third entry is a launch, not a BotKind: the reflex
        // bot's profile is read off the launch. A warm case also bakes (budget several times a reflex one).
        // Docs/Bots/README.md section 5

        /// <summary> The bots every level is played by. </summary>
        public static readonly BotCorpusBot[] Bots =
        {
            new(BotKind.Reflex, LaunchSource.Menu, "Reflex"),
            new(BotKind.Reflex, LaunchSource.MenuBackground, "ReflexNoPredict"),
            new(BotKind.Warm, LaunchSource.Menu, "Warm"),
        };

        /// <summary> One case per level folder and seed, or a single sentinel while the corpus is
        /// empty. For anything that plays the level; see <see cref="Levels"/> for anything that only
        /// opens it. </summary>
        public static IEnumerable<TestCaseData> Cases()
        {
            var levels = Folders();

            if (levels.Length == 0)
            {
                yield return new TestCaseData(BotCorpusCase.Empty, Seeds[0], Bots[0])
                    .SetName("(corpus is empty)").Returns(null);
                yield break;
            }

            foreach (var level in levels)
            foreach (var seed in Seeds)
            foreach (var bot in Bots)
                yield return new TestCaseData(new BotCorpusCase(level.Name, level.FullName), seed, bot)
                    .SetName(Bots.Length == 1
                        ? $"{level.Name}@{seed}"
                        : $"{level.Name}@{seed}/{bot.Name}")
                    .Returns(null);
        }

        // The seed reaches nothing on the loading path, so the seedless source stays separate: a case NAME
        // is what a filter selects on.

        /// <summary> One case per level folder, without a seed. </summary>
        public static IEnumerable<TestCaseData> Levels()
        {
            var levels = Folders();

            if (levels.Length == 0)
            {
                yield return new TestCaseData(BotCorpusCase.Empty)
                    .SetName("(corpus is empty)").Returns(null);
                yield break;
            }

            foreach (var level in levels)
                yield return new TestCaseData(new BotCorpusCase(level.Name, level.FullName))
                    .SetName(level.Name).Returns(null);
        }

        /// <summary> The corpus' level folders, in a stable order. </summary>
        private static DirectoryInfo[] Folders()
        {
            var root = Root;
            return root.Exists
                ? root.GetDirectories()
                    .Where(IsLevel)
                    .OrderBy(directory => directory.Name, System.StringComparer.Ordinal)
                    .ToArray()
                : System.Array.Empty<DirectoryInfo>();
        }

        /// <summary> A folder is a level when it holds a level document, whatever format or protection
        /// it is in - the same question FileLoaderService asks. </summary>
        private static bool IsLevel(DirectoryInfo directory)
            => directory.EnumerateFiles(FileNames.LevelFileBaseName + ".*").Any();

        /// <summary> Copies one case into the save folder and returns where it landed. </summary>
        public static DirectoryInfo Stage(in BotCorpusCase level)
        {
            var destination = StagedDirectory(level);
            if (destination.Exists) destination.Delete(true);
            CopyTree(new DirectoryInfo(level.SourcePath), destination);
            destination.Refresh();
            return destination;
        }

        /// <summary> Removes the staged copy. Safe to call when nothing was staged. </summary>
        public static void Unstage(in BotCorpusCase level)
        {
            var destination = StagedDirectory(level);
            if (destination.Exists) destination.Delete(true);
        }

        public static DirectoryInfo StagedDirectory(in BotCorpusCase level)
            => new(Path.Combine(
                PathUtils.GetPath(BasePathType.PersistentData, FileNames.LevelDirectory),
                StagePrefix + level.Name));

        private static void CopyTree(DirectoryInfo from, DirectoryInfo to)
        {
            to.Create();
            foreach (var file in from.GetFiles())
                file.CopyTo(Path.Combine(to.FullName, file.Name), true);
            foreach (var child in from.GetDirectories())
                CopyTree(child, new DirectoryInfo(Path.Combine(to.FullName, child.Name)));
        }
    }

    /// <summary>
    /// One level the bot is expected to clear, as it is named in the corpus.
    /// </summary>
    public readonly struct BotCorpusCase
    {
        public readonly string Name;
        public readonly string SourcePath;

        public BotCorpusCase(string name, string sourcePath)
        {
            Name = name;
            SourcePath = sourcePath;
        }

        /// <summary> The sentinel handed out while the corpus holds no levels. </summary>
        public static BotCorpusCase Empty => default;

        public bool IsEmpty => string.IsNullOrEmpty(Name);

        public override string ToString() => IsEmpty ? "(empty)" : Name;
    }

    // The kind alone does not say how the bot is configured (the profile comes from the launch), so the
    // NAME is carried, not derived: it is what a filter selects on.

    /// <summary> One entry of the corpus' bot axis: which bot plays, and under which launch. </summary>
    public readonly struct BotCorpusBot
    {
        public readonly BotKind Kind;
        public readonly LaunchSource Launch;
        public readonly string Name;

        public BotCorpusBot(BotKind kind, LaunchSource launch, string name)
        {
            Kind = kind;
            Launch = launch;
            Name = name;
        }

        public override string ToString() => Name;
    }
}