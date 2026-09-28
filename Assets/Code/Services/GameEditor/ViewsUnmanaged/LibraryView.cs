using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Collections;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Publishing;
using BH.SDK.Services.Archive;
using BH.SDK.Services.Collections;
using BH.SDK.Services.Content;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.Root.Services;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Steam;
using BH.Services.Shared.Storage;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // THE LIBRARY TAB of the editor's home screen: everything this device can import into a level,
    // without a level open. A second, narrow column of KINDS sits beside the screen's own navigation -
    // Collections, then the four data kinds, then the three file kinds - and the list to the right shows
    // that kind from every source at once, the personal library and every collection, filtered by the
    // same kind of source chips the level browser has.
    //
    // BUILT IN CODE INSIDE AN EMPTY HOST (`library-view`), because every part of it is a list whose rows
    // are known only at runtime; the uxml holds the tab and nothing else.
    //
    // COLLECTIONS ARE WHERE THE WRITING HAPPENS. A kind page only reads and copies ("to collection"),
    // and deletes from a writable root; a collection's own page edits its manifest, archives it, and
    // publishes it where the build can. The player's own collections are writable, a subscribed one is
    // not - "copy to my collection" is how one is edited, and the copy is a separate collection.
    //
    // EVERY WRITE TAKES THE BUSY SLOT, the rows' buttons being pooled-by-rebuild and having no fixed
    // button a BusyButtonView could grey.

    /// <summary> The editor home screen's Library tab. </summary>
    public sealed class LibraryView : View
    {
        private enum Page { Collections, Prefabs, Themes, Shapes, Effects, Textures, Fonts, Audio }

        private readonly CollectionsService _collections;
        private readonly PrefabLibraryService _prefabs;
        private readonly ThemeLibraryService _themes;
        private readonly ShapeLibraryService _shapes;
        private readonly EffectLibraryService _effects;
        private readonly WorkshopPublishService _publish;
        private readonly FileSystemService _fileSystem;
        private readonly DangerousActionView _dangerous;
        private readonly BusyGateService _busy;
        private readonly ILocalizedText _text;
        private readonly LocalizationService _localization;
        private readonly UserLogger _logger;

        private readonly Dictionary<Page, Button> _kindButtons = new();
        private readonly Label _title;
        private readonly VisualElement _toolbar;
        private readonly VisualElement _chips;
        private readonly ScrollView _rows;

        private readonly CompositeDisposable _disposables = new(8);
        private readonly HashSet<string> _hiddenSources = new();

        private Page _page = Page.Collections;
        private CollectionEntry _open;
        private string _copyTarget;
        private PublishProfile _profile = WorkshopPublishService.Profiles[0];

        public LibraryView(CollectionsService collections, PrefabLibraryService prefabs, ThemeLibraryService themes,
            ShapeLibraryService shapes, EffectLibraryService effects, WorkshopPublishService publish,
            FileSystemService fileSystem, DangerousActionView dangerous, BusyGateService busy, ILocalizedText text,
            LocalizationService localization, UserLogger logger, VisualElement root) : base(root)
        {
            _collections = collections;
            _prefabs = prefabs;
            _themes = themes;
            _shapes = shapes;
            _effects = effects;
            _publish = publish;
            _fileSystem = fileSystem;
            _dangerous = dangerous;
            _busy = busy;
            _text = text;
            _localization = localization;
            _logger = logger;

            // Below the markup's own header (title + hint): the kind column and the list, side by side.
            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            Root.Add(body);

            var kinds = new ScrollView(ScrollViewMode.Vertical);
            kinds.AddToClassList("scrollview1");
            kinds.style.width = Length.Percent(18);
            kinds.style.flexShrink = 0;
            body.Add(kinds);

            AddKind(kinds, Page.Collections);
            AddDivider(kinds);
            AddKind(kinds, Page.Prefabs);
            AddKind(kinds, Page.Themes);
            AddKind(kinds, Page.Shapes);
            AddKind(kinds, Page.Effects);
            AddDivider(kinds);
            AddKind(kinds, Page.Textures);
            AddKind(kinds, Page.Fonts);
            AddKind(kinds, Page.Audio);

            var content = new VisualElement();
            content.style.flexGrow = 1;
            content.style.flexShrink = 1;
            body.Add(content);

            _title = new Label();
            _title.AddToClassList("text1");
            _title.style.unityTextAlign = UnityEngine.TextAnchor.MiddleCenter;
            content.Add(_title);

            _toolbar = Row();
            _toolbar.style.flexWrap = Wrap.Wrap;
            _toolbar.style.justifyContent = Justify.Center;
            content.Add(_toolbar);

            _chips = Row();
            _chips.style.flexWrap = Wrap.Wrap;
            _chips.style.justifyContent = Justify.Center;
            content.Add(_chips);

            _rows = new ScrollView(ScrollViewMode.Vertical);
            _rows.AddToClassList("scrollview1");
            _rows.style.flexGrow = 1;
            content.Add(_rows);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _collections.EntriesUpdated.Subscribe(_ => Rebuild()).AddTo(_disposables);
            _text.LanguageChanged.Subscribe(_ => Rebuild()).AddTo(_disposables);
            _prefabs.EntriesUpdated.Subscribe(_ => RebuildIf(Page.Prefabs)).AddTo(_disposables);
            _themes.EntriesUpdated.Subscribe(_ => RebuildIf(Page.Themes)).AddTo(_disposables);
            _shapes.EntriesUpdated.Subscribe(_ => RebuildIf(Page.Shapes)).AddTo(_disposables);
            _effects.EntriesUpdated.Subscribe(_ => RebuildIf(Page.Effects)).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh().Forget();
        }

        // ==================== Structure ====================

        private void AddKind(VisualElement parent, Page page)
        {
            var button = new Button(() => Open(page)) { text = _text.Get(KindKey(page)) };
            button.AddToClassList("btn-check1");
            parent.Add(button);
            _kindButtons[page] = button;
        }

        private static void AddDivider(VisualElement parent)
        {
            var border = new VisualElement();
            border.AddToClassList("border-horizontal1");
            var line = new VisualElement();
            line.AddToClassList("border-line-horizontal1");
            border.Add(line);
            parent.Add(border);
        }

        private static string KindKey(Page page) => page switch
        {
            Page.Collections => "editor_library_kind-collections",
            Page.Prefabs => "editor_library_kind-prefabs",
            Page.Themes => "editor_library_kind-themes",
            Page.Shapes => "editor_library_kind-shapes",
            Page.Effects => "editor_library_kind-effects",
            Page.Textures => "editor_library_kind-textures",
            Page.Fonts => "editor_library_kind-fonts",
            _ => "editor_library_kind-audio",
        };

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            return row;
        }

        private Button ToolButton(VisualElement parent, string key, Action onClick, bool enabled = true)
        {
            var button = new Button(onClick) { text = _text.Get(key) };
            button.AddToClassList("btn1");
            button.SetEnabled(enabled);
            parent.Add(button);
            return button;
        }

        private VisualElement ListRow(string name, string detail)
        {
            var row = Row();
            row.AddToClassList("container1");

            var label = new Label(name);
            label.AddToClassList("text1");
            label.AddToClassList("runtime-text");
            label.style.flexGrow = 1;
            label.style.flexShrink = 1;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            row.Add(label);

            if (!string.IsNullOrEmpty(detail))
            {
                var info = new Label(detail);
                info.AddToClassList("text1");
                info.AddToClassList("runtime-text");
                info.style.flexShrink = 0;
                row.Add(info);
            }

            _rows.Add(row);
            return row;
        }

        private Button RowButton(VisualElement row, string key, Action onClick)
        {
            var button = new Button(onClick) { text = _text.Get(key) };
            button.AddToClassList("btn1");
            button.AddToClassList("btn1--item");
            row.Add(button);
            return button;
        }

        private void Open(Page page)
        {
            _page = page;
            _open = null;
            _hiddenSources.Clear();
            Rebuild();
        }

        private void RebuildIf(Page page)
        {
            if (_page == page && _open == null) Rebuild();
        }

        private async UniTaskVoid Refresh()
        {
            await _collections.Fetch();
            await UniTask.WhenAll(_prefabs.Fetch(), _themes.Fetch(), _shapes.Fetch(), _effects.Fetch());
            Rebuild();
        }

        private void Rebuild()
        {
            foreach (var pair in _kindButtons)
            {
                pair.Value.text = _text.Get(KindKey(pair.Key));
                pair.Value.SetCheckedPseudoState(pair.Key == _page);
            }

            _toolbar.Clear();
            _chips.Clear();
            _rows.Clear();

            if (_open != null)
            {
                BuildCollection(_open);
                return;
            }

            _title.text = _text.Get(KindKey(_page));
            switch (_page)
            {
                case Page.Collections: BuildCollections(); break;
                case Page.Prefabs: BuildDataKind(_prefabs, prefab => prefab.Root?.Name, prefab => ResourceRef.Of(prefab.PrefabId)); break;
                case Page.Themes: BuildDataKind(_themes, theme => theme.Name, theme => ResourceRef.Of(theme.ThemeId)); break;
                case Page.Shapes: BuildDataKind(_shapes, shape => shape.ShapeName, shape => ResourceRef.Of(shape.ShapeId)); break;
                case Page.Effects: BuildDataKind(_effects, effect => effect.Name, effect => ResourceRef.Of(effect.EffectId)); break;
                case Page.Textures: BuildFileKind(ResourceType.Texture); break;
                case Page.Fonts: BuildFileKind(ResourceType.Font); break;
                case Page.Audio: BuildFileKind(ResourceType.Audio); break;
            }
        }

        // ==================== Source chips ====================

        private void BuildChips(IEnumerable<string> sources)
        {
            var list = sources.Distinct().ToList();
            if (list.Count < 2) return; // one source needs no filter

            foreach (var source in list)
            {
                var id = source;
                var chip = new Toggle(_text.GetOr("editor_library-source_" + id, id)) { value = !_hiddenSources.Contains(id) };
                chip.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue) _hiddenSources.Remove(id);
                    else if (_hiddenSources.Count + 1 < list.Count) _hiddenSources.Add(id);
                    else chip.SetValueWithoutNotify(true); // the last one on stays on

                    Rebuild();
                });
                _chips.Add(chip);
            }
        }

        private string NameOf(CollectionEntry entry)
        {
            var name = entry.Content != null ? _localization.Resolve(entry.Content.Manifest.Name) : null;
            return string.IsNullOrWhiteSpace(name) ? entry.Directory.Name : name;
        }

        private string SourceLabel(string rootId) => _text.GetOr("editor_library-source_" + rootId, rootId);

        // ==================== Collections page ====================

        private void BuildCollections()
        {
            ToolButton(_toolbar, "editor_library_new-collection", () => CreateCollection().Forget());
            ToolButton(_toolbar, "editor_library_import-archive", () => ImportArchive().Forget(), _fileSystem.CanPickFile);
            ToolButton(_toolbar, "editor_library_refresh", () => Refresh().Forget());

            BuildChips(_collections.Entries.Select(entry => entry.SourceId));

            foreach (var entry in _collections.Entries)
            {
                if (_hiddenSources.Contains(entry.SourceId)) continue;

                var detail = entry.Content == null
                    ? _text.Get("editor_library_unreadable", entry.Result.ToString())
                    : _text.Get("editor_library_collection-detail", SourceLabel(entry.SourceId), ResourceRows.Count(entry.Content.Resources));
                var row = ListRow(NameOf(entry), detail);

                var target = entry;
                if (entry.Content != null)
                    RowButton(row, "editor_library_open", () => { _open = target; Rebuild(); });
                if (entry.IsWritable)
                    RowButton(row, "editor_library_delete", () => DeleteCollection(target));
            }

            if (_collections.Entries.Count == 0) ListRow(_text.Get("editor_library_no-collections"), null);
        }

        private async UniTaskVoid CreateCollection()
        {
            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                var entry = await _collections.Create(_text.Get("editor_library_new-collection-name"));
                _open = entry;
                Rebuild();
            }
        }

        private void DeleteCollection(CollectionEntry entry)
        {
            _dangerous.Open(_text.Get("editor_library_delete-collection-confirm", NameOf(entry)), () =>
            {
                if (!_busy.TryEnter(out var slot)) return;
                using (slot)
                {
                    _collections.Delete(entry);
                    if (_open == entry) _open = null;
                }

                Rebuild();
            });
        }

        private async UniTaskVoid ImportArchive()
        {
            var path = await _fileSystem.OpenFileAsync(_text.Get("editor_library_import-archive-title"), "zip,gz,tar");
            if (string.IsNullOrEmpty(path)) return;
            await ImportArchive(path, replace: false);
        }

        private async UniTask ImportArchive(string path, bool replace)
        {
            if (!_busy.TryEnter(out var slot)) return;

            CollectionsService.ImportOutcome outcome;
            CollectionArchiveResult result;
            CollectionEntry entry;
            using (slot)
            {
                using var stream = PickedLocationStores.OpenReadStream(path);
                if (stream == null)
                {
                    _logger.ErrorKey("editor_library_import-unreadable");
                    return;
                }

                (outcome, result, entry) = await _collections.ImportArchive(stream, replace);
            }

            switch (outcome)
            {
                case CollectionsService.ImportOutcome.Imported:
                    _logger.InfoKey("editor_library_imported", NameOf(entry));
                    _open = entry;
                    Rebuild();
                    break;

                case CollectionsService.ImportOutcome.AlreadyExists:
                    _dangerous.Open(_text.Get("editor_library_import-replace-confirm"),
                        () => ImportArchive(path, replace: true).Forget());
                    break;

                default:
                    _logger.ErrorKey("editor_library_import-refused", result.ToString());
                    break;
            }
        }

        private async UniTaskVoid ExportArchive(CollectionEntry entry, ArchiveFormat format)
        {
            var name = CollectionsService.FolderName(entry.Content.Manifest.CollectionId);
            var destination = format == ArchiveFormat.Zip
                ? await _fileSystem.SaveFileAsync(_text.Get("editor_library_export-archive-title"), name, "zip")
                : await _fileSystem.SaveFileAsync(_text.Get("editor_library_export-archive-title"), name + ".tar", "gz");
            if (string.IsNullOrEmpty(destination)) return;

            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                try
                {
                    using var stream = PickedLocationStores.OpenWriteStream(destination);
                    if (stream == null) throw new IOException($"Could not write to '{destination}'.");
                    await _collections.ExportArchive(entry, stream, format);
                    _logger.InfoKey("editor_library_exported", destination);
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    _logger.ErrorKey("editor_library_export-failed", exception.Message);
                }
            }
        }

        // ==================== One collection ====================

        private void BuildCollection(CollectionEntry entry)
        {
            var content = entry.Content;
            var manifest = content.Manifest;
            var writable = entry.IsWritable;
            _title.text = NameOf(entry);

            ToolButton(_toolbar, "editor_library_back", () => { _open = null; Rebuild(); });
            ToolButton(_toolbar, "editor_library_save", () => SaveCollection(entry).Forget(), writable);
            ToolButton(_toolbar, "editor_library_export-zip", () => ExportArchive(entry, ArchiveFormat.Zip).Forget(), _fileSystem.CanSaveFile);
            ToolButton(_toolbar, "editor_library_export-targz", () => ExportArchive(entry, ArchiveFormat.TarGz).Forget(), _fileSystem.CanSaveFile);
            ToolButton(_toolbar, "editor_library_set-cover", () => SetCover(entry).Forget(), writable && _fileSystem.CanPickFile);
            if (writable) ToolButton(_toolbar, "editor_library_delete", () => DeleteCollection(entry));

            if (!writable) ListRow(_text.Get("editor_library_read-only"), SourceLabel(entry.SourceId));

            // The manifest. Edits land in memory and are written by Save, which rewrites the folder.
            var name = new TextField(_text.Get("editor_library_field-name")) { value = _localization.Resolve(manifest.Name) };
            name.RegisterValueChangedCallback(evt => manifest.Name = new StringValue(evt.newValue));
            AddField(name, writable);

            var description = new TextField(_text.Get("editor_library_field-description"))
            {
                value = _localization.Resolve(manifest.Description), multiline = true,
            };
            description.RegisterValueChangedCallback(evt => manifest.Description = new StringValue(evt.newValue));
            AddField(description, writable);

            var authors = new TextField(_text.Get("editor_library_field-authors"))
            {
                value = string.Join(", ", manifest.Authors.Select(author => _localization.Resolve(author.Name))),
            };
            authors.RegisterValueChangedCallback(evt => manifest.Authors = evt.newValue
                .Split(',').Select(part => part.Trim()).Where(part => part.Length > 0)
                .Select(part => new Author(new StringValue(part), string.Empty)).ToList());
            AddField(authors, writable);

            AddLicenseField(manifest, writable);

            if (_publish.IsAvailable && writable) BuildPublish(entry);

            // The contents, every family together.
            var heading = new Label(_text.Get("editor_library_contents", ResourceRows.Count(content.Resources)));
            heading.AddToClassList("text1");
            _rows.Add(heading);

            foreach (var reference in ResourceRows.All(content.Resources))
            {
                var row = ListRow(ResourceRows.NameOf(content.Resources, reference), _text.Get(ResourceRows.KindKey(reference.Type)));
                var target = reference;
                if (writable) RowButton(row, "editor_library_remove", () => RemoveFromCollection(entry, target).Forget());
            }
        }

        private void AddField(VisualElement field, bool writable)
        {
            field.AddToClassList("field1");
            field.SetEnabled(writable);
            _rows.Add(field);
        }

        // Typical licences plus "not stated". A custom licence is edited nowhere but in the file, and is
        // kept untouched unless the author picks one of these instead.
        private void AddLicenseField(ResourceCollection manifest, bool writable)
        {
            var types = (TypicalLicenseType[])Enum.GetValues(typeof(TypicalLicenseType));
            var choices = new List<string> { _text.Get("editor_library_license-unspecified") };
            choices.AddRange(types.Select(type => _text.GetOr(EnumKeys.Key(type), type.ToString())));

            var index = manifest.License is TypicalLicense typical ? Array.IndexOf(types, typical.Type) + 1 : 0;
            var field = new DropdownField(_text.Get("editor_library_field-license"), choices, Math.Max(0, index));
            field.RegisterValueChangedCallback(_ =>
            {
                manifest.License = field.index <= 0
                    ? new NoSpecifiedLicense()
                    : new TypicalLicense(types[field.index - 1]);
            });
            AddField(field, writable);
        }

        private async UniTaskVoid SaveCollection(CollectionEntry entry)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                await _collections.Save(entry);
                _logger.InfoKey("editor_library_saved", NameOf(entry));
            }
        }

        private async UniTaskVoid SetCover(CollectionEntry entry)
        {
            var path = await _fileSystem.OpenFileAsync(_text.Get("editor_library_cover-title"), "png");
            if (string.IsNullOrEmpty(path)) return;

            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                var destination = Path.Combine(entry.Directory.FullName, FileNames.CoverFileName);
                if (!PickedLocationStores.CopyToFile(path, destination))
                    _logger.ErrorKey("editor_library_cover-failed");
            }
        }

        private async UniTaskVoid RemoveFromCollection(CollectionEntry entry, ResourceRef reference)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                ResourceRows.Remove(entry.Content.Resources, reference);

                entry.Content.Manifest.ResourcesMeta.RemoveAll(record => record != null
                    && ResourceRef.Of(record.ResourceType, record.ResourceId.value, record.ResourceGuid) == reference);

                await _collections.Save(entry);
            }
        }

        // ==================== Publishing a collection ====================

        private void BuildPublish(CollectionEntry entry)
        {
            var heading = new Label(_text.Get("editor_library_publish-heading"));
            heading.AddToClassList("text1");
            _rows.Add(heading);

            var profiles = WorkshopPublishService.Profiles;
            var profile = new DropdownField(_text.Get("editor_publish_profile"),
                profiles.Select(p => PublishReportRows.ProfileName(p, _text)).ToList(),
                Math.Max(0, profiles.ToList().IndexOf(_profile)));
            profile.RegisterValueChangedCallback(_ => _profile = profiles[Math.Max(0, profile.index)]);
            AddField(profile, true);

            var visibility = new DropdownField(_text.Get("editor_publish_visibility"),
                PublishReportRows.VisibilityNames(_text), (int)WorkshopVisibility.Private);
            AddField(visibility, true);

            var changeLog = new TextField(_text.Get("editor_publish_changelog")) { multiline = true };
            AddField(changeLog, true);

            var report = new VisualElement();
            var status = new Label();
            status.AddToClassList("text1");
            status.AddToClassList("runtime-text");

            var buttons = Row();
            ToolButton(buttons, "editor_publish_check", () => CheckCollection(entry, report).Forget());
            ToolButton(buttons, "editor_publish_publish", () =>
                PublishCollection(entry, (WorkshopVisibility)Math.Max(0, visibility.index), changeLog.value, report, status).Forget());
            _rows.Add(buttons);
            _rows.Add(status);
            _rows.Add(report);
        }

        private async UniTask<PublishReadinessReport> CheckCollection(CollectionEntry entry, VisualElement into)
        {
            var result = await _publish.AnalyzeCollection(entry, _profile);
            PublishReportRows.Fill(into, result, _text);
            return result;
        }

        private async UniTaskVoid PublishCollection(CollectionEntry entry, WorkshopVisibility visibility, string changeLog,
            VisualElement report, Label status)
        {
            var readiness = await CheckCollection(entry, report);
            if (readiness.HasErrors)
            {
                status.text = _text.Get("editor_publish_blocked");
                return;
            }

            if (!_busy.TryEnter(out var slot)) return;
            WorkshopPublishResult result;
            using (slot)
            {
                var progress = new Progress<float>(value => status.text = _text.Get("editor_publish_progress", (int)(value * 100)));
                result = await _publish.PublishCollection(entry, visibility, changeLog, progress);
            }

            PublishReportRows.ShowResult(status, result, _text, _logger);
            if (result.Success && result.NeedsAgreement) _publish.OpenItemPage(result.FileId);
        }

        // ==================== Data kinds ====================

        private void BuildDataKind<TId, TModel>(ResourceLibrary<TId, TModel> library, Func<TModel, string> nameOf,
            Func<TModel, ResourceRef> refOf) where TModel : class
        {
            BuildCopyTarget();
            ToolButton(_toolbar, "editor_library_refresh", () => Refresh().Forget());
            BuildChips(library.Entries.Select(entry => entry.RootId));

            foreach (var entry in library.Entries)
            {
                if (_hiddenSources.Contains(entry.RootId)) continue;

                var name = nameOf(entry.Model);
                var source = entry.Collection != null ? NameOf(entry.Collection) : SourceLabel(entry.RootId);
                var row = ListRow(string.IsNullOrWhiteSpace(name) ? _text.Get("editor_search_unnamed") : name, source);

                var target = entry;
                if (CanCopyTo(entry.Collection))
                {
                    RowButton(row, "editor_library_copy-to", () => CopyToTarget(
                        target.Collection?.Content.Resources ?? CollectionImportService.FromLibrary(target.Model).Resources,
                        target.Collection?.Content.Manifest.ResourcesMeta, target.Collection?.Content.Store,
                        refOf(target.Model)).Forget());
                }

                if (entry.IsWritable)
                    RowButton(row, "editor_library_delete", () => DeleteEntry(library, target));
            }

            if (library.Entries.Count == 0) ListRow(_text.Get("editor_library_empty"), null);
        }

        private void DeleteEntry<TId, TModel>(ResourceLibrary<TId, TModel> library, LibraryEntry<TModel> entry)
            where TModel : class
        {
            _dangerous.Open(_text.Get("editor_library_delete-entry-confirm"), () => Delete().Forget());

            async UniTaskVoid Delete()
            {
                if (!_busy.TryEnter(out var slot)) return;
                using (slot) await library.Delete(entry);
            }
        }

        // ==================== File kinds ====================

        private void BuildFileKind(ResourceType type)
        {
            BuildCopyTarget();
            ToolButton(_toolbar, "editor_library_refresh", () => Refresh().Forget());
            BuildChips(_collections.Entries.Where(entry => entry.Content != null).Select(entry => entry.SourceId));

            var any = false;
            foreach (var entry in _collections.Entries)
            {
                if (entry.Content == null || _hiddenSources.Contains(entry.SourceId)) continue;

                foreach (var reference in ResourceRows.All(entry.Content.Resources).Where(r => r.Type == type))
                {
                    any = true;
                    var row = ListRow(ResourceRows.NameOf(entry.Content.Resources, reference), NameOf(entry));
                    var owner = entry;
                    var target = reference;

                    if (CanCopyTo(entry))
                        RowButton(row, "editor_library_copy-to", () => CopyToTarget(owner.Content.Resources,
                            owner.Content.Manifest.ResourcesMeta, owner.Content.Store, target).Forget());
                    if (entry.IsWritable)
                        RowButton(row, "editor_library_remove", () => RemoveFromCollection(owner, target).Forget());
                }
            }

            if (!any) ListRow(_text.Get("editor_library_empty"), null);
        }

        // ==================== Copying into a collection ====================

        // The target is chosen once, on the page, rather than per row: a row button then does one thing,
        // and copying a dozen entries into one collection is a dozen presses rather than a dozen dialogs.
        private void BuildCopyTarget()
        {
            var writable = _collections.Entries.Where(entry => entry.IsWritable && entry.Content != null).ToList();
            if (writable.Count == 0) return;

            var names = writable.Select(NameOf).ToList();
            names.Insert(0, _text.Get("editor_library_copy-target-none"));

            var index = writable.FindIndex(entry => entry.Directory.FullName == _copyTarget) + 1;
            var field = new DropdownField(_text.Get("editor_library_copy-target"), names, Math.Max(0, index));
            field.RegisterValueChangedCallback(_ =>
            {
                _copyTarget = field.index <= 0 ? null : writable[field.index - 1].Directory.FullName;
                Rebuild();
            });
            field.style.minWidth = Length.Percent(40);
            _toolbar.Add(field);
        }

        private CollectionEntry CopyTarget => _copyTarget == null
            ? null
            : _collections.Entries.FirstOrDefault(entry => entry.Directory.FullName == _copyTarget && entry.IsWritable);

        private bool CanCopyTo(CollectionEntry owner) => CopyTarget != null && CopyTarget != owner;

        private async UniTaskVoid CopyToTarget(LevelResources source, List<ResourceMeta> credits,
            IContentStore store, ResourceRef reference)
        {
            var target = CopyTarget;
            if (target == null) return;

            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                var result = await _collections.CopyInto(target, source, credits, store, new[] { reference });
                _logger.InfoKey("editor_library_copied", result.Written.Count, NameOf(target));
            }
        }
    }
}
