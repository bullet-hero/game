using System;
using System.Collections.Generic;
using System.IO;

namespace BH.Services.GameEditor.VideoExport.Ffmpeg
{
    // THE FIXED PLACES EXIST BECAUSE PATH IS NOT ENOUGH. A GUI app on macOS does not inherit the
    // shell's PATH (Homebrew's /opt/homebrew/bin is only on it inside a terminal), and winget puts
    // its shim in a folder that is on PATH only for processes started after the install. So PATH is
    // searched, and then the places the common installers actually write to.
    //
    // A MANUAL PATH IS THE WHOLE ANSWER when one is set: the author pointed at that file, and quietly
    // using a different ffmpeg found on PATH instead would make "it does not work" undiagnosable.

    /// <summary> Where ffmpeg is looked for, in order. Pure over its inputs so the order is testable;
    /// <see cref="FileExists"/> is the only IO. </summary>
    public static class FfmpegLocator
    {
        public enum Os : byte
        {
            Windows = 0,
            MacOs = 1,
            Linux = 2,
        }

        /// <summary> The candidate paths, in search order. A manual path, when set, is the only one. </summary>
        public static List<string> Candidates(Os os, string manualPath, string environmentPath, string toolsFolder,
            string pathVariable, Func<string, string> specialFolder)
        {
            var candidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(manualPath))
            {
                candidates.Add(manualPath.Trim());
                return candidates;
            }

            var exe = os == Os.Windows ? "ffmpeg.exe" : "ffmpeg";

            if (!string.IsNullOrWhiteSpace(environmentPath)) candidates.Add(environmentPath.Trim());
            if (!string.IsNullOrEmpty(toolsFolder)) candidates.Add(Path.Combine(toolsFolder, exe));

            if (!string.IsNullOrEmpty(pathVariable))
            {
                var separator = os == Os.Windows ? ';' : ':';
                foreach (var entry in pathVariable.Split(separator))
                {
                    var folder = entry.Trim().Trim('"');
                    if (folder.Length > 0) candidates.Add(Path.Combine(folder, exe));
                }
            }

            switch (os)
            {
                case Os.Windows:
                    AddUnder(candidates, specialFolder("LOCALAPPDATA"), @"Microsoft\WinGet\Links\ffmpeg.exe");
                    candidates.Add(@"C:\ffmpeg\bin\ffmpeg.exe");
                    AddUnder(candidates, specialFolder("ProgramFiles"), @"ffmpeg\bin\ffmpeg.exe");
                    break;
                case Os.MacOs:
                    candidates.Add("/opt/homebrew/bin/ffmpeg");
                    candidates.Add("/usr/local/bin/ffmpeg");
                    break;
                case Os.Linux:
                    candidates.Add("/usr/bin/ffmpeg");
                    candidates.Add("/usr/local/bin/ffmpeg");
                    candidates.Add("/snap/bin/ffmpeg");
                    break;
            }

            return Distinct(candidates, os);
        }

        /// <summary> The first candidate that exists as a file, or null. </summary>
        public static string FirstExisting(IEnumerable<string> candidates, Func<string, bool> fileExists = null)
        {
            fileExists ??= FileExists;
            foreach (var candidate in candidates)
                if (fileExists(candidate))
                    return candidate;
            return null;
        }

        /// <summary> <see cref="File.Exists"/> that never throws on a malformed path. </summary>
        public static bool FileExists(string path)
        {
            try
            {
                return !string.IsNullOrEmpty(path) && File.Exists(path);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void AddUnder(List<string> candidates, string folder, string relative)
        {
            if (!string.IsNullOrEmpty(folder)) candidates.Add(Path.Combine(folder, relative));
        }

        private static List<string> Distinct(List<string> candidates, Os os)
        {
            var comparer = os == Os.Linux ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
            var seen = new HashSet<string>(comparer);
            var result = new List<string>(candidates.Count);
            foreach (var candidate in candidates)
                if (seen.Add(candidate))
                    result.Add(candidate);
            return result;
        }
    }
}
