using System.Collections;
using System.IO;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.Statistics;
using BH.SDK.Serialization;
using BH.SDK.Versions;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Services.Root.Tests
{
    // THESE WRITE THE REAL FILES, because the three funnels they pin write fixed paths - settings.json
    // and stats/statistics.json under persistentDataPath - and a seam that redirected them would be a
    // seam nothing else uses. So every file a case touches is read into memory first and put back
    // byte for byte afterwards, whatever the case did; a missing file is restored as missing.
    //
    // [UnityTest] for StatisticsStorePrefetchTests' reason: a blocking wait on the main thread
    // deadlocks the editor, and AsyncDisciplineTests bans it outright.

    /// <summary> SuppressGameSaves: newer saves survive every save path byte for byte, Overwrite
    /// replaces exactly the two files it names, and turning the mode off discards what was played. </summary>
    public class SuppressGameSavesTests
    {
        private static readonly int Newer = ModelGenerations.Current + 1;

        private readonly SerializationService _serialization = new();

        private string _settingsPath;
        private string _globalPath;
        private byte[] _settingsBackup;
        private byte[] _globalBackup;
        private LevelId _level;

        private FileLoaderService _loader;
        private GameSavesService _saves;
        private StatisticsStore _store;
        private StatisticsService _statistics;
        private GameSavesFlow _flow;

        [SetUp]
        public void SetUp()
        {
            _settingsPath = PathUtils.GetPath(BasePathType.PersistentData, FileNames.SettingsFileName);
            _globalPath = PathUtils.GetPath(BasePathType.PersistentData, PathUtils.GetStatisticsFilePath());
            _settingsBackup = File.Exists(_settingsPath) ? File.ReadAllBytes(_settingsPath) : null;
            _globalBackup = File.Exists(_globalPath) ? File.ReadAllBytes(_globalPath) : null;
            _level = LevelId.NewId();

            _loader = new FileLoaderService(_serialization);
            _saves = new GameSavesService(_loader);
            _store = new StatisticsStore(_loader);
            _statistics = new StatisticsService(_store, null, null, null);
            _flow = new GameSavesFlow(_saves, _statistics, _loader, new GameData(), null);
        }

        [TearDown]
        public void TearDown()
        {
            Restore(_settingsPath, _settingsBackup);
            Restore(_globalPath, _globalBackup);

            var level = PathUtils.GetLevelStatisticsFile(_level);
            if (level.Exists) level.Delete();

            _saves.Dispose();
            _statistics.Dispose();
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator NewerSaves_AreByteIdenticalAfterEverySavePathHasRun()
            => NewerSavesSurvive().ToCoroutine();

        private async UniTask NewerSavesSurvive()
        {
            var settings = WriteNewer(_settingsPath, new UserSettings());
            var global = WriteNewer(_globalPath, new GameStatistics());

            // The boot's half: a newer settings.json is refused rather than read as defaults, and a
            // newer global file is noticed rather than replaced.
            var refused = false;
            try { await _loader.Load<UserSettings>(BasePathType.PersistentData, FileNames.SettingsFileName); }
            catch (NewerGenerationException) { refused = true; }
            Assert.IsTrue(refused, "a newer settings.json has to be refused, not degraded");

            await _statistics.LoadAsync();
            Assert.IsTrue(_statistics.GlobalNewerOnDisk);
            _saves.Add(GameSavesSuppression.NewerFiles);

            // Every save path the session has: a setting changed, a level submitted, the quit flush.
            await _loader.Save(BasePathType.PersistentData, FileNames.SettingsFileName, new UserSettings());
            _statistics.SubmitLevelSession(_level, null, null);
            await _store.FlushAsync();
            _store.FlushBlocking();

            CollectionAssert.AreEqual(settings, File.ReadAllBytes(_settingsPath), "settings.json was written over");
            CollectionAssert.AreEqual(global, File.ReadAllBytes(_globalPath), "the global statistics were written over");
            Assert.IsFalse(PathUtils.GetLevelStatisticsFile(_level).Exists, "a level's statistics were written");
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Overwrite_WritesDefaultsToBoth_LeavesANewerLevelFileAlone_AndLiftsTheMode()
            => OverwriteWritesDefaults().ToCoroutine();

        private async UniTask OverwriteWritesDefaults()
        {
            WriteNewer(_settingsPath, new UserSettings());
            WriteNewer(_globalPath, new GameStatistics());
            var level = WriteNewer(PathUtils.GetPath(BasePathType.PersistentData,
                PathUtils.GetLevelStatisticsFilePath(_level)), new LevelStatistics(_level));

            await _statistics.LoadAsync();
            _saves.Add(GameSavesSuppression.NewerFiles);

            await _flow.OverwriteAsync();

            Assert.IsFalse(_saves.Suppressed, "Overwrite lifts the mode");
            Assert.IsFalse(_statistics.GlobalNewerOnDisk);
            Assert.IsNotNull(await _loader.Load<UserSettings>(BasePathType.PersistentData, FileNames.SettingsFileName),
                "settings.json is readable defaults now");
            Assert.IsNotNull(await _loader.Load<GameStatistics>(BasePathType.PersistentData,
                PathUtils.GetStatisticsFilePath()), "the global statistics are readable defaults now");
            CollectionAssert.AreEqual(level, File.ReadAllBytes(PathUtils.GetLevelStatisticsFile(_level).FullName),
                "a newer per-level file is not Overwrite's to touch");
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator TheFunnels_WriteNothingWhileSuppressed_AndWriteAgainAfterwards()
            => FunnelsFollowTheMode().ToCoroutine();

        private async UniTask FunnelsFollowTheMode()
        {
            await _statistics.LoadAsync();
            await _flow.SetManualAsync(true);

            var before = File.Exists(_settingsPath) ? File.ReadAllBytes(_settingsPath) : null;
            await _loader.Save(BasePathType.PersistentData, FileNames.SettingsFileName, new UserSettings());
            _statistics.SubmitLevelSession(_level, null, null);
            await _store.FlushAsync();

            CollectionAssert.AreEqual(before, File.Exists(_settingsPath) ? File.ReadAllBytes(_settingsPath) : null,
                "settings.json was written while suppressed");
            Assert.IsFalse(PathUtils.GetLevelStatisticsFile(_level).Exists, "statistics were written while suppressed");

            Assert.IsFalse(await _flow.SetManualAsync(false));

            _statistics.SubmitLevelSession(_level, null, null);
            await _store.FlushAsync();
            Assert.IsTrue(PathUtils.GetLevelStatisticsFile(_level).Exists, "the store writes again once the mode is off");
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator TurningTheModeOff_DiscardsWhatWasPlayedWhileItWasOn()
            => TurningOffDiscards().ToCoroutine();

        private async UniTask TurningOffDiscards()
        {
            await _statistics.LoadAsync();
            var launches = _statistics.Global.Profile.AppLaunches;
            await _flow.SetManualAsync(true);

            _statistics.SubmitLevelSession(_level, null, null);
            Assert.IsTrue(_store.TryGet(_level, out _), "the fixture needs something played anonymously");

            await _flow.SetManualAsync(false);
            await _store.FlushAsync();

            Assert.IsFalse(_store.TryGet(_level, out _), "the anonymous level stayed in memory");
            Assert.IsFalse(PathUtils.GetLevelStatisticsFile(_level).Exists, "the anonymous level reached the disk");
            Assert.AreEqual(launches - 1, _statistics.Global.Profile.AppLaunches,
                "the launch counted while suppressed was not thrown away with the rest");
        }

        /// <summary> Writes a value as this build would, then makes its outermost envelope claim a newer
        /// generation. Answers the bytes on disk. </summary>
        private byte[] WriteNewer<T>(string path, T value)
        {
            var text = _serialization.SerializeData(value);

            // The DOMAIN's own generation, not ModelGenerations.Current: one global counter means a
            // domain that has not moved sits below Current the moment any other one bumps.
            var own = VersionedTypeRegistry.GetLatestAttribute(VersionedTypeRegistry.GetDomain(typeof(T))).Generation;
            var current = "{\"" + Names.Generation + "\":" + own + ",";
            Assert.IsTrue(text.StartsWith(current), "the envelope's generation is expected first");

            text = "{\"" + Names.Generation + "\":" + Newer + "," + text.Substring(current.Length);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
            return File.ReadAllBytes(path);
        }

        private static void Restore(string path, byte[] backup)
        {
            if (backup != null) File.WriteAllBytes(path, backup);
            else if (File.Exists(path)) File.Delete(path);
        }
    }
}
