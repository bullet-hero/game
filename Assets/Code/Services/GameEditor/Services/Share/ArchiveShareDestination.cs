using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.SDK.Models;
using BH.SDK.Publishing;
using BH.SDK.Services.Archive;
using BH.SDK.Services.Collections;
using BH.SDK.Services.LevelArchive;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Storage;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Services.Share
{
    // THE ONE DESTINATION EVERY SUBJECT HAS, and the only one a phone has: a file (or, for a level, a
    // folder) the author sends by whatever means they like. A level keeps every export mode it had on the
    // Dangerous tab, passwords included; a collection, and a single resource packed as a collection of
    // one, go out as a .zip or a .tar.gz.
    //
    // ITS CHECK IS THE "SHARING BY HAND" PROFILE (PublishProfile.CreateOpen), the loosest one: it asks for
    // no licence at all, since what the author hands to whom by hand is theirs to decide, and what is left
    // is the structural half of the report (a missing file, a broken closure). Errors still block; the
    // Workshop's licence rules belong to the Workshop destination alone.

    /// <summary> Sends a level, a collection or one resource as an archive. </summary>
    public sealed class ArchiveShareDestination : IShareDestination
    {
        private static readonly PublishProfile Profile = PublishProfile.CreateOpen();

        private readonly GameData _gameData;
        private readonly LevelArchiveService _archives;
        private readonly CollectionsService _collections;
        private readonly WorkshopPublishService _grading;
        private readonly FileSystemService _fileSystem;
        private readonly InteropReportView _interopReport;
        private readonly ILocalizedText _text;
        private readonly UserLogger _logger;

        public ArchiveShareDestination(GameData gameData, LevelArchiveService archives, CollectionsService collections,
            WorkshopPublishService grading, FileSystemService fileSystem, InteropReportView interopReport,
            ILocalizedText text, UserLogger logger)
        {
            _gameData = gameData;
            _archives = archives;
            _collections = collections;
            _grading = grading;
            _fileSystem = fileSystem;
            _interopReport = interopReport;
            _text = text;
            _logger = logger;
        }

        public string Id => "archive";
        public string NameKey => "editor_share_archive";
        public string DescriptionKey => "editor_share_archive-description";
        public string RunKey => "editor_share_export";

        public bool IsAvailable => _fileSystem.CanSaveFile;

        // A level's folder modes need a folder picker as well, which LevelArchiveService answers.
        public bool Supports(ShareSubject subject) => subject.Kind switch
        {
            ShareSubjectKind.Level => _archives.IsSupported,
            ShareSubjectKind.Collection => subject.Collection?.Content != null,
            _ => subject.Source != null,
        };

        public IShareSession Open(ShareSubject subject, VisualElement host) => subject.Kind == ShareSubjectKind.Level
            ? new LevelSession(this, host)
            : new CollectionSession(this, subject, host);

        // ONE KEY PER LevelExportMode, KEYED BY THE MODE rather than by its position. What an author sees
        // in which order is LevelExportModeExtensions.DisplayOrder, in the SDK beside the enum itself.
        private static string ExportModeKey(LevelExportMode mode) => mode switch
        {
            LevelExportMode.FolderProtectedLevel => "settings_level-settings_export-mode_folder-protected",
            LevelExportMode.TarGz => "settings_level-settings_export-mode_targz",
            LevelExportMode.TarGzProtected => "settings_level-settings_export-mode_targz-protected",
            LevelExportMode.Zip => "settings_level-settings_export-mode_zip",
            LevelExportMode.ZipProtected => "settings_level-settings_export-mode_zip-protected",
            LevelExportMode.ZipEncrypted => "settings_level-settings_export-mode_zip-encrypted",
            _ => "settings_level-settings_export-mode_folder",
        };

        // ==================== The level ====================

        private sealed class LevelSession : ShareSessionBase
        {
            private const string ReportName = "Level export";

            private readonly ArchiveShareDestination _owner;
            private readonly DropdownField _mode;
            private readonly TextField _passphrase;
            private readonly VisualElement _report;
            private PublishReadinessReport _last;
            private bool _graded;

            public LevelSession(ArchiveShareDestination owner, VisualElement host) : base(host, owner._text)
            {
                _owner = owner;

                var order = LevelExportModeExtensions.DisplayOrder;
                var choices = new List<string>(order.Count);
                foreach (var mode in order) choices.Add(Text.Get(ExportModeKey(mode)));

                _mode = Dropdown("editor_share_format", choices, 0);
                _mode.RegisterValueChangedCallback(_ => OnModeChanged());

                // Hidden rather than disabled outside the protected modes: a greyed field beside modes that
                // never use one reads as something the author has failed to fill in.
                _passphrase = Field("editor_share_passphrase", password: true);
                _passphrase.RegisterValueChangedCallback(_ => RaiseChanged());

                _report = Report();
                OnModeChanged();
                Grade();
            }

            private LevelExportMode Mode => LevelExportModeExtensions.FromIndex(_mode.index);

            public override bool CanRun => _graded && !_last.HasErrors && _owner._gameData.ValidLevel
                                           && (!Mode.IsProtected() || !string.IsNullOrEmpty(_passphrase.value));

            private void OnModeChanged()
            {
                _passphrase.style.display = Mode.IsProtected() ? DisplayStyle.Flex : DisplayStyle.None;
                RaiseChanged();
            }

            private void Grade()
            {
                if (!_owner._gameData.ValidLevel) return;
                _last = _owner._grading.AnalyzeLevel(Profile);
                _graded = true;
                FillReport(_report, _last);
                RaiseChanged();
            }

            public override async UniTask Run(Label status, VisualElement result, CancellationToken token)
            {
                if (!CanRun) return;

                var mode = Mode;
                var passphrase = mode.IsProtected() ? _passphrase.value : null;
                var gameData = _owner._gameData;

                var outcome = await _owner._archives.ExportAsync(gameData.Level, gameData.MetaInfo, mode,
                    passphrase?.ToCharArray(), token);

                if (outcome.WasCancelled)
                {
                    status.text = Text.Get("editor_archive_export-cancelled");
                    return;
                }

                if (!outcome.Succeeded)
                {
                    status.text = outcome.Error;
                    _owner._logger.Error(outcome.Error);
                    return;
                }

                status.text = outcome.Destination;
                _owner._logger.InfoKey("editor_archive_exported", outcome.Destination);

                if (outcome.Report == null || outcome.Report.IsClean)
                {
                    _owner._logger.InfoKey("editor_archive_lossless");
                    return;
                }

                _owner._logger.Warn(InteropTextService.Summary(outcome.Report, ReportName));
                _owner._interopReport.Open(outcome.Report, ReportName);
            }
        }

        // ==================== A collection, or one resource ====================

        // THE SAME FIVE ARCHIVE SHAPES A LEVEL HAS, minus the folder: encryption is a property of the
        // archive, not of what is in it, so a collection or a single theme is protected exactly the way a
        // level is. AES lives inside a zip only; OpenPGP wraps either container whole.
        private static readonly (ArchiveFormat Format, ArchiveProtection Protection, string Key)[] Shapes =
        {
            (ArchiveFormat.Zip, ArchiveProtection.None, "settings_level-settings_export-mode_zip"),
            (ArchiveFormat.Zip, ArchiveProtection.ZipAes256, "settings_level-settings_export-mode_zip-encrypted"),
            (ArchiveFormat.Zip, ArchiveProtection.OpenPgp, "settings_level-settings_export-mode_zip-protected"),
            (ArchiveFormat.TarGz, ArchiveProtection.None, "settings_level-settings_export-mode_targz"),
            (ArchiveFormat.TarGz, ArchiveProtection.OpenPgp, "settings_level-settings_export-mode_targz-protected"),
        };

        private sealed class CollectionSession : ShareSessionBase
        {
            private readonly ArchiveShareDestination _owner;
            private readonly ShareSubject _subject;
            private readonly DropdownField _format;
            private readonly TextField _passphrase;
            private readonly VisualElement _report;
            private CollectionContent _content;
            private PublishReadinessReport _last;
            private bool _graded;

            public CollectionSession(ArchiveShareDestination owner, ShareSubject subject, VisualElement host)
                : base(host, owner._text)
            {
                _owner = owner;
                _subject = subject;

                var choices = new List<string>(Shapes.Length);
                foreach (var shape in Shapes) choices.Add(Text.Get(shape.Key));
                _format = Dropdown("editor_share_format", choices, 0);
                _format.RegisterValueChangedCallback(_ => OnFormatChanged());

                _passphrase = Field("editor_share_passphrase", password: true);
                _passphrase.RegisterValueChangedCallback(_ => RaiseChanged());

                _report = Report();
                OnFormatChanged();
                Grade().Forget();
            }

            private (ArchiveFormat Format, ArchiveProtection Protection, string Key) Shape =>
                Shapes[Math.Max(0, Math.Min(_format.index, Shapes.Length - 1))];

            private bool Protected => Shape.Protection != ArchiveProtection.None;

            public override bool CanRun => _graded && _content != null && !_last.HasErrors
                                           && (!Protected || !string.IsNullOrEmpty(_passphrase.value));

            private void OnFormatChanged()
            {
                _passphrase.style.display = Protected ? DisplayStyle.Flex : DisplayStyle.None;
                RaiseChanged();
            }

            // A single resource is PACKED BEFORE IT IS GRADED: what is graded is the collection that will
            // actually be written, closure and credits included, rather than a guess at it.
            private async UniTaskVoid Grade()
            {
                var content = _subject.Kind == ShareSubjectKind.Collection
                    ? _subject.Collection.Content
                    : await _owner._collections.BuildSelection(_subject.Name, _subject.Collection?.Content?.Manifest,
                        _subject.Source, _subject.Credits, _subject.Store, new[] { _subject.Reference }, Lifetime);
                if (IsClosed) return;

                var report = await _owner._grading.AnalyzeCollection(content, Profile, Lifetime);
                if (IsClosed) return;

                _content = content;
                _last = report;
                _graded = true;
                FillReport(_report, _last);
                RaiseChanged();
            }

            // A ".tar.gz" and every ".gpg" are compound names, and a save dialog filters on ONE extension -
            // so the dialog is offered the inner name and appends the outer extension itself, exactly as the
            // level export does it.
            private UniTask<string> PickAsync(string name)
            {
                var title = Text.Get("editor_library_export-archive-title");
                var shape = Shape;
                var fileSystem = _owner._fileSystem;

                if (shape.Protection == ArchiveProtection.OpenPgp)
                    return fileSystem.SaveFileAsync(title,
                        name + (shape.Format == ArchiveFormat.Zip ? FileNames.ZipExtension : FileNames.TarGzExtension),
                        "gpg");
                return shape.Format == ArchiveFormat.Zip
                    ? fileSystem.SaveFileAsync(title, name, "zip")
                    : fileSystem.SaveFileAsync(title, name + ".tar", "gz");
            }

            public override async UniTask Run(Label status, VisualElement result, CancellationToken token)
            {
                if (!CanRun) return;

                var shape = Shape;
                var passphrase = Protected ? _passphrase.value.ToCharArray() : null;
                var name = _subject.Kind == ShareSubjectKind.Collection
                    ? CollectionsService.FolderName(_content.Manifest.CollectionId)
                    : FileNameOf(_subject.Name, "resource");

                var destination = await PickAsync(name);
                if (string.IsNullOrEmpty(destination))
                {
                    status.text = Text.Get("editor_archive_export-cancelled");
                    return;
                }

                try
                {
                    using var stream = PickedLocationStores.OpenWriteStream(destination);
                    if (stream == null) throw new IOException($"Could not write to '{destination}'.");

                    if (_subject.Kind == ShareSubjectKind.Collection)
                        await _owner._collections.ExportArchive(_subject.Collection, stream, shape.Format,
                            shape.Protection, passphrase, token);
                    else
                        await _owner._collections.PackArchive(_content, stream, shape.Format, shape.Protection,
                            passphrase, token);

                    status.text = destination;
                    _owner._logger.InfoKey("editor_share_saved", destination);
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    status.text = Text.Get("editor_library_export-failed", exception.Message);
                    _owner._logger.ErrorKey("editor_library_export-failed", exception.Message);
                }
            }
        }
    }
}
