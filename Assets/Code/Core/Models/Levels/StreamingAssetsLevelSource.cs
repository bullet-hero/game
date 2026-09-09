using System.Collections.Generic;
using System.Threading;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Core.Models.Levels
{
    // THE LEVELS THE GAME ITSELF SHIPS. LevelSourceIds.Builtin has named this since ILevelSource was
    // written and nothing implemented it; this is what does.
    //
    // A builtin level is an ORDINARY LEVEL FOLDER that happens to live inside the build - the same
    // files in the same shape as one in persistentData, byte for byte, including a level.json whose
    // resources use ResourceUriType.LevelPath. Nothing rewrites uris and nothing is imported into
    // Unity: what makes that work is that a level resolves its files against a BASE (see
    // ResourceContext.LevelBase), and this source hands over a StreamingAssets uri as that base
    // instead of a folder path. That is the whole trick, and it is why a copy of a builtin level is
    // an exact copy rather than an approximation.
    //
    // IT IS NOT WRITABLE, and everything downstream reads that rather than a special case: the
    // editor asks ILevelSource.IsWritable before opening a level and offers to copy one that says
    // no. The level's own LevelMetaInfo also has a null LevelDirectory, which is what makes "the
    // editor cannot open this" structural rather than remembered.
    public class StreamingAssetsLevelSource : ILevelSource
    {
        /// <summary> Where the shipped catalogue lives, relative to StreamingAssets. </summary>
        public const string IndexFileName = "index.json";

        // The player's own fetch timeout, live off UserSettings - the same object the loaders take.
        // The index is tiny, but it is read over UnityWebRequest like everything else here, and
        // WebRequestUtils' own default is three seconds.
        private readonly GeneralSettings _settings;

        private int Timeout => _settings == null
            ? 5
            : Mathf.Max(1, Mathf.RoundToInt(_settings.ResourceWebTimeout));

        public StreamingAssetsLevelSource(GeneralSettings settings)
        {
            _settings = settings;
        }

        public string Id => LevelSourceIds.Builtin;

        public bool IsWritable => false;

        public async UniTask CollectAsync(List<LevelSourceEntry> output, CancellationToken token)
        {
            var indexPath = FileNames.LevelDirectory + "/" + IndexFileName;
            // `logFailures: false` is what makes the silence below TRUE. It was not: a missing index
            // is a 404 to UnityWebRequest, and WebRequestUtils logged the whole exception object for
            // it once per level browser opening - five times in one session of an ordinary build.
            // Only this caller can say that nothing here is a fault, so only this caller says it.
            var json = await WebRequestUtils.LoadText(
                PathUtils.GetPath(BasePathType.StreamingAssets, indexPath), Timeout, token,
                logFailures: false);
            var index = BuiltinLevelIndex.Parse(json);

            // No index is the ordinary state of a build that ships no levels, not a fault - so it is
            // silent. A build that DOES ship them cannot lose them this way either: the baker writes
            // this file as part of the same Sync that writes the folders. An index that EXISTS and is
            // broken is the opposite case and still reports, from BuiltinLevelIndex.Parse.
            if (index?.Levels == null) return;

            var root = PathUtils.GetPath(BasePathType.StreamingAssets, FileNames.LevelDirectory);

            foreach (var entry in index.Levels)
            {
                if (token.IsCancellationRequested) return;

                // One malformed row must not cost the catalogue every other level in it.
                if (entry == null || !entry.IsValid())
                {
                    BHLogger.LogWarning<StreamingAssetsLevelSource>(
                        $"Skipping a builtin level with no slug in {indexPath}");
                    continue;
                }

                var levelBase = ResourceUtils.CombineUri(root, entry.Slug);
                if (levelBase == null) continue;

                output.Add(LevelSourceEntry.OfAddress(Id, levelBase,
                    entry.ResolveMetaFormat(), entry.ResolveLevelFormat()));
            }
        }
    }
}
