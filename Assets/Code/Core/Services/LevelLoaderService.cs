using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Levels;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.SDK.Rules;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Utils;
using BH.SDK.Validations;
using BH.SDK.Versions;
using BH.Shared.Logging;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;

namespace BH.Core.Services
{
    // Validation is for authors: the CALLER says whether to run it (2.2 s of volcano's 19 s load).
    // Why: Docs/Architecture/FILE_IO.md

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

        /// <summary> What the last load substituted - empty when it came back whole. </summary>
        public IReadOnlyList<SerializationSubstitution> LastSubstitutions => _report.Entries;

        /// <summary> What the last load's prefab expansion rebuilt, and everything it could not. </summary>
        public PrefabExpandReport LastExpansion { get; private set; } = new();

        private readonly FileLoaderService _fileLoader;
        private readonly ResourceManager _resourceManager;
        private readonly ILoadingProgress _progress;

        // A level's logo loads under the same plan as its other images, from the live settings object.
        private readonly TexturesGraphicsSettings _textureSettings;

        // Owned rather than injected: validation is a pure function of the data, has no
        // configuration a scope would supply, and every caller of this service wants the same one.
        private readonly ValidationFacade _validation = new();

        // Degradation is reported: a newer file opens with pieces missing that look authored. One collector,
        // cleared per load. See Docs/Issues/FORWARD_COMPATIBILITY_HISTORY.md
        private readonly SerializationReport _report = new();

        // No level cache or side-car: a fast FORMAT (.blob) cannot disagree with the file. Do not add one.
        public LevelLoaderService(FileLoaderService fileLoader, ResourceManager resourceManager,
            ILoadingProgress progress, TexturesGraphicsSettings textureSettings = null)
        {
            _fileLoader = fileLoader;
            _resourceManager = resourceManager;
            _progress = progress;
            _textureSettings = textureSettings;
        }

        // A LOCATION, not a directory: a shipped level has no folder. The logo is optional so a browser
        // draws text before art; LoadLogo fills the covers in afterwards.
        public async UniTask<LevelMetaInfo> LoadMetaInfo(LevelLocation location,
            CancellationToken token = new(), bool loadLogo = true)
        {
            if (location.IsNotValid()) return default;

            LevelMeta meta;
            SerializationType metaFormat;

            try
            {
                if (location.IsDirectory)
                {
                    (meta, metaFormat) = await _fileLoader.LoadEnvelope<LevelMeta>(
                        location.Directory, FileNames.MetadataFileBaseName, token);
                }
                else
                {
                    metaFormat = location.MetaFormat;
                    meta = await _fileLoader.LoadEnvelopeUri<LevelMeta>(
                        location.BaseLocation, FileNames.MetadataFileBaseName, metaFormat, token);
                }
            }
            catch (NewerGenerationException e)
            {
                // LISTED, NOT DROPPED - see LevelMetaInfo.NewerFile. A level the game ships has no
                // folder to name it by and cannot be newer than the build that ships it anyway.
                BHLogger.LogWarning<LevelLoaderService>($"Level metadata is from a newer build ({e.Message})");
                return location.IsDirectory ? LevelMetaInfo.OfNewerFile(location.Directory) : default;
            }

            if (meta == null)
            {
                // A level document with no readable metadata is LISTED as a stub (LevelMetaInfo.MetaMissing).
                if (!location.IsDirectory || !PathUtils.HasLevelDocument(location.Directory)) return default;

                BHLogger.LogWarning<LevelLoaderService>(
                    $"Level has no readable metadata: {location.Directory.Name}");
                return LevelMetaInfo.OfMissingMeta(location.Directory,
                    PathUtils.IsLevelProtected(location.Directory),
                    PathUtils.GetLevelModifiedUtc(location.Directory));
            }

            var resourceId = ResourceId.Null;
            if (loadLogo && !IsCoverMissing(meta, location.Directory))
                resourceId = await _resourceManager.Load(meta.LevelLogo.Uri, meta.LevelLogo.UriType,
                    ResourceType.Texture,
                    ResourceUtils.CreateContext(location.BaseLocation, _textureSettings), token);

            // One file probe during the scan: a level card shows a lock without reading the level.
            var levelProtected = PathUtils.IsLevelProtected(location.Directory);

            // Same probe, same walk, same reason: a browser orders a folder of levels by this and
            // must not re-stat the disk per comparison. Null-safe, so a level the game ships comes
            // back with the default date - which is what sorts it last in a newest-first list.
            var modifiedUtc = PathUtils.GetLevelModifiedUtc(location.Directory);

            var logo = resourceId == ResourceId.Null ? null : _resourceManager.GetTexture(resourceId);

            if (location.IsDirectory)
                return new LevelMetaInfo(location.Directory, meta, logo, resourceId,
                        location.LevelFormat, metaFormat, levelProtected, modifiedUtc)
                    .WithLevelMissing(!PathUtils.HasLevelDocument(location.Directory));

            return new LevelMetaInfo(location.BaseLocation, meta, logo, resourceId,
                location.LevelFormat, metaFormat);
        }

