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
    // Moves a level folder between persistentData and the build, both directions, rewriting index.json.
    // Only metadata.* goes through the model (normalised on the FIRST Sync); the rest is copied byte for
    // byte, in place, never delete-then-recreate (.meta GUIDs). Why: Docs/Issues/BUILTIN_LEVELS_HISTORY.md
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

        // A list entry added with "+" copies the previous one, so a copy left unedited ships one level
        // twice and drops the level it was meant to be.

        /// <summary> Fails when two included entries share a slug or an id. </summary>
        public static bool CheckUnique(IEnumerable<BuiltinLevelBakeEntry> entries, Report report)
        {
            var slugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ids = new HashSet<Guid>();
            var ok = true;

            foreach (var entry in entries)
            {
                if (entry is not { Include: true }) continue;

                if (!string.IsNullOrWhiteSpace(entry.Slug) && !slugs.Add(entry.Slug))
                {
                    report.Error($"'{entry.Slug}': the slug is listed twice");
                    ok = false;
                }

                // Source == builtin inside one entry is Validate's error, not a duplicate.
                var sourceNew = ids.Add(entry.SourceLevelId);
                var builtinNew = entry.BuiltinLevelId == entry.SourceLevelId || ids.Add(entry.BuiltinLevelId);
                if (!sourceNew || !builtinNew)
                {
                    report.Error($"'{entry.Slug}': an id is already used by another entry");
                    ok = false;
                }
            }

            return ok;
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

            sourceId = new LevelId(entry.SourceLevelId);
            builtinId = new LevelId(entry.BuiltinLevelId);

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
        // as text, because the same code has to serve .blob - where there is no text to patch.
        private static void CopyMetadataWithId(FileInfo file, string target, LevelId writtenId,
            Report report)
        {
            var format = file.Extension.Equals(SerializationType.Blob.ToFileExtension(),
                StringComparison.OrdinalIgnoreCase)
                ? SerializationType.Blob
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
            => format == SerializationType.Blob ? "blob" : "json";
    }
}
#endif