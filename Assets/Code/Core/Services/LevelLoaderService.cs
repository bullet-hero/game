using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.SDK.Rules;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Validations;
using BH.Shared.Logging;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;

namespace BH.Core.Services
{
    // VALIDATION IS FOR AUTHORS, and it is the one stage of a load that has a caller who does not
    // want it. It is a second full reflective pass over the whole level graph - 2.2 s of volcano's
    // 19 s load, measured - and on the playback path its only consumer is twenty capped lines of
    // console output that no player reads and nothing acts on. Nothing refuses to start on it.
    //
    // So the CALLER says, rather than the loader guessing from what it was handed: the editor is
    // where a level is repaired, and an imported level reaches an author through the editor, so
    // every finding still reaches the person who can act on it.

    /// <summary> Whether a load also checks the level against the save-format rules. </summary>
    public enum LevelValidation
    {
        /// <summary> Validate and log what is wrong. The editor's answer. </summary>
        Report,

        /// <summary> Do not validate at all. Playback's answer - see above. </summary>
        Skip,
    }

    public class LevelLoaderService
    {
        /// <summary> How many validation issues of one kind reach the console per level load. </summary>
        private const int MaxLoggedIssues = 20;

        private readonly FileLoaderService _fileLoader;
        private readonly ResourceManager _resourceManager;
        private readonly ILoadingProgress _progress;

        // A level's logo is one of its own images and is loaded under the same plan as the rest of
        // them - the levels list is where a device meets the most of them at once, one per level on
        // screen. Injected as the live settings object, so a player who turns compression on is
        // followed by the next logo that loads.
        private readonly TexturesGraphicsSettings _textureSettings;

        // Owned rather than injected: validation is a pure function of the data, has no
        // configuration a scope would supply, and every caller of this service wants the same one.
        private readonly ValidationFacade _validation = new();

        public LevelLoaderService(FileLoaderService fileLoader, ResourceManager resourceManager,
            ILoadingProgress progress, TexturesGraphicsSettings textureSettings = null)
        {
            _fileLoader = fileLoader;
            _resourceManager = resourceManager;
            _progress = progress;
            _textureSettings = textureSettings;
        }

        public async UniTask<LevelMetaInfo> LoadMetaInfo(DirectoryInfo levelDirectory, CancellationToken token = new())
        {
            var (meta, metaFormat) =
                await _fileLoader.LoadEnvelope<LevelMeta>(levelDirectory, FileNames.MetadataFileBaseName, token);
            if (meta == null) return default;

            var resourceId = await _resourceManager.Load(meta.LevelLogo.Uri,
                meta.LevelLogo.UriType, ResourceType.Texture, ResourceUtils.CreateContext(levelDirectory, _textureSettings), token);

            // One file probe, during the scan that is already walking this folder: it is what lets a
            // level card show a lock without decrypting - or even reading - the level itself.
            var levelProtected = PathUtils.IsLevelProtected(levelDirectory);

            if (resourceId == ResourceId.Null)
                return new LevelMetaInfo(levelDirectory, meta, metaFormat: metaFormat,
                    levelProtected: levelProtected);

            var logo = _resourceManager.GetTexture(resourceId);
            return new LevelMetaInfo(levelDirectory, meta, logo, resourceId, metaFormat: metaFormat,
                levelProtected: levelProtected);
        }

        public void UnloadMetaInfo(LevelMetaInfo metaInfo)
        {
            _resourceManager.Unload(metaInfo.LogoResourceId);
        }

        // Report, don't refuse and don't repair. A level that violates the standard is nearly always
        // one authored before the rule existed, or by another tool - refusing it would break player
        // libraries over a format tightening, and repairing it silently would rewrite content the
        // author never asked us to touch. The editor is where a level gets fixed, deliberately and
        // visibly; the player just needs to know what it is about to run.
        public async UniTask<(Level Level, SerializationType Format)> LoadLevel(DirectoryInfo levelDirectory,
            CancellationToken token, LevelValidation validation = LevelValidation.Skip)
        {
            var loaded = await LoadLevelProtected(levelDirectory, null, token, validation);
            return (loaded.Value, loaded.Format);
        }

