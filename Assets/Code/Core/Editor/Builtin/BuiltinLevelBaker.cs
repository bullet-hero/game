#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BH.Core.Models.Levels;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;

namespace BH.Core.Editor.Builtin
{
    // MOVES A LEVEL FOLDER BETWEEN THE AUTHOR'S persistentData AND THE BUILD, both directions, and
    // rewrites index.json as part of it. There is no Build button because there is nothing to build:
    // a builtin level is an ordinary level folder that happens to live inside the build, so both
    // directions are a copy plus validation. A separate Build would only ever be a button somebody
    // has to remember to press after the one that mattered.
    //
    // ONLY metadata.* GOES THROUGH THE MODEL; everything else - level.*, the music, the images -
    // is copied byte for byte. That split is what keeps a copy exact where it matters: a level
    // document is never re-serialized here, so it cannot be normalised, reordered or lossily
    // upgraded on its way into the build.
    //
    // THE FIELD THAT MOVES is LevelMeta.LevelId: Sync writes BuiltinLevelId into it, Restore writes
    // SourceLevelId back. That is what "the ids swap roles" means.
    //
    // But metadata is read and written as a MODEL, so it is also NORMALISED to the current LevelMeta
    // - a file written before a field existed comes back carrying that field's default (measured:
    // volcano's own metadata gained "tags" and "duration", 616 bytes to 641). That is an upgrade
    // rather than a loss, and it is idempotent, so a round trip is stable after the first Sync - but
    // "one field changed and nothing else" is true of the SECOND Sync onward, not of the first.
    // A test comparing against a file written by an older build must expect it.
    //
    // OVERWRITE IN PLACE, NEVER DELETE-THEN-RECREATE. A .meta is keyed by path, so overwriting a
    // file's bytes keeps its GUID while recreating loses it. A resource genuinely gone from the
    // level is removed through AssetDatabase, which takes its .meta with it.
    //
    // VALIDATE RATHER THAN PROCEED QUIETLY: every refusal below is a mistake that would otherwise
    // ship silently and be found by a player.
    public static class BuiltinLevelBaker
    {
        /// <summary> Where builtin levels live inside the project. </summary>
        public const string ProjectLevelsPath = "Assets/StreamingAssets/" + FileNames.LevelDirectory;

        public sealed class Report
        {
            public readonly List<string> Errors = new();
            public readonly List<string> Notes = new();

            public bool Ok => Errors.Count == 0;

            public void Error(string message) => Errors.Add(message);
            public void Note(string message) => Notes.Add(message);

            public override string ToString()
            {
                var builder = new StringBuilder();
                foreach (var note in Notes) builder.AppendLine(note);
                foreach (var error in Errors) builder.AppendLine("ERROR: " + error);
                return builder.ToString().TrimEnd();
            }
        }

        // THE TWO ROOTS ARE PARAMETERS on the real overloads, and that is what makes any of this
        // testable: the default pair is persistentData and the project, and a test hands over two
        // temporary folders instead of writing into either.

        /// <summary> Copies the author's working copy into the project, stamping the builtin id. </summary>
        public static void Sync(BuiltinLevelBakeEntry entry, Report report)
            => Sync(entry, report, PathUtils.GetLevelDirectoryInfo(), ProjectLevelsPath);

        public static void Sync(BuiltinLevelBakeEntry entry, Report report,
            DirectoryInfo sourceRoot, string projectRoot)
        {
            if (!Validate(entry, report, out var sourceId, out var builtinId)) return;

            var source = new DirectoryInfo(Path.Combine(sourceRoot.FullName, sourceId.value.ToString()));
            if (source is not { Exists: true })
            {
                report.Error($"'{entry.Slug}': no folder at {source?.FullName}");
                return;
            }

            // Nothing in the game could ask for the passphrase: the editor offers to COPY a builtin
            // level rather than open it, and that branch runs before any prompt. So a protected level
            // is refused here rather than shipped unopenable.
            if (IsProtected(source))
            {
                report.Error($"'{entry.Slug}': the level is password-protected and cannot be shipped");
                return;
            }

            var destination = new DirectoryInfo(Path.Combine(projectRoot, entry.Slug));
            CopyFolder(source, destination, builtinId, report);
        }

        /// <summary> Copies the shipped level back out, restoring the author's own id. </summary>
        public static void Restore(BuiltinLevelBakeEntry entry, Report report)
            => Restore(entry, report, PathUtils.GetLevelDirectoryInfo(), ProjectLevelsPath);

        public static void Restore(BuiltinLevelBakeEntry entry, Report report,
            DirectoryInfo sourceRoot, string projectRoot)
        {
            if (!Validate(entry, report, out var sourceId, out _)) return;

            var source = new DirectoryInfo(Path.Combine(projectRoot, entry.Slug));
            if (!source.Exists)
            {
                report.Error($"'{entry.Slug}': nothing at {source.FullName} to restore");
                return;
            }

            var destination = new DirectoryInfo(Path.Combine(sourceRoot.FullName, sourceId.value.ToString()));
            CopyFolder(source, destination, sourceId, report);
        }

        /// <summary> Rewrites index.json from the entries that are shipped. </summary>
        public static string BuildIndexJson(IEnumerable<BuiltinLevelBakeEntry> entries)
            => BuildIndexJson(entries, ProjectLevelsPath);

