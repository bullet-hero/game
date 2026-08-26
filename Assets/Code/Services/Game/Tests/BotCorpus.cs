using System.Collections.Generic;
using System.IO;
using System.Linq;
using BH.Core.Utils;
using BH.SDK.Models;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Game.Tests
{
    // WHERE THE CORPUS LIVES, AND THE TWO REASONS IT IS NOT WHERE THE TESTS ARE.
    //
    // OUTSIDE `Assets/`, AND OUT OF GIT. A case is a whole level - a song, images, a level document -
    // and a regression suite that grows by one every time the bot loses would put tens of megabytes
    // of binary content into the history of a repository that holds none. So the folder is the
    // author's, sitting beside the project rather than inside it, exactly like the Afterbeat corpus
    // (`ABCorpusTests.CorpusVariable`) and for the same reason. The TESTS are in git; the levels are
    // not, and an absent corpus is a pass that says what it did not find.
    //
    // STAGED BEFORE IT CAN PLAY. A level's own files are addressed by the NAME of the folder it sits
    // in, never by the path it was loaded from: ResourceUtils.CreateContext keeps
    // `levelDirectory.Name` and ResourceManager resolves every ResourceUriType.LevelPath against
    // <persistentDataPath>/levels/<that name>/<uri>. A level read in place would load its level.json
    // and then silently fail to find its own music and images - which is not the level anyone asked
    // to have regression tested. Teaching ResourceContext a full path is the real fix and is a Core
    // API change worth doing on its own terms rather than as a side effect of a test.

    /// <summary>
    /// Discovery and staging of the levels the bot is expected to clear.
    /// </summary>
    public static class BotCorpus
    {
        /// <summary> Prefix the staged copy carries, so a crashed run leaves something identifiable
        /// behind rather than something that looks like the player's own level. </summary>
        public const string StagePrefix = "__bot_";

        /// <summary> Points the corpus somewhere else entirely - a shared drive, a folder beside the
        /// game's own saves. Same mechanism the Afterbeat corpus uses. </summary>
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

        // A source that yields nothing is reported by NUnit as a NON-RUNNABLE test, i.e. a red suite
        // for a corpus that is legitimately still empty. ABCorpusTests answered that by dropping the
        // source entirely and looping inside one test; here the per-level granularity is the whole
        // point - a level that failed in the wild should become a NAMED case - so the empty corpus
        // gets a sentinel case instead, which passes and says what it did not find.

        // `.Returns(null)` on every case is not decoration: a [UnityTest] returns an IEnumerator, and
        // NUnit refuses a non-void method whose case declares no expected result ("Method has non-void
        // return value, but no result is expected"). The coroutine is the test, not its answer.

        /// <summary> One case per level folder, or a single sentinel while the corpus is empty. </summary>
        public static IEnumerable<TestCaseData> Cases()
        {
            var root = Root;
            var levels = root.Exists
                ? root.GetDirectories()
                    .Where(IsLevel)
                    .OrderBy(directory => directory.Name, System.StringComparer.Ordinal)
                    .ToArray()
                : System.Array.Empty<DirectoryInfo>();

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
}