        // THE PASSPHRASE IS A PARAMETER, NOT A DEPENDENCY, and that is what keeps the session cache
        // out of Core: which passphrases this run has been told is `Services.Root`'s
        // LevelProtectionService, one layer up, and it hands one down per load. Core stays a thing
        // that reads a folder it is pointed at.
        //
        // Every refusal comes back as a RESULT. A wrong passphrase is a sentence shown to a player,
        // and an exception thrown across a loading screen is not one.

        /// <summary> Reads a level that may be protected, saying why rather than throwing. </summary>
        public async UniTask<ProtectedEnvelope<Level>> LoadLevelProtected(DirectoryInfo levelDirectory,
            char[] passphrase, CancellationToken token,
            LevelValidation validation = LevelValidation.Report)
        {
            using var session = _progress.Begin(LoadingStage.Reading);

            var loaded = await _fileLoader.LoadEnvelopeProtected<Level>(
                levelDirectory, FileNames.LevelFileBaseName, passphrase, token);

            if (loaded.IsOk && validation == LevelValidation.Report)
                await LogValidation(loaded.Value, levelDirectory, token);

            return loaded;
        }

        // Validation is a whole-level sweep and, like the deserialization above it, pure managed work
        // over POCO models - so it runs on the thread pool for the same reason: on a large imported
        // level it is a second full second of frozen frame otherwise. Only the sweep crosses over;
        // every log line below is written after `RunOnThreadPool` has returned to the main thread,
        // where the Editor's stack capture and `BHLogger`'s own formatting belong.
        private async UniTask LogValidation(Level level, DirectoryInfo levelDirectory, CancellationToken token)
        {
            _progress.Report(LoadingStage.Validating);

            var report = await UniTask.RunOnThreadPool(() => _validation.Validate(level), cancellationToken: token);
            if (report.IsValid) return;

            // Errors first and separately: they are the ones that make playback wrong rather than
            // untidy, and they are what a bug report needs to lead with.
            if (report.HasErrors)
                BHLogger.LogWarning($"Level '{levelDirectory.Name}' breaks the save format: {report}");
            else
                BHLogger.Log($"Level '{levelDirectory.Name}' has non-blocking format issues: {report}");

            LogIssues(report.RuleIssues, "rule");
            LogIssues(report.GraphIssues, "graph");
        }

        // A log line is not free here: the Editor captures a stack trace per call, and an imported
        // level can break the same rule on every one of thousands of objects - which cost several
        // hundred milliseconds of the level's load time and buried everything else in the console.
        // The cap is on the CONSOLE, not on the report: every issue is still in what Validate
        // returned, which is where anything showing them all reads from.
        private static void LogIssues<T>(List<T> issues, string kind)
        {
            if (issues == null) return;

            var logged = Math.Min(issues.Count, MaxLoggedIssues);
            for (var i = 0; i < logged; i++) BHLogger.Log(issues[i].ToString());

            if (issues.Count > logged)
                BHLogger.Log($"... and {issues.Count - logged} more {kind} issue(s), not logged");
        }

        public void ValidateLevelDirectory(DirectoryInfo levelDirectory)
        {
            if (levelDirectory.Exists) return;
            levelDirectory.Create();
        }

        public async UniTask SaveMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta,
            SerializationType format = SerializationType.Json, CancellationToken token = new())
        {
            await _fileLoader.SaveEnvelope(levelDirectory, FileNames.MetadataFileBaseName, meta, format, token);
        }

        public async UniTask SaveLevel(DirectoryInfo levelDirectory, Level level,
            SerializationType format = SerializationType.Json, CancellationToken token = new())
        {
            await _fileLoader.SaveEnvelope(levelDirectory, FileNames.LevelFileBaseName, level, format, token);
        }

        /// <summary> Writes the level behind a passphrase - or without one, which is how protection
        /// is removed, since the write then sweeps the encrypted twin away. </summary>
        public async UniTask SaveLevelProtected(DirectoryInfo levelDirectory, Level level,
            SerializationType format, char[] passphrase, CancellationToken token = new())
        {
            await _fileLoader.SaveEnvelopeProtected(levelDirectory, FileNames.LevelFileBaseName, level,
                format, passphrase, token);
        }

        public async UniTask DeleteLevel(DirectoryInfo levelDirectory)
        {
            if (!levelDirectory.Exists) return;

            await UniTask.RunOnThreadPool(() => { levelDirectory.Delete(recursive: true); });
        }
    }
}