        public static string BuildIndexJson(IEnumerable<BuiltinLevelBakeEntry> entries, string projectRoot)
        {
            var index = new BuiltinLevelIndex();

            foreach (var entry in entries)
            {
                if (entry == null || !entry.Include || string.IsNullOrWhiteSpace(entry.Slug)) continue;

                var folder = new DirectoryInfo(Path.Combine(projectRoot, entry.Slug));
                if (!folder.Exists) continue;

                index.Levels.Add(new BuiltinLevelEntry
                {
                    Slug = entry.Slug,
                    MetaFormat = ToWord(ResolveFormat(folder, FileNames.MetadataFileBaseName)),
                    LevelFormat = ToWord(ResolveFormat(folder, FileNames.LevelFileBaseName)),
                });
            }

            return BuiltinLevelIndex.Write(index);
        }

        // A slug names a folder inside the build and reads as a key in a report, so it is held to
        // what survives both.
        public static bool IsValidSlug(string slug)
            => !string.IsNullOrWhiteSpace(slug) && slug.All(IsSlugChar);

        private static bool IsSlugChar(char c)
            => c is >= 'a' and <= 'z' || c is >= 'A' and <= 'Z' || c is >= '0' and <= '9'
               || c == '-' || c == '_';

        private static bool Validate(BuiltinLevelBakeEntry entry, Report report,
            out LevelId sourceId, out LevelId builtinId)
        {
            sourceId = LevelId.Null;
            builtinId = LevelId.Null;

            if (entry == null)
            {
                report.Error("empty entry");
                return false;
            }

            if (!IsValidSlug(entry.Slug))
            {
                report.Error($"'{entry.Slug}' is not a usable slug (latin, digits, dash, underscore)");
                return false;
            }

            if (!entry.TryGetSourceLevelId(out sourceId))
            {
                report.Error($"'{entry.Slug}': source level id '{entry.SourceLevelIdRaw}' is not a guid");
                return false;
            }

            if (!entry.TryGetBuiltinLevelId(out builtinId))
            {
                report.Error($"'{entry.Slug}': builtin level id '{entry.BuiltinLevelIdRaw}' is not a guid");
                return false;
            }

            // The one a player would find rather than a build: one id for both means one stats file
            // for both, on the author's own machine first of all.
            if (sourceId.Equals(builtinId))
            {
                report.Error($"'{entry.Slug}': the two ids are the same, so the working copy and the " +
                             "shipped level would share one statistics file");
                return false;
            }

            return true;
        }

        private static void CopyFolder(DirectoryInfo source, DirectoryInfo destination,
            LevelId writtenId, Report report)
        {
            Directory.CreateDirectory(destination.FullName);

            var copied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var file in source.EnumerateFiles())
            {
                if (IsMeta(file)) continue;

                var target = Path.Combine(destination.FullName, file.Name);
                copied.Add(file.Name);

                if (IsMetadata(file.Name)) CopyMetadataWithId(file, target, writtenId, report);
                else File.Copy(file.FullName, target, overwrite: true);
            }

            report.Note($"{destination.Name}: {copied.Count} file(s)");

            foreach (var stale in destination.EnumerateFiles().ToArray())
            {
                if (IsMeta(stale) || copied.Contains(stale.Name)) continue;

                report.Note($"{destination.Name}: dropping {stale.Name}, gone from the level");
                DeleteStale(stale);
            }
        }

        // THE ONE FIELD THAT MOVES. Read as an envelope and written back as one rather than patched
        // as text, because the same code has to serve .bson - where there is no text to patch.
        private static void CopyMetadataWithId(FileInfo file, string target, LevelId writtenId,
            Report report)
        {
            var format = file.Extension.Equals(SerializationType.Bson.ToFileExtension(),
                StringComparison.OrdinalIgnoreCase)
                ? SerializationType.Bson
                : SerializationType.Json;

            try
            {
                var serialization = new SerializationService();
                var meta = serialization.DeserializeEnvelope<LevelMeta>(
                    File.ReadAllBytes(file.FullName), format);

                meta.LevelId = writtenId;
                File.WriteAllBytes(target, serialization.SerializeEnvelope(meta, format));
            }
            catch (Exception e)
            {
                report.Error($"can't rewrite {file.Name} ({e.Message})");
            }
        }

        private static void DeleteStale(FileInfo file)
        {
            var assetPath = ToAssetPath(file.FullName);

            // Inside the project a file has a .meta beside it, and only AssetDatabase removes both.
            if (assetPath != null) UnityEditor.AssetDatabase.DeleteAsset(assetPath);
            else file.Delete();
        }

        private static string ToAssetPath(string fullPath)
        {
            var project = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/');
            var normalized = Path.GetFullPath(fullPath).Replace('\\', '/');

            return normalized.StartsWith(project + "/", StringComparison.OrdinalIgnoreCase)
                ? normalized[(project.Length + 1)..]
                : null;
        }

        private static bool IsMeta(FileInfo file)
            => file.Extension.Equals(".meta", StringComparison.OrdinalIgnoreCase);

        private static bool IsMetadata(string fileName)
            => Path.GetFileNameWithoutExtension(fileName)
                .Equals(FileNames.MetadataFileBaseName, StringComparison.OrdinalIgnoreCase);

        private static bool IsProtected(DirectoryInfo folder)
            => folder.EnumerateFiles("*" + FileNames.EncryptedExtension).Any();

        private static SerializationType ResolveFormat(DirectoryInfo folder, string baseFileName)
        {
            var resolved = PathUtils.FindDataFile(folder, baseFileName);
            return resolved?.Format ?? SerializationType.Json;
        }

        private static string ToWord(SerializationType format)
            => format == SerializationType.Bson ? "bson" : "json";
    }
}
#endif
