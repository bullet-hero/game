using System;
using System.Globalization;
using System.IO;
using BH.SDK.Models;
using BH.Services.GameEditor.Services.Share;
using BH.Services.GameEditor.VideoExport.Models;

namespace BH.Services.GameEditor.VideoExport
{
    // recordings/<level id>/ IS A SIBLING OF levels/, never inside a level folder: a level folder is
    // zipped, shared and deleted as a unit, and nobody shares a level to send three gigabytes of
    // video along with it. Deleting a level does not touch its recordings - a video is the author's
    // result and outlives the level it was rendered from.
    //
    // .tmp/ holds one folder per running job. Anything else in there is a crash's leftover, which is
    // why an export starting clears every sibling but its own. The SDK owns the name, because the
    // profile archive leaves it out (ProfileLayout.IsTransient).

    /// <summary> Where an export's temp files and default output go. Pure over a root directory, so it
    /// is testable without <c>Application.persistentDataPath</c>. </summary>
    public static class RecordingPaths
    {
        public const string TempDirectoryName = FileNames.RecordingsTempDirectory;
        private const string FallbackName = "level";

        /// <summary> <c>&lt;recordings root&gt;/&lt;level id&gt;</c>. </summary>
        public static string LevelDir(string recordingsRoot, Guid levelId) =>
            Path.Combine(recordingsRoot, levelId.ToString());

        /// <summary> <c>&lt;level dir&gt;/.tmp</c>. </summary>
        public static string TempRoot(string recordingsRoot, Guid levelId) =>
            Path.Combine(LevelDir(recordingsRoot, levelId), TempDirectoryName);

        /// <summary> <c>&lt;level dir&gt;/.tmp/&lt;job&gt;</c>. </summary>
        public static string TempDir(string recordingsRoot, Guid levelId, Guid job) =>
            Path.Combine(TempRoot(recordingsRoot, levelId), job.ToString("N"));

        /// <summary> <c>&lt;level dir&gt;/&lt;name&gt;_&lt;yyyyMMdd-HHmmss&gt;.&lt;ext&gt;</c> (a folder of
        /// that name for a sequence), suffixed <c>_2</c>, <c>_3</c>... when the name is taken. </summary>
        public static string DefaultOutput(string recordingsRoot, Guid levelId, string levelName, VideoPreset preset,
            DateTime localNow)
        {
            var directory = LevelDir(recordingsRoot, levelId);
            var stem = ShareSessionBase.FileNameOf(levelName, FallbackName) + "_" +
                       localNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var extension = preset.IsSequence || string.IsNullOrEmpty(preset.Extension) ? "" : "." + preset.Extension;

            var candidate = Path.Combine(directory, stem + extension);
            for (var n = 2; Exists(candidate); n++)
                candidate = Path.Combine(directory, stem + "_" + n.ToString(CultureInfo.InvariantCulture) + extension);
            return candidate;
        }

        /// <summary> Deletes every job folder under the level's <c>.tmp</c> except <paramref name="keep"/>,
        /// then <c>.tmp</c> itself if that left it empty. Best-effort: a folder something still holds
        /// open is skipped, never thrown over. Returns how many were removed. </summary>
        public static int SweepTemp(string recordingsRoot, Guid levelId, Guid? keep)
        {
            var tempRoot = TempRoot(recordingsRoot, levelId);
            if (!Directory.Exists(tempRoot)) return 0;

            var kept = keep?.ToString("N");
            var removed = 0;
            string[] jobs;
            try
            {
                jobs = Directory.GetDirectories(tempRoot);
            }
            catch (Exception)
            {
                return 0;
            }

            foreach (var job in jobs)
            {
                if (Path.GetFileName(job) == kept) continue;
                try
                {
                    Directory.Delete(job, true);
                    removed++;
                }
                catch (Exception)
                {
                    // Still open by a process that outlived its job; the next sweep gets it.
                }
            }

            try
            {
                if (Directory.GetFileSystemEntries(tempRoot).Length == 0) Directory.Delete(tempRoot);
            }
            catch (Exception)
            {
                // Same as above - left for the next sweep.
            }

            return removed;
        }

        private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);
    }
}