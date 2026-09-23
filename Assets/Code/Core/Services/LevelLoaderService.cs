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

        /// <summary> What the last load substituted - empty when it came back whole. </summary>
        public IReadOnlyList<SerializationSubstitution> LastSubstitutions => _report.Entries;

        /// <summary> What the last load's prefab expansion rebuilt, and everything it could not. </summary>
        public PrefabExpandReport LastExpansion { get; private set; } = new();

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

        // DEGRADATION IS REPORTED, WHICH IS THE WHOLE OF WHAT THE FORMAT PROMISES BESIDE OPENING.
        // A file from a newer build opens with pieces missing - a domain at its defaults, an object
        // stood in for by an inert rectangle, a value fallen back to a literal - and every one of
        // those is invisible in the result: a position track that fell to its default looks exactly
        // like a level authored that way. See Docs/Issues/FORWARD_COMPATIBILITY_HISTORY.md.
        //
        // ONE COLLECTOR, REUSED AND CLEARED PER LOAD, for the same reason the busy gate exists: a
        // write and a read of the same level are never concurrent, so the last load's findings are
        // the ones a caller means when it asks.
        private readonly SerializationReport _report = new();

        // THE LEVEL CACHE IS GONE, and what replaced it is a format rather than another layer
        // here. It used to hook this class rather than its call sites - every read, write and
        // delete of a level goes through these methods, which is the right shape for a gate - and
        // the whole reason it is gone is that a fast FORMAT cannot disagree with the file, because
        // it IS the file. `.blob` is that format. Do not reintroduce a side-car of any kind.
        public LevelLoaderService(FileLoaderService fileLoader, ResourceManager resourceManager,
            ILoadingProgress progress, TexturesGraphicsSettings textureSettings = null)
        {
            _fileLoader = fileLoader;
            _resourceManager = resourceManager;
            _progress = progress;
            _textureSettings = textureSettings;
        }

        // A LOCATION RATHER THAN A DIRECTORY, because a level the game ships has no folder to pass.
        // The two halves that differ are the read (probe the folder, or ask for a stated format over
        // a URI) and the protection probe; everything after them - the logo, the struct - is shared,
        // and resolves against the location's base either way.
        // THE LOGO IS OPTIONAL, and that is what lets a browser draw its text before its art: a scan
        // is one metadata read per level plus one IMAGE DECODE per level, and the second is by far
        // the larger half. `LoadLogo` is the other side of it - the caller reads every level's
        // metadata first, then fills the covers in.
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

            if (meta == null) return default;

            var resourceId = ResourceId.Null;
            if (loadLogo)
                resourceId = await _resourceManager.Load(meta.LevelLogo.Uri, meta.LevelLogo.UriType,
                    ResourceType.Texture,
                    ResourceUtils.CreateContext(location.BaseLocation, _textureSettings), token);

            // One file probe, during the scan that is already walking this folder: it is what lets a
            // level card show a lock without decrypting - or even reading - the level itself. It is
            // already null-safe, so a level with no folder simply comes back unprotected - which is
            // also what the baker enforces, since nothing here could ask for a passphrase.
            var levelProtected = PathUtils.IsLevelProtected(location.Directory);

            // Same probe, same walk, same reason: a browser orders a folder of levels by this and
            // must not re-stat the disk per comparison. Null-safe, so a level the game ships comes
            // back with the default date - which is what sorts it last in a newest-first list.
            var modifiedUtc = PathUtils.GetLevelModifiedUtc(location.Directory);

            var logo = resourceId == ResourceId.Null ? null : _resourceManager.GetTexture(resourceId);

            if (location.IsDirectory)
                return new LevelMetaInfo(location.Directory, meta, logo, resourceId,
                    location.LevelFormat, metaFormat, levelProtected, modifiedUtc);

            return new LevelMetaInfo(location.BaseLocation, meta, logo, resourceId,
                location.LevelFormat, metaFormat);
        }

        /// <summary> Loads the cover of a level whose metadata is already read, returning the same
        /// info with it attached. Resolves against the level's own base, so a level shipped inside
        /// the build finds its cover exactly as a folder-backed one does. </summary>
        public async UniTask<LevelMetaInfo> LoadLogo(LevelMetaInfo metaInfo, CancellationToken token = new())
        {
            if (metaInfo.IsNotValid() || metaInfo.NewerFile || metaInfo.LogoResourceId != ResourceId.Null)
                return metaInfo;

            var resourceId = await _resourceManager.Load(metaInfo.Meta.LevelLogo.Uri,
                metaInfo.Meta.LevelLogo.UriType, ResourceType.Texture,
                ResourceUtils.CreateContext(metaInfo.BaseLocation, _textureSettings), token);

            return resourceId == ResourceId.Null
                ? metaInfo
                : metaInfo.WithLogo(_resourceManager.GetTexture(resourceId), resourceId);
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
        // TAKES THE META INFO, NOT A DIRECTORY, and that replacement rather than an overload beside
        // it is the point: the one caller on the play path (GameEntryPoint) handed over
        // MetaInfo.LevelDirectory, which is null for a level the game ships. Changing the signature
        // is what turned that into a compile error instead of a launch that reads nothing.
        public async UniTask<(Level Level, SerializationType Format)> LoadLevel(LevelMetaInfo metaInfo,
            CancellationToken token, LevelValidation validation = LevelValidation.Skip)
        {
            if (metaInfo.LevelDirectory != null)
            {
                var loaded = await LoadLevelProtected(metaInfo.LevelDirectory, null, token, validation);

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
            // THIS PATH IS FOR A LEVEL ON DISK, and a level the game ships has no folder to read.
            // Reaching here with one is a routing mistake upstream (the editor is supposed to offer
            // a copy instead), so it reports rather than throwing - the stance every other refusal
            // in this file takes, and the difference between a message and a stack trace across a
            // loading screen.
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

        // WHERE A PLACEMENT'S CHILDREN COME BACK. A prefab placement's materialized copies are not
        // in the file any more - they are rebuilt from pfid + ids + mod on the way in - and this is
        // the step that does it, between the read and the validation on purpose: the validator has
        // to sweep the level the game will actually PLAY, and everything downstream of here
        // (LevelStateBuilder, the editor, every operation, every job) is unchanged precisely because
        // by the time it sees the level the scope is flat again. See
        // Docs/Issues/PREFAB_VIRTUALIZATION_HISTORY.md.
        //
        // On the thread pool for the same reason the stages either side of it are: pure managed work
        // over POCO models, and a level with thousands of copies is otherwise a frozen frame.
        //
        // A FINDING HERE MEANS PART OF THE LEVEL IS MISSING, which is why it logs as a warning
        // rather than into the substitution list: a dangling pfid, a placement with no id table of
        // its own, or one refused on depth all used to open a level that was silently short.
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

        // Capped for the same reason LogIssues is, and it is the same cost: the Editor captures a
        // stack trace per call, and one unknown polymorphic tag in a level is one finding per VALUE
        // that carried it - tens of thousands on a large level. The cap is on the CONSOLE alone;
        // LastSubstitutions still holds every one of them.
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

        // STAMPED HERE RATHER THAN BY THE CALLER, because a caller that forgets writes a file
        // claiming nothing - and a file claiming nothing is exactly what an older build reads as "no
        // objection". This is the one method that writes metadata.json, so it is the one place the
        // claim cannot be forgotten. See LevelMeta.MinGeneration's own header.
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

        // THE SAME LEVEL REACHES TWO FILES ON THE AUTOSAVE PATH - the level's own folder and
        // `backups/` - and serializing it once for both is what these two exist for. See
        // FileLoaderService's own header on the split; here they are only named for a level, since a
        // level is the one document big enough for the second walk to be felt.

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