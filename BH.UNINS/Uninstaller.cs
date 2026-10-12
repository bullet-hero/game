using System;
using System.Collections.Generic;
using System.IO;

namespace BH.UNINS
{
    /// <summary> Removes a player's files from one folder, as its manifest lists them. Never anything the
    /// manifest does not name, so a file the player put beside the game stays. </summary>
    public static class Uninstaller
    {
        /// <summary> Removes every entry of <paramref name="manifest"/> found in <paramref name="folder"/>,
        /// reporting each to <paramref name="log"/>; the uninstaller's own files are left to the caller.
        /// </summary>
        /// <returns> The entries that could not be removed. </returns>
        public static List<string> RemoveEntries(string folder, UninstallManifest manifest, TextWriter log)
        {
            var failed = new List<string>();
            foreach (var name in manifest.Entries)
            {
                var path = Path.Combine(folder, name);
                if (!File.Exists(path) && !Directory.Exists(path))
                {
                    log.WriteLine($"  {name} - already gone");
                    continue;
                }

                try
                {
                    Remove(path);
                    log.WriteLine($"  {name} - removed");
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    failed.Add(name);
                    log.WriteLine($"  {name} - NOT removed: {e.Message}");
                }
            }

            return failed;
        }

        /// <summary> Removes a file or a whole folder, read-only files included. A link is removed, never
        /// followed. </summary>
        public static void Remove(string path)
        {
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                return;
            }

            var directory = new DirectoryInfo(path);
            if (directory.LinkTarget == null) ClearReadOnly(directory);
            directory.Delete(directory.LinkTarget == null);
        }

        /// <summary> Removes <paramref name="folder"/> when nothing is left in it. </summary>
        public static bool RemoveIfEmpty(string folder)
        {
            try
            {
                if (Directory.EnumerateFileSystemEntries(folder).GetEnumerator().MoveNext()) return false;
                Directory.Delete(folder);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        // Directory.Delete refuses a read-only file on Windows; links inside are not walked into.
        private static void ClearReadOnly(DirectoryInfo directory)
        {
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                if (entry is DirectoryInfo child && child.LinkTarget == null) ClearReadOnly(child);
                if ((entry.Attributes & FileAttributes.ReadOnly) != 0)
                    entry.Attributes &= ~FileAttributes.ReadOnly;
            }
        }
    }
}