        /// <summary> Loads the cover of a level whose metadata is already read, returning the same
        /// info with it attached. Resolves against the level's own base, so a level shipped inside
        /// the build finds its cover exactly as a folder-backed one does. </summary>
        public async UniTask<LevelMetaInfo> LoadLogo(LevelMetaInfo metaInfo, CancellationToken token = new())
        {
            if (metaInfo.IsNotValid() || metaInfo.NewerFile || metaInfo.LogoResourceId != ResourceId.Null
                || IsCoverMissing(metaInfo.Meta, metaInfo.LevelDirectory))
                return metaInfo;

            var resourceId = await _resourceManager.Load(metaInfo.Meta.LevelLogo.Uri,
                metaInfo.Meta.LevelLogo.UriType, ResourceType.Texture,
                ResourceUtils.CreateContext(metaInfo.BaseLocation, _textureSettings), token);

            return resourceId == ResourceId.Null
                ? metaInfo
                : metaInfo.WithLogo(_resourceManager.GetTexture(resourceId), resourceId);
        }

        // A level with no cover still names the default one, so absence is probed here: a load would
        // report it as a failed request with the whole exception.

        /// <summary> True when the cover is a level-folder file that is not there; warns once per call. </summary>
        private static bool IsCoverMissing(LevelMeta meta, DirectoryInfo levelDirectory)
        {
            var key = meta.LevelLogo;
            if (key == null || key.UriType != ResourceUriType.LevelPath || levelDirectory == null) return false;
            if (string.IsNullOrEmpty(key.Uri)) return true;
            if (File.Exists(ResourceUtils.CombineUri(levelDirectory.FullName, key.Uri))) return false;

            BHLogger.LogWarning<LevelLoaderService>($"Level {levelDirectory.Name} has no cover file {key.Uri}");
            return true;
        }

        public void UnloadMetaInfo(LevelMetaInfo metaInfo)
        {
            _resourceManager.Unload(metaInfo.LogoResourceId);
        }

        // Report, don't refuse and don't repair. Takes the META INFO, not a directory: a shipped level has
        // none, and the signature change turned that into a compile error. The passphrase is the caller's
        // (the session cache lives in Services.Root); without one a protected level reads as null.
        public async UniTask<(Level Level, SerializationType Format)> LoadLevel(LevelMetaInfo metaInfo,
            CancellationToken token, LevelValidation validation = LevelValidation.Skip,
            char[] passphrase = null)
        {
            if (metaInfo.LevelDirectory != null)
            {
                var loaded = await LoadLevelProtected(metaInfo.LevelDirectory, passphrase, token, validation);

                // THIS ENTRY THROWS where LoadLevelProtected answers with a result, because its
                // callers - the game's own load and a level copy - have no result to branch on and
                // would otherwise read a newer level as a missing one.
                if (loaded.Result == ProtectedLoadResult.Newer) ExceptionDispatchInfo.Capture(loaded.Refusal).Throw();

                return (loaded.Value, loaded.Format);
            }

            using var session = _progress.Begin(LoadingStage.Reading);

            _report.Clear();
            var level = await _fileLoader.LoadEnvelopeUri<Level>(metaInfo.BaseLocation,
                FileNames.LevelFileBaseName, metaInfo.LevelFormat, token, _report);
            LogSubstitutions(metaInfo.BaseLocation);
            await ExpandPlacements(level, metaInfo.BaseLocation, token);

            if (level != null && validation == LevelValidation.Report)
                await LogValidation(level, metaInfo.LevelDirectory, token);

            return (level, metaInfo.LevelFormat);
        }

        // The passphrase is a parameter (the session cache lives in Services.Root); every refusal is a
        // result, not an exception.

