using System;
using System.Collections.Generic;
using System.IO;
using BH.SDK.Models;
using BH.Shared.Logging;

namespace BH.Core.Utils
{
    // THE NAME FOLLOWS THE BYTES, NEVER THE SOURCE FILE'S OWN EXTENSION. Both halves of that are
    // load-bearing:
    //
    // - The format reserves TWO names (FileNames.LogoFileNamePng/Jpg) and nothing probes for either
    //   - LevelLoaderService loads exactly the uri LevelMeta.LevelLogo holds. So whichever name the
    //   file lands under is the name that has to be written into the metadata, in the same step.
    // - A picker hands back a path on desktop and a `content://` document on Android, and neither
    //   is obliged to carry a truthful extension. The decoder sniffs bytes, so a mislabelled file
    //   still PLAYS - but it lies to every tool that opens the level folder afterwards, and the
    //   Afterbeat export, which copies `logo.jpg` alone, reads that name as a fact about the file.
    //
    // A level has exactly one cover, so placing one deletes the other name rather than leaving two
    // files with one reference: that is what the old single-name overwrite gave for free.

    /// <summary>
    /// Where a level's cover file goes, and under which of the two names the format reserves.
    /// </summary>
    public static class LevelLogoFile
    {
        /// <summary> What a copy in progress is called, before its format is known. </summary>
        public const string StagingFileName = "logo.tmp";

        /// <summary> Every name a cover is ever stored under. </summary>
        public static readonly IReadOnlyList<string> FileNamesAll = new[]
        {
            FileNames.LogoFileNamePng, FileNames.LogoFileNameJpg
        };

        // Reading the signature is enough (ImageHeaderReader.ReadFormat), and asking for the whole
        // header would be a stricter question than this one: a JPEG missing the frame header is
        // still a JPEG as far as its NAME is concerned.
        private const int SignatureLength = 64;

        /// <summary> The name a cover in this format is stored under, or null for a format neither
        /// this game nor <c>ImageConversion.LoadImage</c> can read. </summary>
        public static string NameFor(ImageFileFormat format) => format switch
        {
            ImageFileFormat.Png => FileNames.LogoFileNamePng,
            ImageFileFormat.Jpeg => FileNames.LogoFileNameJpg,
            _ => null,
        };

        /// <summary> Moves an already-copied file into place under the name its own bytes call for,
        /// removing whatever cover was there before, and answers that name. Null - with the staged
        /// file deleted - when the bytes are neither a PNG nor a JPEG. </summary>
        public static string Place(DirectoryInfo levelDirectory, string stagedPath)
        {
            if (levelDirectory == null || string.IsNullOrEmpty(stagedPath)) return null;
            if (!File.Exists(stagedPath)) return null;

            var name = NameFor(ReadFormat(stagedPath));
            if (name == null)
            {
                Delete(stagedPath);
                return null;
            }

            var destination = Path.Combine(levelDirectory.FullName, name);
            try
            {
                // Delete first: File.Move's overwriting overload is .NET Core's, not this runtime's.
                if (File.Exists(destination)) File.Delete(destination);
                File.Move(stagedPath, destination);
            }
            catch (IOException exception)
            {
                BHLogger.LogError($"Can't write '{destination}': {exception.Message}");
                Delete(stagedPath);
                return null;
            }

            foreach (var other in FileNamesAll)
                if (other != name)
                    Delete(Path.Combine(levelDirectory.FullName, other));

            return name;
        }

        private static ImageFileFormat ReadFormat(string path)
        {
            try
            {
                using var stream = File.OpenRead(path);

                var signature = new byte[SignatureLength];
                var read = stream.Read(signature, 0, signature.Length);
                if (read < signature.Length) Array.Resize(ref signature, read);

                return ImageHeaderReader.ReadFormat(signature);
            }
            catch (IOException exception)
            {
                BHLogger.LogError($"Can't read '{path}': {exception.Message}");
                return ImageFileFormat.Unknown;
            }
        }

        private static void Delete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException exception)
            {
                BHLogger.LogWarning($"Can't delete '{path}': {exception.Message}");
            }
        }
    }
}