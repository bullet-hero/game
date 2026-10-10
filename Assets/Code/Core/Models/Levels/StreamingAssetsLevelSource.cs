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
    // The levels the game ships: ORDINARY level folders resolved against a StreamingAssets base
    // (ResourceContext.LevelBase), nothing rewritten. Not writable: the editor offers a copy.
    // LEVEL_BROWSER.md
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

        private bool _reportedMissingIndex;

        public string Id => LevelSourceIds.Builtin;

        public bool IsWritable => false;

        public async UniTask CollectAsync(List<LevelSourceEntry> output, CancellationToken token)
        {
            var indexPath = FileNames.LevelDirectory + "/" + IndexFileName;

            // logFailures: false suppresses the transport's report, not the fact: a missing index is a 404
            // and a logged exception per browser opening. Only this caller can write the sentence below.
            var json = await WebRequestUtils.LoadText(
                PathUtils.GetPath(BasePathType.StreamingAssets, indexPath), Timeout, token,
                logFailures: false);
            var index = BuiltinLevelIndex.Parse(json);

            // Once per session: "this build ships no builtin levels" is about the BUILD. A broken index that
            // EXISTS reports every time (BuiltinLevelIndex.Parse): unreadable is a fault, absent is a fact.
            if (index?.Levels == null)
            {
                if (_reportedMissingIndex) return;
                _reportedMissingIndex = true;

                BHLogger.LogWarning($"No builtin level index at {indexPath} - this build ships no " +
                                    "builtin levels. Bake them from BuiltinLevelsSettingsScriptable " +
                                    "if it should.", null, nameof(StreamingAssetsLevelSource));
                return;
            }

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