        /// <summary> Reads a level that may be protected, saying why rather than throwing. </summary>
        public async UniTask<ProtectedEnvelope<Level>> LoadLevelProtected(DirectoryInfo levelDirectory,
            char[] passphrase, CancellationToken token,
            LevelValidation validation = LevelValidation.Report)
        {
            // A level the game ships has no folder: a routing mistake upstream, reported rather than thrown.
            if (levelDirectory == null)
            {
                BHLogger.LogError<LevelLoaderService>(
                    "Can't read a level with no directory - it has to be copied first");
                return ProtectedEnvelope<Level>.Failed(ProtectedLoadResult.NotFound);
            }

            using var session = _progress.Begin(LoadingStage.Reading);

            _report.Clear();
            var loaded = await _fileLoader.LoadEnvelopeProtected<Level>(
                levelDirectory, FileNames.LevelFileBaseName, passphrase, token, _report);
            LogSubstitutions(levelDirectory.Name);

            if (loaded.IsOk) await ExpandPlacements(loaded.Value, levelDirectory.Name, token);

            if (loaded.IsOk && validation == LevelValidation.Report)
                await LogValidation(loaded.Value, levelDirectory, token);

            return loaded;
        }

        // Validation runs on the pool; log lines are written after the hop back to the main thread.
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

        // Rebuilds a placement's children (not in the file) BETWEEN read and validation, so the validator
        // sweeps what PLAYS. A finding means part of the level is missing, hence a warning.
        // Docs/Issues/PREFAB_VIRTUALIZATION_HISTORY.md
        private async UniTask ExpandPlacements(Level level, string what, CancellationToken token)
        {
            if (level == null) return;

            LastExpansion = await UniTask.RunOnThreadPool(
                () => PrefabVirtualizationUtils.Expand(level), cancellationToken: token);

            if (LastExpansion.IsEmpty) return;

            BHLogger.LogWarning($"Level '{what}' has {LastExpansion.Count} prefab placement issue(s) " +
                                "- part of its content was not rebuilt");

            var logged = Math.Min(LastExpansion.Entries.Count, MaxLoggedIssues);
            for (var i = 0; i < logged; i++) BHLogger.Log(LastExpansion.Entries[i].ToString());

            if (LastExpansion.Count > logged)
                BHLogger.Log($"... and {LastExpansion.Count - logged} more placement issue(s), not logged");
        }

        // Console capped (the Editor captures a stack trace per call); LastSubstitutions holds every one.
        private void LogSubstitutions(string what)
        {
            if (_report.IsEmpty) return;

            BHLogger.LogWarning(
                $"Level '{what}' was read with {_report.Count} substitution(s) - it was made by another build");

            var logged = Math.Min(_report.Count, MaxLoggedIssues);
            for (var i = 0; i < logged; i++) BHLogger.Log(_report.Entries[i].ToString());

            if (_report.Count > logged)
                BHLogger.Log($"... and {_report.Count - logged} more substitution(s), not logged");
        }

        // Console capped (the Editor captures a stack trace per call); Validate's result holds every issue.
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

        // Stamped HERE: the one method that writes metadata.json, so the claim cannot be forgotten
        // (LevelMeta.MinGeneration).
        public async UniTask SaveMetaInfo(DirectoryInfo levelDirectory, LevelMeta meta,
            SerializationType format = SerializationType.Json, CancellationToken token = new())
        {
            meta.MinGeneration = LevelGenerations.Required();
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

        // Serialize and write are split so autosave serializes once for two files (FileLoaderService).

        /// <summary> The level's envelope bytes, off the main thread, for a caller writing them itself. </summary>
        public async UniTask<byte[]> SerializeLevel(Level level, SerializationType format,
            CancellationToken token = new())
        {
            return await _fileLoader.SerializeEnvelopeBytes(level, format, token);
        }

        /// <summary> Writes an already-serialized level, behind a passphrase when there is one. </summary>
        public async UniTask SaveLevelPayload(DirectoryInfo levelDirectory, byte[] payload,
            SerializationType format, char[] passphrase, CancellationToken token = new())
        {
            await _fileLoader.WriteEnvelopeBytes(levelDirectory, FileNames.LevelFileBaseName, payload,
                format, passphrase, nameof(Level), token);
        }

        public async UniTask DeleteLevel(DirectoryInfo levelDirectory)
        {
            if (!levelDirectory.Exists) return;

            await UniTask.RunOnThreadPool(() => { levelDirectory.Delete(recursive: true); });
        }
    }
}