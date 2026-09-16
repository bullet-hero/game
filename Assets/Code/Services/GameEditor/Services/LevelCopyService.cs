using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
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
    // TURNS A LEVEL THE EDITOR CANNOT OPEN INTO ONE IT CAN. Today that is a level the game ships;
    // the day a workshop folder appears it is that too, because the decision is made on
    // ILevelSource.IsWritable rather than on anything builtin-shaped.
    //
    // A COPY MINTS A NEW LevelId, and that is not tidiness: statistics live in stats/<levelId>.json,
    // so a copy sharing the original's id would file its runs against the original - and the copy is
    // editable, so a player could strip one bare, clear it in seconds and have it counted against the
    // level the game shipped. The same reasoning as LevelArchiveGenerator's own minting.
    //
    // WHICH FILES ARE COPIED COMES FROM THE MODEL, never from a directory listing - the rule
    // docs/issues/ARCHIVE_HISTORY.md already states for packaging. A listing cannot work here anyway:
    // on Android the source is a set of zip entries with no directory to walk.
    //
    // NEVER File.Copy. The source may have no filesystem behind it at all, so every read goes through
    // UnityWebRequest - which works on every platform and in every packaging - and every write goes
    // through File.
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

        // THE LEVEL ALREADY IN MEMORY IS COPIED FROM MEMORY, never re-read, and that is what makes
        // the Dangerous Zone's own entry point a "save a copy" rather than a duplicate of the file:
        // the copy carries the state the author is looking at, unsaved edits included, while the
        // level that stays open keeps whatever was last written to it. The same split every Save As
        // makes.
        //
        // THE MODEL IS CLONED HERE rather than by the caller. The copy is written, opened and edited
        // from that moment on, so a caller handing its own live Level in would find the editor
        // writing into the level it still has open - and one clone of a model is nothing beside the
        // resource files this then copies.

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