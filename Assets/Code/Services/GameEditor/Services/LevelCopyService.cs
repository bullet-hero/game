using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.SDK.Models.SettingGroups;
using BH.Services.Root.Services;
using BH.Shared.Localization;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Services.GameEditor.Services
{
    // Turns a level the editor cannot open into a writable one (ILevelSource.IsWritable). A copy mints a NEW
    // LevelId: stats live in stats/<levelId>.json. Files come from the MODEL, not a directory listing
    // (ARCHIVE_HISTORY.md; Android has zip entries), and never File.Copy: reads go through UnityWebRequest.
    public class LevelCopyService
    {
        private readonly LevelLoaderService _levelLoader;
        private readonly LocalizationService _localization;
        private readonly LevelsCache _levelsCache;
        private readonly GeneralSettings _generalSettings;
        private readonly ILocalizedText _text;

        public LevelCopyService(LevelLoaderService levelLoader, LocalizationService localization,
            LevelsCache levelsCache, GeneralSettings generalSettings, ILocalizedText text)
        {
            _levelLoader = levelLoader;
            _localization = localization;
            _levelsCache = levelsCache;
            _generalSettings = generalSettings;
            _text = text;
        }

        private int Timeout => Mathf.Max(1, Mathf.RoundToInt(_generalSettings.ResourceWebTimeout));

        /// <summary> The copy, read and written but NOT opened: its two documents are the caller's to
        /// write, since opening it writes them through the editor instead. </summary>
        public readonly struct Copy
        {
            public readonly LevelMetaInfo MetaInfo;
            public readonly Level Level;

            public Copy(LevelMetaInfo metaInfo, Level level)
            {
                MetaInfo = metaInfo;
                Level = level;
            }

            public bool IsValid() => MetaInfo.IsValid() && Level != null;
        }

        /// <summary> Reads a level that cannot be edited and writes an editable copy of its files.
        /// The documents are not written here - see WriteDocumentsAsync. </summary>
        public async UniTask<Copy> CopyAsync(LevelMetaInfo source, CancellationToken token)
        {
            if (source.IsNotValid()) return default;

            var (level, _) = await _levelLoader.LoadLevel(source, token);
            if (level == null)
            {
                BHLogger.LogError<LevelCopyService>($"Can't read the level at {source.BaseLocation}");
                return default;
            }

            return await CopyAsync(source, level, token);
        }

        // The open level is copied FROM MEMORY (unsaved edits included; the open one keeps what was last
        // written) and cloned here, not by the caller: the copy is edited from then on, and the editor would
        // write into the Level still open.

        /// <summary> Writes an editable copy of a level that is already loaded. The documents are not
        /// written here - see WriteDocumentsAsync. </summary>
        public async UniTask<Copy> CopyAsync(LevelMetaInfo source, Level level, CancellationToken token)
        {
            if (source.IsNotValid() || level == null) return default;

            var copied = level.Copy();

            var meta = source.Meta.Copy();
            meta.LevelId = LevelId.NewId();
            meta.LevelName = NameOfCopy(source.Meta);

            var destination = PathUtils.GetLevelDirectoryInfo(meta.LevelId);
            destination.Create();

            await CopyResources(source, copied, meta, destination, token);
            await CopyAiContext(source.BaseLocation, destination, token);

            // The documents are written from the model right after this, so the copy is as new as
            // the clock says - inheriting the source's date would bury a fresh copy in a
            // newest-first list beside the level it was made from.
            return new Copy(new LevelMetaInfo(destination, meta, source.LevelFormat, source.MetaFormat,
                modifiedUtc: DateTime.UtcNow), copied);
        }

        /// <summary> Writes the two documents of a copy that is not being opened. </summary>
        public async UniTask WriteDocumentsAsync(Copy copy, CancellationToken token)
        {
            await _levelLoader.SaveMetaInfo(copy.MetaInfo.LevelDirectory, copy.MetaInfo.Meta,
                copy.MetaInfo.MetaFormat, token);
            await _levelLoader.SaveLevel(copy.MetaInfo.LevelDirectory, copy.Level,
                copy.MetaInfo.LevelFormat, token);
        }

        // The number is resolved against the names already in the browser, compared in the language
        // on screen - which is the same list and the same comparison the author is looking at.
        private BH.SDK.Models.Interfaces.Values.IString NameOfCopy(LevelMeta source)
        {
            var taken = new List<string>();
            foreach (var info in _levelsCache.List)
            {
                if (info.IsNotValid()) continue;
                taken.Add(_localization.Resolve(info.Meta.LevelName));
            }

            var number = LevelCopyNaming.ResolveFreeNumber(
                _localization.Resolve(source.LevelName), _text, taken);

            return LevelCopyNaming.Apply(source.LevelName, _text, number);
        }

        // EVERY FILE THE MODEL NAMES, and only those. A resource may list several sources as
        // fallbacks for one asset, and only the LevelPath ones live in the folder being copied -
        // an absolute path or a URL is not the level's to carry.
        private async UniTask CopyResources(LevelMetaInfo source, Level level, LevelMeta meta,
            DirectoryInfo destination, CancellationToken token)
        {
            var uris = new HashSet<string>();

            Collect(uris, meta.LevelLogo);

            foreach (var texture in level.Resources.Textures.Values) Collect(uris, texture);
            foreach (var font in level.Resources.Fonts.Values) Collect(uris, font);
            foreach (var audio in level.Resources.Audios.Values) Collect(uris, audio);

            foreach (var uri in uris)
            {
                token.ThrowIfCancellationRequested();
                await CopyOne(source.BaseLocation, uri, destination, token);
            }
        }

        private static void Collect(ISet<string> uris, Resource resource)
        {
            if (resource?.Sources == null) return;
            foreach (var key in resource.Sources) Collect(uris, key);
        }

        private static void Collect(ISet<string> uris, ResourceKey key)
        {
            if (key == null || key.UriType != ResourceUriType.LevelPath) return;
            if (string.IsNullOrWhiteSpace(key.Uri)) return;

            // A document is written from the model at the destination, never copied across.
            if (PathUtils.IsLevelDocument(key.Uri)) return;

            uris.Add(key.Uri);
        }

        // ai/ is not in the model, so it is copied only from a folder that can be listed; an APK or
        // StreamingAssets location cannot be.
        private static async UniTask CopyAiContext(string baseLocation, DirectoryInfo destination,
            CancellationToken token)
        {
            var folder = LocalFolderOf(baseLocation);
            if (folder == null)
            {
                BHLogger.Log<LevelCopyService>(
                    $"The AI context is not copied: {baseLocation} is not a folder");
                return;
            }

            var aiFolder = new DirectoryInfo(Path.Combine(folder, FileNames.AiDirectory));
            if (!aiFolder.Exists) return;

            var sizes = new List<KeyValuePair<string, long>>();
            foreach (var file in aiFolder.EnumerateFiles())
                sizes.Add(new KeyValuePair<string, long>(file.Name, file.Length));

            var names = AiFolderRules.SelectShareable(sizes);
            if (names.Count == 0) return;

            var target = Directory.CreateDirectory(Path.Combine(destination.FullName, FileNames.AiDirectory));
            foreach (var name in names)
            {
                token.ThrowIfCancellationRequested();
                var bytes = await File.ReadAllBytesAsync(Path.Combine(aiFolder.FullName, name), token);
                await File.WriteAllBytesAsync(Path.Combine(target.FullName, name), bytes, token);
            }
        }

        private static string LocalFolderOf(string baseLocation)
        {
            if (string.IsNullOrEmpty(baseLocation)) return null;

            var path = baseLocation;
            if (baseLocation.Contains("://"))
            {
                if (!Uri.TryCreate(baseLocation, UriKind.Absolute, out var uri) || !uri.IsFile) return null;
                path = uri.LocalPath;
            }

            return Directory.Exists(path) ? path : null;
        }

        private async UniTask CopyOne(string baseLocation, string uri, DirectoryInfo destination,
            CancellationToken token)
        {
            var sourceUri = ResourceUtils.CombineUri(baseLocation, uri);
            if (sourceUri == null) return;

            var bytes = await WebRequestUtils.LoadBytes(sourceUri, Timeout, token);
            if (bytes == null)
            {
                // One unreadable resource costs that resource, not the copy: the level still opens
                // and the author can see what is missing, which is more useful than no level at all.
                BHLogger.LogWarning<LevelCopyService>($"Can't copy '{uri}' from {baseLocation}");
                return;
            }

            var target = Path.Combine(destination.FullName, uri);
            var folder = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

            await File.WriteAllBytesAsync(target, bytes, token);
        }
    }
}