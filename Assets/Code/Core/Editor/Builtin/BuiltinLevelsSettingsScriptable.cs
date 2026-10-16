#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using BH.SDK.Models;
using BH.Shared.Logging;
using UnityEditor;
using UnityEngine;

namespace BH.Core.Editor.Builtin
{
    // A LIST OF DECISIONS, not a mirror of the disk; Editor-only inside a runtime layer.
    // Why: Docs/Architecture/SHAPE_GENERATION.md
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
            if (!BuiltinLevelBaker.CheckUnique(_levels, report))
            {
                Finish("Sync", report);
                return;
            }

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