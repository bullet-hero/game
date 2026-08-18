using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Rules;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Validations;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Core.Services
{
    public class LevelLoaderService
    {
        /// <summary> How many validation issues of one kind reach the console per level load. </summary>
        private const int MaxLoggedIssues = 20;

        private readonly FileLoaderService _fileLoader;
        private readonly ResourceManager _resourceManager;

        // Owned rather than injected: validation is a pure function of the data, has no
        // configuration a scope would supply, and every caller of this service wants the same one.
        private readonly ValidationFacade _validation = new();

        public LevelLoaderService(FileLoaderService fileLoader, ResourceManager resourceManager)
        {
            _fileLoader = fileLoader;
            _resourceManager = resourceManager;
        }
        
        public async UniTask<LevelMetaInfo> LoadMetaInfo(DirectoryInfo levelDirectory, CancellationToken token = new())
        {
            var (meta, metaFormat) = await _fileLoader.LoadEnvelope<LevelMeta>(levelDirectory, FileNames.MetadataFileBaseName, token);
            if (meta == null) return default;

            var resourceId = await _resourceManager.Load(meta.LevelLogo.Uri,
                meta.LevelLogo.UriType, ResourceType.Texture, ResourceUtils.CreateContext(levelDirectory), token);

            if (resourceId == ResourceId.Null)
                return new LevelMetaInfo(levelDirectory, meta, metaFormat: metaFormat);
            var logo = _resourceManager.GetTexture(resourceId);
            return new LevelMetaInfo(levelDirectory, meta, logo, resourceId, metaFormat: metaFormat);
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
        public async UniTask<(Level Level, SerializationType Format)> LoadLevel(DirectoryInfo levelDirectory, CancellationToken token)
        {
            var (level, format) = await _fileLoader.LoadEnvelope<Level>(
                levelDirectory, FileNames.LevelFileBaseName, token);

            if (level != null) LogValidation(level, levelDirectory);

            return (level, format);
        }

        private void LogValidation(Level level, DirectoryInfo levelDirectory)
        {
            var report = _validation.Validate(level);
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

        public async UniTask DeleteLevel(DirectoryInfo levelDirectory)
        {
            if (!levelDirectory.Exists) return;
            
            await UniTask.RunOnThreadPool(() =>
            {
                levelDirectory.Delete(recursive: true);
            });
        }
    }
}