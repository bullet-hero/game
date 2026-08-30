#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using BH.SDK.Models;
using BH.Shared.Logging;
using UnityEditor;
using UnityEngine;

namespace BH.Core.Editor.Builtin
{
    // WHICH LEVELS THE GAME SHIPS, as an asset rather than as a folder listing - the same shape
    // ShapeGeneratorSettingsScriptable takes, and for the same reason: an Editor-only object inside a
    // runtime layer, because the thing it drives (a level folder) is this layer's own data.
    //
    // It is a LIST OF DECISIONS, not a mirror of what is on disk. A folder under
    // Assets/StreamingAssets/levels/ that no entry claims is left entirely alone, and an entry with
    // Include off keeps its folder while dropping out of index.json - which is what makes it possible
    // to hold a level back from a build without deleting the work.
    [CreateAssetMenu(menuName = "Game/Levels/" + nameof(BuiltinLevelsSettingsScriptable),
        fileName = nameof(BuiltinLevelsSettingsScriptable))]
    public class BuiltinLevelsSettingsScriptable : ScriptableObject
    {
        [SerializeField] private List<BuiltinLevelBakeEntry> _levels = new();

        public IReadOnlyList<BuiltinLevelBakeEntry> Levels => _levels;

        /// <summary> Copies every included level into the project and rewrites the index. </summary>
        public void Sync()
        {
            var report = new BuiltinLevelBaker.Report();

            foreach (var entry in _levels)
            {
                if (entry is not { Include: true }) continue;
                BuiltinLevelBaker.Sync(entry, report);
            }

            WriteIndex(report);
            Finish("Sync", report);
        }

        /// <summary> Copies every included level back into the author's own folder. </summary>
        public void Restore()
        {
            var report = new BuiltinLevelBaker.Report();

            foreach (var entry in _levels)
            {
                if (entry is not { Include: true }) continue;
                BuiltinLevelBaker.Restore(entry, report);
            }

            Finish("Restore", report);
        }

        // The index is rewritten as part of Sync rather than by a button of its own: it is not
        // something to build, it is the list of what was just copied.
        private void WriteIndex(BuiltinLevelBaker.Report report)
        {
            Directory.CreateDirectory(BuiltinLevelBaker.ProjectLevelsPath);

            var path = Path.Combine(BuiltinLevelBaker.ProjectLevelsPath,
                Models.Levels.StreamingAssetsLevelSource.IndexFileName);

            File.WriteAllText(path, BuiltinLevelBaker.BuildIndexJson(_levels));
            report.Note($"index: {FileNames.LevelDirectory}/" +
                        Models.Levels.StreamingAssetsLevelSource.IndexFileName);
        }

        private static void Finish(string what, BuiltinLevelBaker.Report report)
        {
            AssetDatabase.Refresh();

            if (report.Ok) BHLogger.Log<BuiltinLevelsSettingsScriptable>($"{what}:\n{report}");
            else BHLogger.LogError<BuiltinLevelsSettingsScriptable>($"{what}:\n{report}");
        }
    }
}
#endif
