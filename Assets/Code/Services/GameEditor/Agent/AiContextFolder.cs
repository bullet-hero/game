using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BH.Core.Services;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.Services.Shared.Agent;
using UniRx;

namespace BH.Services.GameEditor.Agent
{
    // A file beside the level, never an operation: nothing here is undoable, and nothing creates the folder
    // except a write with something in it. The caller takes the busy slot; AiFolderRules decides every name.

    /// <summary> A level's <c>ai/</c> folder on disk: the context files the AI writes and the manifest the
    /// author's share toggle writes. <see cref="Changed"/> tells the metadata tab to look again. </summary>
    public sealed class AiContextFolder : IDisposable
    {
        private static readonly UTF8Encoding Utf8NoBom = new(false);

        private readonly Subject<Unit> _changed = new();

        /// <summary> Fires after anything here wrote the folder. </summary>
        public IObservable<Unit> Changed => _changed;

        public void NotifyChanged() => _changed.OnNext(Unit.Default);

        public void Dispose() => _changed.Dispose();

        /// <summary> The <c>ai/</c> folder of a level folder. </summary>
        public static string DirectoryOf(string levelFolder) => Path.Combine(levelFolder, FileNames.AiDirectory);

        public static bool Exists(string levelFolder)
            => !string.IsNullOrEmpty(levelFolder) && Directory.Exists(DirectoryOf(levelFolder));

        /// <summary> The manifest's <c>share</c>; null when there is no readable manifest, which the archive
        /// builder treats as "keep it at home". </summary>
        public static bool? ReadShare(string levelFolder)
        {
            if (!Exists(levelFolder)) return null;

            var path = Path.Combine(DirectoryOf(levelFolder), FileNames.AiManifestFile);
            if (!File.Exists(path) || new FileInfo(path).Length > AgentRules.MaxContextFileBytes) return null;

            return AiFolderManifest.TryParse(File.ReadAllText(path, Encoding.UTF8), out var manifest, out _)
                ? manifest.Share
                : (bool?)null;
        }

        /// <summary> Writes the manifest with this <c>share</c>, keeping the folder's other files. </summary>
        public static void WriteShare(string levelFolder, bool share)
        {
            var manifest = new AiFolderManifest { Share = share };
            FileLoaderService.WriteTextAtomic(Path.Combine(DirectoryOf(levelFolder), FileNames.AiManifestFile),
                manifest.ToJson());
        }

        /// <summary> Every file directly inside <c>ai/</c> with its size, in ordinal name order. </summary>
        public static List<KeyValuePair<string, long>> ListFiles(string levelFolder)
        {
            var files = new List<KeyValuePair<string, long>>();
            if (!Exists(levelFolder)) return files;

            foreach (var file in new DirectoryInfo(DirectoryOf(levelFolder)).EnumerateFiles())
                files.Add(new KeyValuePair<string, long>(file.Name, file.Length));

            files.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));
            return files;
        }

        /// <summary> A file's text, or null when it does not exist. A bad name is <c>invalid_params</c>, a
        /// file over the size limit <c>refused</c>. </summary>
        public static string ReadText(string levelFolder, string name)
        {
            CheckName(name);
            if (!Exists(levelFolder)) return null;

            var path = Path.Combine(DirectoryOf(levelFolder), name);
            if (!File.Exists(path)) return null;

            var size = AiFolderRules.CheckSize(new FileInfo(path).Length);
            if (size != null) throw new AgentException(AgentErrorCode.Refused, $"{name} cannot be read: {size}.");

            return File.ReadAllText(path, Encoding.UTF8);
        }

        /// <summary> Writes one context file whole. The first write also creates <c>ai/</c> and its default
        /// manifest. Refusals: a bad name or empty text <c>invalid_params</c>, the manifest <c>forbidden</c>,
        /// a full folder <c>refused</c>. </summary>
        public static AiContextWrite Write(string levelFolder, string name, string text)
        {
            CheckName(name);
            if (name == FileNames.AiManifestFile)
                throw new AgentException(AgentErrorCode.Forbidden,
                    $"{FileNames.AiManifestFile} is the author's choice whether the folder travels with the level; " +
                    "it is set in the level's metadata, not by the AI.");

            if (string.IsNullOrWhiteSpace(text))
                throw new AgentException(AgentErrorCode.InvalidParams,
                    "The text is empty; a context file is never written empty and the AI may not delete one.");

            var bytes = Utf8NoBom.GetBytes(text);
            var size = AiFolderRules.CheckSize(bytes.Length);
            if (size != null) throw new AgentException(AgentErrorCode.InvalidParams, $"{name}: {size}.");

            var folderCreated = !Exists(levelFolder);
            var manifest = folderCreated ? new AiFolderManifest().ToJson() : null;
            var path = Path.Combine(DirectoryOf(levelFolder), name);
            var created = !File.Exists(path);

            var total = (long)bytes.Length + (manifest == null ? 0 : Utf8NoBom.GetByteCount(manifest));
            foreach (var file in ListFiles(levelFolder))
                if (file.Key != name) total += file.Value;

            var folder = AiFolderRules.CheckFolder(total);
            if (folder != null)
                throw new AgentException(AgentErrorCode.Refused, $"{name} does not fit: {folder}.",
                    new AgentErrorData { Reason = "folder full" });

            // The file first: a manifest left alone would be a folder with nothing in it.
            FileLoaderService.WriteTextAtomic(path, text);
            if (manifest != null)
                FileLoaderService.WriteTextAtomic(Path.Combine(DirectoryOf(levelFolder), FileNames.AiManifestFile),
                    manifest);

            return new AiContextWrite(bytes.Length, created, folderCreated);
        }

        private static void CheckName(string name)
        {
            var error = AiFolderRules.CheckName(name);
            if (error != null) throw new AgentException(AgentErrorCode.InvalidParams, $"file: {error}.");
        }
    }

    /// <summary> What one <see cref="AiContextFolder.Write"/> did. </summary>
    public readonly struct AiContextWrite
    {
        public readonly long Bytes;
        public readonly bool Created;
        public readonly bool FolderCreated;

        public AiContextWrite(long bytes, bool created, bool folderCreated)
        {
            Bytes = bytes;
            Created = created;
            FolderCreated = folderCreated;
        }
    }
}
