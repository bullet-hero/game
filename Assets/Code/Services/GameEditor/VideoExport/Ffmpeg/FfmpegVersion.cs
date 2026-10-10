using System;
using System.Text.RegularExpressions;

namespace BH.Services.GameEditor.VideoExport.Ffmpeg
{
    // The version-line shapes this parses are listed in Docs/Architecture/VIDEO_EXPORT.md. A git build has no
    // release number and is newer than any minimum, so it is ACCEPTED as a dev build.

    /// <summary> The first line of <c>ffmpeg -version</c>, parsed. </summary>
    public readonly struct FfmpegVersion
    {
        private static readonly Regex Release = new(@"^n?(\d+)\.(\d+)(?:\.(\d+))?", RegexOptions.CultureInvariant);
        private static readonly Regex DateGit = new(@"^\d{4}-\d{2}-\d{2}-git", RegexOptions.CultureInvariant);
        private const string Prefix = "ffmpeg version ";

        private FfmpegVersion(int major, int minor, int patch, bool isDevBuild, string raw)
        {
            Major = major;
            Minor = minor;
            Patch = patch;
            IsDevBuild = isDevBuild;
            Raw = raw;
        }

        public int Major { get; }
        public int Minor { get; }
        public int Patch { get; }

        /// <summary> A git build with no release number; accepted, labelled "dev build". </summary>
        public bool IsDevBuild { get; }

        /// <summary> The version token as printed, e.g. <c>7.1.1-full_build-www.gyan.dev</c>. </summary>
        public string Raw { get; }

        /// <summary> Whether this build may be used (<see cref="FfmpegRules.MinMajor"/>). </summary>
        public bool IsSupported => IsDevBuild || Major > FfmpegRules.MinMajor ||
                                   (Major == FfmpegRules.MinMajor && Minor >= FfmpegRules.MinMinor);

        /// <summary> <c>7.1.1</c>, or the raw token for a dev build. </summary>
        public string Display => IsDevBuild ? Raw : Patch > 0 ? $"{Major}.{Minor}.{Patch}" : $"{Major}.{Minor}";

        /// <summary> Parses the first line of <c>ffmpeg -version</c>; false for anything that is not
        /// one. </summary>
        public static bool TryParse(string firstLine, out FfmpegVersion version)
        {
            version = default;
            if (string.IsNullOrEmpty(firstLine)) return false;

            var line = firstLine.Trim();
            if (!line.StartsWith(Prefix, StringComparison.Ordinal)) return false;

            var rest = line.Substring(Prefix.Length);
            var space = rest.IndexOf(' ');
            var token = space < 0 ? rest : rest.Substring(0, space);
            if (token.Length == 0) return false;

            if (token.StartsWith("N-", StringComparison.Ordinal) || token.StartsWith("git", StringComparison.Ordinal) ||
                DateGit.IsMatch(token))
            {
                version = new FfmpegVersion(0, 0, 0, true, token);
                return true;
            }

            var match = Release.Match(token);
            if (!match.Success) return false;

            var patch = match.Groups[3].Success ? int.Parse(match.Groups[3].Value) : 0;
            version = new FfmpegVersion(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), patch,
                false, token);
            return true;
        }
    }
}
