using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Publishing;
using BH.SDK.Serialization;
using BH.SDK.Services.Archive;
using BH.SDK.Services.Collections;
using BH.SDK.Services.Content;
using BH.SDK.Services.LevelArchive;
using BH.SDK.Versions;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Steam;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Services.GameEditor.Services
{
    // THE HOST HALF OF A WORKSHOP UPLOAD: everything that is not Steam. It grades the content against a
    // profile, STAGES a clean copy of it into a folder of its own - never the live one, which can hold
    // backups, files nothing references and absolute-path media from somewhere else on the disk - and
    // hands Specifics.Steam a request through SteamWorkshopPublisher. Finding the item to update, tags,
    // the upload itself and the legal agreement are that side's business.
    //
    // THE STAGING FOLDER IS CLEARED BEFORE AND AFTER, and lives under temporaryCachePath: Steam copies the
    // content during SubmitAsync, so nothing needs it afterwards, and a folder left from a failed run must
    // not be uploaded by the next one.
    //
    // THE CALLER HOLDS THE BUSY SLOT for the whole call, as every write in this assembly does.

    /// <summary> Prepares and publishes levels and collections to the Steam Workshop. </summary>
    public sealed class WorkshopPublishService
    {
        private const string StagingFolder = "workshop-staging";
        private const long MaxPreviewBytes = 1024 * 1024;

        private readonly GameData _gameData;
        private readonly CollectionsService _collections;
        private readonly LocalizationService _localization;
        private readonly SerializationService _serialization = new();

        public WorkshopPublishService(GameData gameData, CollectionsService collections, LocalizationService localization)
        {
            _gameData = gameData;
            _collections = collections;
            _localization = localization;
        }

        /// <summary> Whether this build can publish at all. </summary>
        public bool IsAvailable => SteamWorkshopPublisher.IsAvailable;

        /// <summary> The first language the author's setting asks for: English, or the device's own. </summary>
        private string PublishLanguageFirst()
            => _gameData.Settings.GameEditor.Publishing.Language == PublishLanguage.System
                ? LocalizationService.SystemLanguageCode()
                : WorkshopText.English;

        /// <summary> The languages a Workshop item's text is looked for in, in order (WorkshopText). </summary>
        public List<string> LanguageOrder()
            => WorkshopText.Order(PublishLanguageFirst(), _localization.Current);

        /// <summary> The title and description an item goes up with, the language they were taken in
        /// (null for a text that is not localized) and why earlier languages were passed over. The
        /// description is looked for in the title's language first, so the two do not disagree. </summary>
        public (string Title, string Description, string Language, List<string> Notes) TextOf(IString name,
            IString description)
        {
            var order = LanguageOrder();
            var notes = new List<string>();
            var title = WorkshopText.Pick(name, order, out var language, notes);

            var descriptionOrder = language == null ? order : WorkshopText.Order(language, null);
            if (language != null) descriptionOrder.AddRange(order);
            var text = WorkshopText.Pick(description, descriptionOrder, out _, null);
            return (title, text, language, notes);
        }

        /// <summary> What the open level goes up with. </summary>
        public (string Title, string Description, string Language, List<string> Notes) LevelText()
            => TextOf(_gameData.MetaInfo.Meta.LevelName, _gameData.MetaInfo.Meta.LevelDescription);

        /// <summary> What a collection goes up with. </summary>
        public (string Title, string Description, string Language, List<string> Notes) CollectionText(
            CollectionContent content) => TextOf(content.Manifest.Name, content.Manifest.Description);

        /// <summary> Every service profile an author may grade against, the Workshop's own first. </summary>
        public static IReadOnlyList<PublishProfile> Profiles { get; } = new[]
        {
            PublishProfile.CreateWorkshop(),
            PublishProfile.CreateStandard(),
            PublishProfile.CreateStrict(),
            PublishProfile.CreateOpen(),
        };

        /// <summary> Grades the open level; the level file is included, so coverage is checked too. </summary>
        public PublishReadinessReport AnalyzeLevel(PublishProfile profile)
            => new PublishReadinessAnalyzer().Analyze(_gameData.MetaInfo.Meta, profile, _gameData.Level, DateTime.UtcNow);

        /// <summary> Grades a collection as it sits on disk. </summary>
        public UniTask<PublishReadinessReport> AnalyzeCollection(CollectionEntry entry, PublishProfile profile,
            CancellationToken token = default) => AnalyzeCollection(entry.Content, profile, token);

        /// <summary> Grades a collection held in any store - a folder, or one built in memory for an archive. </summary>
        public async UniTask<PublishReadinessReport> AnalyzeCollection(CollectionContent content, PublishProfile profile,
            CancellationToken token = default)
        {
            var files = new HashSet<string>(await content.Store.ListAsync(string.Empty, token), StringComparer.Ordinal);
            long bytes = 0;
            foreach (var path in files) bytes += await content.Store.GetLengthAsync(path, token);

            return new CollectionReadinessAnalyzer().Analyze(content.Manifest, content.Resources, profile, files,
                bytes, DateTime.UtcNow);
        }

        /// <summary> Publishes the open level - created, or updated when this author already published it. </summary>
        public async UniTask<WorkshopPublishResult> PublishLevel(WorkshopVisibility visibility, string changeLog,
            WorkshopContentDescriptors descriptors, IProgress<float> progress, CancellationToken token = default)
        {
            var info = _gameData.MetaInfo;
            if (info.LevelProtected)
                return WorkshopPublishResult.Failed(WorkshopFailure.Protected,
                    "A protected level cannot be published to the Workshop.");

            var meta = info.Meta;
            var staging = PrepareStaging(meta.LevelId.value.ToString("D"));
            try
            {
                var source = new DirectoryContentStore(info.LevelDirectory, "level");
                var plan = await LevelArchiveBuilder.BuildAsync(_gameData.Level, meta, source, token);
                var options = new LevelArchiveOptions { LevelFormat = info.LevelFormat, MetaFormat = info.MetaFormat };
                await LevelArchiveWriter.WriteFolderAsync(plan, source, new DirectoryContentStore(staging), _serialization,
                    options, null, token);

                var request = new WorkshopPublishRequest
                {
                    Bhid = meta.LevelId.value.ToString("D"),
                    Content = WorkshopItemContent.Level,
                    ContentFolder = staging.FullName,
                    PreviewFile = PreviewOf(meta.LevelLogo.UriType == ResourceUriType.LevelPath
                        ? Path.Combine(info.LevelDirectory.FullName, meta.LevelLogo.Uri)
                        : null),
                    ChangeLog = changeLog ?? string.Empty,
                    Visibility = visibility,
                    Generation = LevelGenerations.Required(),
                    Descriptors = descriptors,
                };
                Describe(request, LevelText());

                return await SteamWorkshopPublisher.PublishAsync(request, progress, token);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                BHLogger.LogError<WorkshopPublishService>($"Staging the level failed: {exception}");
                return WorkshopPublishResult.Failed(WorkshopFailure.Staging, exception.Message);
            }
            finally
            {
                ClearStaging(staging);
            }
        }

        /// <summary> Publishes a collection - created, or updated when this author already published it. </summary>
        public async UniTask<WorkshopPublishResult> PublishCollection(CollectionEntry entry, WorkshopVisibility visibility,
            string changeLog, WorkshopContentDescriptors descriptors, IProgress<float> progress,
            CancellationToken token = default)
        {
            var content = entry.Content;
            if (!CarriesOwnContent(content))
                return WorkshopPublishResult.Failed(WorkshopFailure.MediaOnly,
                    "A collection of textures, fonts and audio alone cannot be published to the Workshop.");

            var bhid = CollectionsService.FolderName(content.Manifest.CollectionId);
            var staging = PrepareStaging(bhid);
            try
            {
                var media = new List<ArchiveEntrySource>();
                foreach (var path in CollectionWriter.MediaPathsOf(content))
                    if (await content.Store.ExistsAsync(path, token))
                        media.Add(ArchiveEntrySource.FromStore(path, content.Store));

                var target = new DirectoryContentStore(staging);
                await CollectionWriter.WriteAsync(target, content, media, _serialization, content.Format, token);

                var cover = Path.Combine(entry.Directory.FullName, SDK.Models.FileNames.CoverFileName);
                var request = new WorkshopPublishRequest
                {
                    Bhid = bhid,
                    Content = WorkshopItemContent.Collection,
                    ContentFolder = staging.FullName,
                    PreviewFile = PreviewOf(cover),
                    ChangeLog = changeLog ?? string.Empty,
                    Visibility = visibility,
                    Generation = ModelGenerations.Current,
                    ContentKinds = ContentKindsOf(content),
                    Descriptors = descriptors,
                };
                Describe(request, CollectionText(content));

                return await SteamWorkshopPublisher.PublishAsync(request, progress, token);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                BHLogger.LogError<WorkshopPublishService>($"Staging the collection failed: {exception}");
                return WorkshopPublishResult.Failed(WorkshopFailure.Staging, exception.Message);
            }
            finally
            {
                ClearStaging(staging);
            }
        }

        private static void Describe(WorkshopPublishRequest request,
            (string Title, string Description, string Language, List<string> Notes) text)
        {
            request.Title = text.Title;
            request.Description = text.Description;
            BHLogger.Log<WorkshopPublishService>($"Workshop text taken in '{text.Language ?? "as written"}'" +
                (text.Notes.Count > 0 ? ": " + string.Join("; ", text.Notes) : "."));
        }

        /// <summary> Opens a published item's page in the Steam overlay, where the legal agreement is. </summary>
        public void OpenItemPage(ulong fileId) => SteamWorkshopPublisher.OpenItemPage?.Invoke(fileId);

        /// <summary> The tag names of the families a collection carries. Media (textures, fonts, audio)
        /// is not a Workshop family: it goes up only as what these use, never on its own. </summary>
        public static List<string> ContentKindsOf(CollectionContent content)
        {
            var kinds = new List<string>();
            var r = content.Resources;
            if (r.Prefabs.Count > 0) kinds.Add("prefabs");
            if (r.Themes.Count > 0) kinds.Add("themes");
            if (r.CompositeShapes.Count > 0) kinds.Add("shapes");
            if (r.Effects.Count > 0) kinds.Add("effects");
            return kinds;
        }

        /// <summary> Whether a collection may go to the Workshop: it has to carry a family of its own,
        /// since a collection of media alone is refused. </summary>
        public static bool CarriesOwnContent(CollectionContent content) => ContentKindsOf(content).Count > 0;

        // A preview Steam refuses fails the whole submit, so one that is missing or too large is left
        // out instead: the item goes up without a picture, and the author can add one later.
        private static string PreviewOf(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            return new FileInfo(path).Length <= MaxPreviewBytes ? path : null;
        }

        private static DirectoryInfo PrepareStaging(string bhid)
        {
            var directory = new DirectoryInfo(Path.Combine(Application.temporaryCachePath, StagingFolder, bhid));
            ClearStaging(directory);
            directory.Create();
            return directory;
        }

        private static void ClearStaging(DirectoryInfo directory)
        {
            try
            {
                directory.Refresh();
                if (directory.Exists) directory.Delete(recursive: true);
            }
            catch (IOException exception)
            {
                BHLogger.LogWarning<WorkshopPublishService>($"Could not clear {directory.FullName}: {exception.Message}");
            }
        }
    }
}
