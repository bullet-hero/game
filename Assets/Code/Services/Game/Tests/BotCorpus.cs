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

        // THE SEED IS THE SECOND AXIS, AND IT IS NOT A REPEAT COUNT. A corpus run is deterministic by
        // construction - that is what made it a measurement at all - so running one case three times
        // measures the harness, not the bot. What the seed actually moves is the bot's OWN drift: the
        // wander heading is hashed from it (ReflexMath.WanderDirection), so a different seed is a
        // different phase of the one input the bot has that nothing in the level determines.
        //
        // A bot that clears a level at one drift phase and not at another cleared it by luck, and this
        // is the cheapest question that tells the two apart. It costs exactly what it says: the corpus
        // is as long as its levels times this many seeds times the bots.

        // TWO, AND THE REASON IS WHAT THE SEED ACTUALLY REACHES IN THESE LEVELS. README.md §5 asks for
        // eight to ten before a tuning pass, and that figure was arrived at treating the seed as the
        // corpus' one source of variation. It is not: a seed feeds the level's OWN randomness
        // (RandomMinMax and friends, hashed per keyframe) and the bot's wander phase, and the corpus
        // levels author almost no random values at all - so nearly everything a seed moves here is the
        // drift, which is one input among the many the level determines. More phases of it is a
        // shallower question than more LEVELS, and it is the expensive one: every seed multiplies the
        // whole corpus, and 45 cases already cost 2 h 41 min.
        //
        // WHAT TWO STILL BUYS is the thing one seed cannot answer - whether a level was cleared at one
        // drift phase by luck - which is the whole reason the axis exists. What it does NOT buy is a
        // hit count precise enough to tune on: the floor stays 1-3 per level and a conclusion still has
        // to come from a MECHANISM in the trace. Add seeds back for a specific question, not as a
        // standing tax on every run.

        /// <summary> The seeds every level is played at. Any values; they only have to be fixed. </summary>
        public static readonly int[] Seeds =
        {
            1234, 8675309,
        };

        // THE BOT IS THE THIRD AXIS, AND ALL THREE RUN. The harness was never reflex-specific - a
        // case is a level, a seed and a bot, and the pass criterion is one hit - and all of them are
        // judged against the same bar even though only one of them promises to clear it.
        //
        // THE THIRD ENTRY IS NOT A THIRD BotKind, AND THAT DISTINCTION IS THE POINT. There are two
        // bots and there will not be a third; what varies here is which PROFILE the reflex bot
        // resolves its tunables from, and a profile is read off the launch (ReflexBotDriver
        // .ProfileFor) rather than off the kind. So the axis carries a LAUNCH beside the kind, and
        // "Reflex without prediction" is the ordinary reflex bot under the launch the menu's arena
        // makes: RingSlots forced to 1, i.e. the live frame and no future at all.
        //
        // WHY THAT DESERVES A CASE OF ITS OWN. It is what the menu's background actually plays, on
        // every session, by default - and until now nothing measured it, because the arena's own
        // content is emitted a frame at a time and cannot be replayed. Running it against the corpus
        // does not reproduce the arena, but it does answer the one question the arena raises: how
        // much of this bot's play is the lookahead. Nothing else in the run differs - LaunchSource
        // .MenuBackground reaches only the profile, the pause/result buttons and whether statistics
        // are recorded, and a test records none.
        //
        // WHAT IT COSTS IS WORTH SAYING OUT LOUD. A corpus run is `5_extreme` and CANNOT BE
        // INTERRUPTED once started; a warm case additionally BAKES, which is two more passes over
        // the whole level (one to sweep it, one to verify the route) before a single frame of it is
        // played. Budget a warm case at several times a reflex one, and read Docs/Bots/README.md
        // section 5 on the noise floor before concluding anything from a count that moved.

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

        // THE SEED IS THE BOT'S AXIS AND NOBODY ELSE'S. A test that only opens a level and measures
        // how long that took would be three identical measurements over it, since the seed reaches
        // nothing on the loading path - it is resolved at playback. So the seedless source stays, and
        // the two are separate rather than one source with an ignored argument: a case's NAME is what
        // a filter selects on, and `volcano@1234` naming a load-time measurement would be a lie.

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

    // A KIND AND A LAUNCH, BECAUSE THE KIND ALONE DOES NOT SAY HOW THE BOT IS CONFIGURED. The reflex
    // bot reads its tunables from a ReflexProfile, and the profile is resolved from the launch - so
    // two cases can name the same BotKind and play very differently. The NAME is carried rather than
    // derived: it is what the test case is called, and a filter selects on it.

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