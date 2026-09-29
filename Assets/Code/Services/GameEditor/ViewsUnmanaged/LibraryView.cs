using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Collections;
using BH.SDK.Models.Data;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Services.Collections;
using BH.SDK.Services.Content;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Services.Share;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Audio;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Storage;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.Networking;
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
    // are known only at runtime; the uxml holds the tab and nothing else. Every number is a class in
    // EditorSettingsStyle.uss, and a row is Style.uss' `.list-row1`, which the level's Collections tab
    // shares.
    //
    // A ROW IS A BUTTON, and pressing it does the one thing that kind has to do: a collection opens, a
    // theme, a shape or an effect opens in its editor, a texture shows, a track plays. The small buttons
    // on its right are the secondary gestures, and they stop the press from reaching the row.
    //
    // EDITS ARE WRITTEN WHERE THE ENTRY LIVES. The three resource editors open DETACHED (they hand the
    // result back instead of writing the level), and ResourceLibrary.Put writes it into the personal
    // library or the player's own collection it came from. A Workshop entry opens read only - copying it
    // into a collection of the player's own is how one is changed, and the copy is a separate entry.
    // A new entry lands in the page's target collection, or in the personal library when none is chosen.
    //
    // EVERY WRITE TAKES THE BUSY SLOT, the rows' buttons being rebuilt on every change and having no
    // fixed button a BusyButtonView could grey.

    /// <summary> The editor home screen's Library tab. </summary>
    public sealed class LibraryView : View
    {
        private enum Page
        {
            Collections,
            Prefabs,
            Themes,
            Shapes,
            Effects,
            Textures,
            Fonts,
            Audio
        }

        private readonly CollectionsService _collections;
        private readonly PrefabLibraryService _prefabs;
        private readonly ThemeLibraryService _themes;
        private readonly ShapeLibraryService _shapes;
        private readonly EffectLibraryService _effects;
        private readonly FileSystemService _fileSystem;
        private readonly DangerousActionView _dangerous;
        private readonly BusyGateService _busy;
        private readonly ILocalizedText _text;
        private readonly LocalizationService _localization;
        private readonly UserLogger _logger;
        private readonly GameData _gameData;
        private readonly EditorSettings _editorSettings;
        private readonly AppAudioService _audio;
        private readonly ThemeEditorView _themeEditor;
        private readonly ShapeEditorView _shapeEditor;
        private readonly EffectEditorView _effectEditor;
        private readonly ShareViewFactory _shareFactory;

        private readonly Dictionary<Page, Button> _kindButtons = new();
        private readonly Label _title;
        private readonly VisualElement _toolbar;
        private readonly VisualElement _actions;
        private readonly VisualElement _targetRow;
        private readonly VisualElement _chips;
        private readonly ScrollView _rows;
        private readonly Label _empty;

        private readonly CompositeDisposable _disposables = new(10);
        private readonly HashSet<string> _hiddenSources = new();

        private Page _page = Page.Collections;
        private CollectionEntry _open;
        private string _copyTarget;

        // The one modal this view draws itself (manifest editor or picture), and the one track playing.
        private VisualElement _modal;
        private ShareView _modalShare;
        private Texture2D _previewTexture;
        private AudioSource _playingSource;
        private AudioClip _playingClip;
        private Button _playingButton;
        private string _playingPath;

        public LibraryView(CollectionsService collections, PrefabLibraryService prefabs, ThemeLibraryService themes,
            ShapeLibraryService shapes, EffectLibraryService effects, FileSystemService fileSystem, DangerousActionView dangerous, BusyGateService busy, ILocalizedText text,
            LocalizationService localization, UserLogger logger, GameData gameData, EditorSettings editorSettings,
            AppAudioService audio, ThemeEditorView themeEditor, ShapeEditorView shapeEditor,
            EffectEditorView effectEditor, ShareViewFactory shareFactory, VisualElement root) : base(root)
        {
            _collections = collections;
            _prefabs = prefabs;
            _themes = themes;
            _shapes = shapes;
            _effects = effects;
            _fileSystem = fileSystem;
            _dangerous = dangerous;
            _busy = busy;
            _text = text;
            _localization = localization;
            _logger = logger;
            _gameData = gameData;
            _editorSettings = editorSettings;
            _audio = audio;
            _themeEditor = themeEditor;
            _shapeEditor = shapeEditor;
            _effectEditor = effectEditor;
            _shareFactory = shareFactory;

            // Below the markup's own header (tab title + hint): the kind column and the page, side by side.
            var body = new VisualElement();
            body.AddToClassList("library-body");
            Root.Add(body);

            var kinds = new ScrollView(ScrollViewMode.Vertical);
            kinds.AddToClassList("scrollview1");
            kinds.AddToClassList("library-kinds");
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
            content.AddToClassList("library-content");
            body.Add(content);

            // The page's title on the left and its actions on the right, one row.
            var header = new VisualElement();
            header.AddToClassList("library-header");
            content.Add(header);

            _title = new Label();
            _title.AddToClassList("text1");
            _title.AddToClassList("runtime-text");
            _title.AddToClassList("library-title");
            header.Add(_title);

            _toolbar = new VisualElement();
            _toolbar.AddToClassList("library-toolbar");
            header.Add(_toolbar);

            // A page whose header would crowd its title puts its primary actions here instead, on a row
            // of their own; hidden while empty.
            _actions = new VisualElement();
            _actions.AddToClassList("library-actions");
            content.Add(_actions);

            // The target collection, on a row of its own at full width: beside the title it squeezed both
            // and pushed the toolbar onto a second line the header had not measured for.
            _targetRow = new VisualElement();
            _targetRow.AddToClassList("library-target-row");
            content.Add(_targetRow);

            _chips = new VisualElement();
            _chips.AddToClassList("library-chips");
            content.Add(_chips);

            // The placeholder sits OVER the list rather than in it, so it is centred in the space the
            // rows would fill instead of in a zero-height scroll content.
            var list = new VisualElement();
            list.AddToClassList("library-list");
            content.Add(list);

            _rows = new ScrollView(ScrollViewMode.Vertical);
            _rows.AddToClassList("scrollview1");
            _rows.AddToClassList("library-rows");
            list.Add(_rows);

            _empty = new Label();
            _empty.AddToClassList("text1");
            _empty.AddToClassList("list-empty1");
            _empty.pickingMode = PickingMode.Ignore;
            list.Add(_empty);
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
            _audio.Finished.Subscribe(OnAudioFinished).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            StopAudio();
            CloseModal();
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh().Forget();
        }

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            StopAudio();
            CloseModal();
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

        private Button ToolButton(VisualElement parent, string key, Action onClick, bool enabled = true)
        {
            var button = new Button(onClick) { text = _text.Get(key) };
            button.AddToClassList("btn1");
            button.SetEnabled(enabled);
            parent.Add(button);
            return button;
        }

        /// <summary> One list row; <paramref name="onPress"/> is what pressing the row itself does, or
        /// null for a row that only carries its buttons. </summary>
        private VisualElement ListRow(string name, string detail, Action onPress = null)
        {
            var row = new VisualElement();
            row.AddToClassList("list-row1");
            if (onPress != null)
            {
                row.AddToClassList("list-row1--pressable");
                row.RegisterCallback<ClickEvent>(_ => onPress());
            }

            var label = new Label(name);
            label.AddToClassList("text1");
            label.AddToClassList("runtime-text");
            label.AddToClassList("list-row1__name");
            label.pickingMode = PickingMode.Ignore;
            row.Add(label);

            if (!string.IsNullOrEmpty(detail))
            {
                var info = new Label(detail);
                info.AddToClassList("text1");
                info.AddToClassList("runtime-text");
                info.AddToClassList("list-row1__detail");
                info.pickingMode = PickingMode.Ignore;
                row.Add(info);
            }

            _rows.Add(row);
            return row;
        }

        // A button inside a pressable row: its click must not also press the row.
        private Button RowButton(VisualElement row, string key, Action onClick)
        {
            var button = new Button { text = _text.Get(key) };
            button.AddToClassList("btn1");
            button.AddToClassList("btn1--item");
            button.AddToClassList("list-row1__btn");
            button.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                onClick();
            });
            row.Add(button);
            return button;
        }

        private Button RowDelete(VisualElement row, Action onClick, string key = "editor_library_delete")
        {
            var button = new Button { tooltip = _text.Get(key) };
            button.AddToClassList("btn-icon1");
            button.AddToClassList("list-row1__icon");
            button.AddToClassList("list-row1__delete");
            button.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                onClick();
            });
            row.Add(button);
            return button;
        }

        private void Open(Page page)
        {
            _page = page;
            _open = null;
            _hiddenSources.Clear();
            StopAudio();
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
            _actions.Clear();
            _targetRow.Clear();
            _chips.Clear();
            _rows.Clear();
            _empty.text = string.Empty;
            _playingButton = null;

            if (_open != null)
            {
                BuildCollection(_open);
            }
            else
            {
                _title.text = _text.Get(KindKey(_page));
                switch (_page)
                {
                    case Page.Collections: BuildCollections(); break;
                    case Page.Prefabs:
                        BuildDataKind(_prefabs, prefab => prefab.Root?.Name, prefab => ResourceRef.Of(prefab.PrefabId),
                            null); break;
                    case Page.Themes:
                        BuildDataKind(_themes, theme => theme.Name, theme => ResourceRef.Of(theme.ThemeId),
                            EditTheme); break;
                    case Page.Shapes:
                        BuildDataKind(_shapes, shape => shape.ShapeName, shape => ResourceRef.Of(shape.ShapeId),
                            EditShape); break;
                    case Page.Effects:
                        BuildDataKind(_effects, effect => effect.Name, effect => ResourceRef.Of(effect.EffectId),
                            EditEffect); break;
                    case Page.Textures: BuildFileKind(ResourceType.Texture); break;
                    case Page.Fonts: BuildFileKind(ResourceType.Font); break;
                    case Page.Audio: BuildFileKind(ResourceType.Audio); break;
                }
            }

            _actions.style.display = _actions.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _targetRow.style.display = _targetRow.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _chips.style.display = _chips.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _empty.style.display = _rows.childCount == 0 && !string.IsNullOrEmpty(_empty.text)
                ? DisplayStyle.Flex
                : DisplayStyle.None;
        }

        // ==================== Folders ====================

        // Revealing a folder is a desktop gesture: FileSystemService answers false on Android and iOS,
        // where there is no file manager to hand a path to, and the button is not offered at all there.
        private void OpenFolderButton(Func<DirectoryInfo> folder)
        {
            if (!_fileSystem.CanRevealFolder) return;
            ToolButton(_toolbar, "editor_library_open-folder", () =>
            {
                var directory = folder();
                if (directory == null) return;
                if (!directory.Exists) directory.Create();
                _fileSystem.OpenFolder(directory.FullName);
            });
        }

        private DirectoryInfo CollectionsFolder() =>
            _collections.Writable?.Root ?? PathUtils.GetCollectionsDirectoryInfo();

        // ==================== Source chips ====================

        private void BuildChips(IEnumerable<string> sources)
        {
            var list = sources.Distinct().ToList();
            if (list.Count < 2) return; // one source needs no filter

            foreach (var source in list)
            {
                var id = source;
                var chip = new Toggle(_text.GetOr("editor_library-source_" + id, id))
                    { value = !_hiddenSources.Contains(id) };
                chip.AddToClassList("toggle1");
                chip.AddToClassList("library-chip");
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
            ToolButton(_actions, "editor_library_new-collection", () => CreateCollection().Forget());
            ToolButton(_actions, "editor_library_import-archive", () => ImportArchive().Forget(),
                _fileSystem.CanPickFile);
            OpenFolderButton(CollectionsFolder);
            ToolButton(_toolbar, "editor_library_refresh", () => Refresh().Forget());

            BuildChips(_collections.Entries.Select(entry => entry.SourceId));

            foreach (var entry in _collections.Entries)
            {
                if (_hiddenSources.Contains(entry.SourceId)) continue;

                var target = entry;
                var detail = entry.Content == null
                    ? _text.Get("editor_library_unreadable", entry.Result.ToString())
                    : _text.Get("editor_library_collection-detail", SourceLabel(entry.SourceId),
                        ResourceRows.Count(entry.Content.Resources));
                var row = ListRow(NameOf(entry), detail, entry.Content == null
                    ? null
                    : () =>
                    {
                        _open = target;
                        Rebuild();
                    });

                if (entry.IsWritable && entry.Content != null)
                    RowButton(row, "editor_library_edit", () => OpenManifestEditor(target));
                if (entry.IsWritable)
                    RowDelete(row, () => DeleteCollection(target));
            }

            _empty.text = _text.Get("editor_library_no-collections");
        }

        private async UniTaskVoid CreateCollection()
        {
            if (!_busy.TryEnter(out var slot)) return;
            CollectionEntry entry;
            using (slot)
                entry = await _collections.Create(_text.Get("editor_library_new-collection-name"));

            _open = entry;
            Rebuild();
            OpenManifestEditor(entry);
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
            var path = await _fileSystem.OpenFileAsync(_text.Get("editor_library_import-archive-title"),
                "zip,gz,tar,gpg");
            if (string.IsNullOrEmpty(path)) return;
            await ImportArchive(path, replace: false, passphrase: null);
        }

        // An encrypted archive answers with a VALUE (PassphraseRequired / WrongPassphrase), and the answer
        // to it is a question: the passphrase modal, then the same import again from the same file. The
        // passphrase travels with the replace confirmation too, so answering "replace" does not ask twice.
        private async UniTask ImportArchive(string path, bool replace, char[] passphrase)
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

                (outcome, result, entry) = await _collections.ImportArchive(stream, replace, passphrase);
            }

            if (result == CollectionArchiveResult.PassphraseRequired || result == CollectionArchiveResult.WrongPassphrase)
            {
                AskPassphrase(result == CollectionArchiveResult.WrongPassphrase,
                    answer => ImportArchive(path, replace, answer).Forget());
                return;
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
                        () => ImportArchive(path, replace: true, passphrase).Forget());
                    break;

                default:
                    _logger.ErrorKey("editor_library_import-refused", result.ToString());
                    break;
            }
        }

        // ==================== One collection ====================

        private void BuildCollection(CollectionEntry entry)
        {
            var content = entry.Content;
            var writable = entry.IsWritable;
            _title.text = NameOf(entry);

            ToolButton(_toolbar, "editor_library_back", () =>
            {
                _open = null;
                StopAudio();
                Rebuild();
            });
            if (writable) ToolButton(_toolbar, "editor_library_edit", () => OpenManifestEditor(entry));
            ToolButton(_toolbar, "editor_share_share", () => OpenShare(ShareSubject.Of(entry, NameOf(entry))));
            OpenFolderButton(() => entry.Directory);
            if (writable) ToolButton(_toolbar, "editor_library_delete", () => DeleteCollection(entry));

            if (!writable) ListRow(_text.Get("editor_library_read-only"), SourceLabel(entry.SourceId));

            // The contents, every family together. A row presses into the same gesture its kind page has.
            var heading = new Label(_text.Get("editor_library_contents", ResourceRows.Count(content.Resources)));
            heading.AddToClassList("text1");
            heading.AddToClassList("library-section");
            _rows.Add(heading);

            foreach (var reference in ResourceRows.All(content.Resources))
            {
                var target = reference;
                var row = ListRow(ResourceRows.NameOf(content.Resources, reference),
                    _text.Get(ResourceRows.KindKey(reference.Type)),
                    PressOf(entry, reference));
                if (reference.Type == ResourceType.Audio) AddPlayButton(row, entry, reference);
                if (writable) RowDelete(row, () => RemoveFromCollection(entry, target).Forget(), "editor_library_remove");
            }

            if (ResourceRows.Count(content.Resources) == 0)
                ListRow(_text.Get("editor_library_empty"), null);
        }

        /// <summary> What pressing an entry of a collection does, or null when its kind has nothing to open. </summary>
        private Action PressOf(CollectionEntry owner, ResourceRef reference)
        {
            var resources = owner.Content.Resources;
            var readOnly = !owner.IsWritable;
            switch (reference.Type)
            {
                case ResourceType.Theme:
                    return () => _themeEditor.OpenDetached(resources.Themes[reference.AsTheme], readOnly,
                        model => Put(_themes, model, owner).Forget());
                case ResourceType.Shape:
                    return () => _shapeEditor.OpenDetached(resources.CompositeShapes[reference.AsShape], readOnly,
                        model => Put(_shapes, model, owner).Forget());
                case ResourceType.Effect:
                    return () => _effectEditor.OpenDetached(resources.Effects[reference.AsEffect], readOnly,
                        model => Put(_effects, model, owner).Forget());
                case ResourceType.Texture:
                    return () => ShowTexture(owner, reference);
                default:
                    return null;
            }
        }

        private async UniTaskVoid RemoveFromCollection(CollectionEntry entry, ResourceRef reference)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                ResourceRows.Remove(entry.Content.Resources, reference);

                entry.Content.Manifest.ResourcesMeta.RemoveAll(record => record != null
                                                                         && ResourceRef.Of(record.ResourceType,
                                                                             record.ResourceId.value,
                                                                             record.ResourceGuid) == reference);

                await _collections.Save(entry);
            }
        }

        // ==================== The collection's own card ====================

        // A MODAL, not the page it used to be: the page lists what the collection HOLDS, and the card is
        // what it SAYS about itself. Nothing reaches the manifest until Save - Cancel leaves the entry
        // exactly as it was read.
        private void OpenManifestEditor(CollectionEntry entry)
        {
            if (entry?.Content == null || !entry.IsWritable) return;
            var manifest = entry.Content.Manifest;

            var window = OpenModal(_text.Get("editor_library_edit-collection"));

            var name = new TextField(_text.Get("editor_library_field-name"))
                { value = _localization.Resolve(manifest.Name) };
            name.AddToClassList("field1");
            window.Add(name);

            var description = new TextField(_text.Get("editor_library_field-description"))
            {
                value = _localization.Resolve(manifest.Description), multiline = true,
            };
            description.AddToClassList("field1");
            description.AddToClassList("library-modal__multiline");
            window.Add(description);

            var authors = new TextField(_text.Get("editor_library_field-authors"))
            {
                value = string.Join(", ", manifest.Authors.Select(author => _localization.Resolve(author.Name))),
            };
            authors.AddToClassList("field1");
            window.Add(authors);

            // Typical licences plus "not stated". A custom licence is edited nowhere but in the file, and is
            // kept untouched unless the author picks one of these instead.
            var types = (TypicalLicenseType[])Enum.GetValues(typeof(TypicalLicenseType));
            var choices = new List<string> { _text.Get("editor_library_license-unspecified") };
            choices.AddRange(types.Select(type => _text.GetOr(EnumKeys.Key(type), type.ToString())));
            var index = manifest.License is TypicalLicense typical ? Array.IndexOf(types, typical.Type) + 1 : 0;
            var license = new DropdownField(_text.Get("editor_library_field-license"), choices, Math.Max(0, index));
            license.AddToClassList("dropdown1");
            license.AddToClassList("dropdown2");
            window.Add(license);

            var coverRow = new VisualElement();
            coverRow.AddToClassList("library-modal__row");
            window.Add(coverRow);

            var cover = new Label(CoverText(entry));
            cover.AddToClassList("text1");
            cover.AddToClassList("runtime-text");
            cover.AddToClassList("library-modal__grow");
            coverRow.Add(cover);

            var pickCover = new Button(() => SetCover(entry, cover).Forget())
                { text = _text.Get("editor_library_set-cover") };
            pickCover.AddToClassList("btn1");
            pickCover.SetEnabled(_fileSystem.CanPickFile);
            coverRow.Add(pickCover);

            var buttons = new VisualElement();
            buttons.AddToClassList("library-modal__buttons");
            window.Add(buttons);

            var save = new Button(() =>
            {
                manifest.Name = new StringValue(name.value ?? string.Empty);
                manifest.Description = new StringValue(description.value ?? string.Empty);
                manifest.Authors = (authors.value ?? string.Empty)
                    .Split(',').Select(part => part.Trim()).Where(part => part.Length > 0)
                    .Select(part => new Author(new StringValue(part), string.Empty)).ToList();
                if (license.index != index)
                    manifest.License = license.index <= 0
                        ? new NoSpecifiedLicense()
                        : new TypicalLicense(types[license.index - 1]);

                CloseModal();
                SaveCollection(entry).Forget();
            }) { text = _text.Get("editor_library_save") };
            save.AddToClassList("btn-safe1");
            buttons.Add(save);

            var cancel = new Button(CloseModal) { text = _text.Get("editor_library_cancel") };
            cancel.AddToClassList("btn1");
            buttons.Add(cancel);
        }

        private string CoverText(CollectionEntry entry) =>
            File.Exists(Path.Combine(entry.Directory.FullName, FileNames.CoverFileName))
                ? _text.Get("editor_library_cover-present")
                : _text.Get("editor_library_cover-none");

        private async UniTaskVoid SaveCollection(CollectionEntry entry)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                await _collections.Save(entry);
                _logger.InfoKey("editor_library_saved", NameOf(entry));
            }
        }

        private async UniTaskVoid SetCover(CollectionEntry entry, Label status)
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

            status.text = CoverText(entry);
        }

        // ==================== Sharing ====================

        // The same surface the Publication tab shows for the level, in this view's own modal: the
        // destinations a collection or a single resource can go to, each with its own check.
        private void OpenShare(ShareSubject subject)
        {
            var window = OpenModal(_text.Get("editor_share_title", subject.Name));
            var body = new ScrollView(ScrollViewMode.Vertical);
            body.AddToClassList("scrollview1");
            body.AddToClassList("library-modal__scroll");
            window.Add(body);

            _modalShare = _shareFactory.Create(body);
            _modalShare.Open(subject);
        }

        // ==================== Modal ====================

        private VisualElement OpenModal(string title)
        {
            CloseModal();

            _modal = new VisualElement();
            _modal.AddToClassList("safe-area-bleed");
            _modal.AddToClassList("library-modal");
            _modal.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == _modal) CloseModal();
            });
            Root.Add(_modal);

            var window = new VisualElement();
            window.AddToClassList("background");
            window.AddToClassList("bg1");
            window.AddToClassList("library-modal__window");
            _modal.Add(window);

            var heading = new Label(title);
            heading.AddToClassList("text1");
            heading.AddToClassList("runtime-text");
            heading.AddToClassList("library-modal__title");
            window.Add(heading);

            // The corner cross every window in the game has, rather than a Close button of its own.
            var close = new Button(CloseModal) { tooltip = _text.Get("editor_library_close") };
            close.AddToClassList("btn-icon1");
            close.AddToClassList("btn-icon--close");
            close.AddToClassList("btn-icon--close-glyph");
            window.Add(close);
            return window;
        }

        private void AskPassphrase(bool wrong, Action<char[]> answer)
        {
            var window = OpenModal(_text.Get("editor_library_passphrase-title"));

            var hint = new Label(_text.Get(wrong ? "editor_library_passphrase-wrong" : "editor_library_passphrase-needed"));
            hint.AddToClassList("text1");
            hint.AddToClassList("runtime-text");
            hint.AddToClassList("library-modal__caption");
            window.Add(hint);

            var field = new TextField(_text.Get("editor_share_passphrase")) { isPasswordField = true };
            field.AddToClassList("field1");
            window.Add(field);

            var buttons = new VisualElement();
            buttons.AddToClassList("library-modal__buttons");
            window.Add(buttons);

            var open = new Button(() =>
            {
                var value = field.value;
                if (string.IsNullOrEmpty(value)) return;
                CloseModal();
                answer(value.ToCharArray());
            }) { text = _text.Get("editor_library_passphrase-open") };
            open.AddToClassList("btn-safe1");
            buttons.Add(open);

            field.schedule.Execute(() => field.Focus());
        }

        private void CloseModal()
        {
            _modalShare?.Dispose();
            _modalShare = null;
            _modal?.RemoveFromHierarchy();
            _modal = null;
            if (_previewTexture != null) UnityEngine.Object.Destroy(_previewTexture);
            _previewTexture = null;
        }

        // ==================== Data kinds ====================

        private void BuildDataKind<TId, TModel>(ResourceLibrary<TId, TModel> library, Func<TModel, string> nameOf,
            Func<TModel, ResourceRef> refOf, Action<LibraryEntry<TModel>> edit) where TModel : class
        {
            BuildTarget();
            if (edit != null) ToolButton(_toolbar, "editor_library_new-entry", () => CreateEntry(_page));
            OpenFolderButton(() => library.Folder);
            ToolButton(_toolbar, "editor_library_refresh", () => Refresh().Forget());
            BuildChips(library.Entries.Select(entry => entry.RootId));

            foreach (var entry in library.Entries)
            {
                if (_hiddenSources.Contains(entry.RootId)) continue;

                var target = entry;
                var name = nameOf(entry.Model);
                var source = entry.Collection != null ? NameOf(entry.Collection) : SourceLabel(entry.RootId);
                var row = ListRow(string.IsNullOrWhiteSpace(name) ? _text.Get("editor_search_unnamed") : name, source,
                    edit == null ? null : () => edit(target));

                var shareName = string.IsNullOrWhiteSpace(name) ? _text.Get("editor_search_unnamed") : name;
                RowButton(row, "editor_share_share", () => OpenShare(ShareSubject.Resource(shareName,
                    refOf(target.Model),
                    target.Collection?.Content.Resources ?? CollectionImportService.FromLibrary(target.Model).Resources,
                    target.Collection?.Content.Manifest.ResourcesMeta, target.Collection?.Content.Store,
                    target.Collection)));

                if (CanCopyTo(entry.Collection))
                {
                    RowButton(row, "editor_library_copy-to", () => CopyToTarget(
                        target.Collection?.Content.Resources ??
                        CollectionImportService.FromLibrary(target.Model).Resources,
                        target.Collection?.Content.Manifest.ResourcesMeta, target.Collection?.Content.Store,
                        refOf(target.Model)).Forget());
                }

                if (entry.IsWritable)
                    RowDelete(row, () => DeleteEntry(library, target));
            }

            _empty.text = _text.Get("editor_library_empty");
        }

        private void EditTheme(LibraryEntry<ThemeData> entry) =>
            _themeEditor.OpenDetached(entry.Model, !entry.IsWritable,
                model => Put(_themes, model, entry.Collection).Forget());

        private void EditShape(LibraryEntry<CompositeShape> entry) =>
            _shapeEditor.OpenDetached(entry.Model, !entry.IsWritable,
                model => Put(_shapes, model, entry.Collection).Forget());

        private void EditEffect(LibraryEntry<EffectData> entry) =>
            _effectEditor.OpenDetached(entry.Model, !entry.IsWritable,
                model => Put(_effects, model, entry.Collection).Forget());

        // Into the page's target collection, or the personal library when none is chosen.
        private void CreateEntry(Page page)
        {
            var target = CopyTarget;
            switch (page)
            {
                case Page.Themes:
                    _themeEditor.OpenDetached(null, false, model => Put(_themes, model, target).Forget()); break;
                case Page.Shapes:
                    _shapeEditor.OpenDetached(null, false, model => Put(_shapes, model, target).Forget()); break;
                case Page.Effects:
                    _effectEditor.OpenDetached(null, false, model => Put(_effects, model, target).Forget()); break;
            }
        }

        private async UniTaskVoid Put<TId, TModel>(ResourceLibrary<TId, TModel> library, TModel model,
            CollectionEntry collection)
            where TModel : class
        {
            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                try
                {
                    await library.Put(model, collection, _gameData.Settings.GameEditor.Serialization.ResourcesMode);
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
                                                                           || exception is InvalidOperationException)
                {
                    _logger.ErrorKey("editor_library_save-failed", exception.Message);
                }
            }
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
            BuildTarget();
            ToolButton(_toolbar, "editor_library_add-file", () => AddFile(type).Forget(),
                CopyTarget != null && _fileSystem.CanPickFile);
            OpenFolderButton(CollectionsFolder);
            ToolButton(_toolbar, "editor_library_refresh", () => Refresh().Forget());
            BuildChips(_collections.Entries.Where(entry => entry.Content != null).Select(entry => entry.SourceId));

            foreach (var entry in _collections.Entries)
            {
                if (entry.Content == null || _hiddenSources.Contains(entry.SourceId)) continue;

                foreach (var reference in ResourceRows.All(entry.Content.Resources).Where(r => r.Type == type))
                {
                    var owner = entry;
                    var target = reference;
                    var row = ListRow(ResourceRows.NameOf(entry.Content.Resources, reference), NameOf(entry),
                        PressOf(entry, reference));
                    if (type == ResourceType.Audio) AddPlayButton(row, entry, reference);

                    if (CanCopyTo(entry))
                        RowButton(row, "editor_library_copy-to", () => CopyToTarget(owner.Content.Resources,
                            owner.Content.Manifest.ResourcesMeta, owner.Content.Store, target).Forget());
                    if (entry.IsWritable)
                        RowDelete(row, () => RemoveFromCollection(owner, target).Forget(), "editor_library_remove");
                }
            }

            _empty.text = _text.Get("editor_library_empty");
        }

        private async UniTaskVoid AddFile(ResourceType type)
        {
            var target = CopyTarget;
            if (target == null) return;

            var extensions = type switch
            {
                ResourceType.Texture => "png,jpg,jpeg",
                ResourceType.Font => "ttf,otf",
                _ => string.Join(",",
                    ResourceUtils.SupportedAudioExtensions.Select(extension => extension.TrimStart('.'))),
            };
            var path = await _fileSystem.OpenFileAsync(_text.Get("editor_library_add-file-title"), extensions);
            if (string.IsNullOrEmpty(path)) return;

            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                try
                {
                    byte[] bytes;
                    using (var stream = PickedLocationStores.OpenReadStream(path))
                    {
                        if (stream == null) throw new IOException($"Could not read '{path}'.");
                        using var memory = new MemoryStream();
                        await stream.CopyToAsync(memory);
                        bytes = memory.ToArray();
                    }

                    var (_, added) =
                        await _collections.AddMedia(target, type, PickedLocationStores.DisplayName(path), bytes);
                    if (added) _logger.InfoKey("editor_library_added-file", NameOf(target));
                    else _logger.InfoKey("editor_library_file-already", NameOf(target));
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    _logger.ErrorKey("editor_library_add-file-failed", exception.Message);
                }
            }
        }

        /// <summary> Where a file resource of a collection sits on this device, or null for one whose
        /// only source is a url or another device's path. </summary>
        private static string FileOf(CollectionEntry owner, ResourceRef reference)
        {
            var resources = owner.Content.Resources;
            List<ResourceKey> sources = reference.Type switch
            {
                ResourceType.Texture => resources.Textures.TryGetValue(reference.AsTexture, out var texture)
                    ? texture.Sources
                    : null,
                ResourceType.Font => resources.Fonts.TryGetValue(reference.AsFont, out var font) ? font.Sources : null,
                ResourceType.Audio => resources.Audios.TryGetValue(reference.AsAudio, out var audio)
                    ? audio.Sources
                    : null,
                _ => null,
            };
            if (sources == null) return null;

            foreach (var source in sources)
            {
                if (source == null || string.IsNullOrEmpty(source.Uri)) continue;
                var path = source.UriType switch
                {
                    ResourceUriType.LevelPath => Path.Combine(owner.Directory.FullName, source.Uri),
                    ResourceUriType.AbsolutePath => source.Uri,
                    _ => null,
                };
                if (path != null && File.Exists(path)) return path;
            }

            return null;
        }

        // ==================== Previews ====================

        private void ShowTexture(CollectionEntry owner, ResourceRef reference)
        {
            var path = FileOf(owner, reference);
            if (path == null)
            {
                _logger.ErrorKey("editor_library_preview-failed",
                    ResourceRows.NameOf(owner.Content.Resources, reference));
                return;
            }

            var texture = new Texture2D(2, 2);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path)))
                    throw new IOException(Path.GetFileName(path));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                UnityEngine.Object.Destroy(texture);
                _logger.ErrorKey("editor_library_preview-failed", exception.Message);
                return;
            }

            var window = OpenModal(ResourceRows.NameOf(owner.Content.Resources, reference));
            _previewTexture = texture;

            var image = new Image { image = texture, scaleMode = ScaleMode.ScaleToFit };
            image.AddToClassList("library-modal__image");
            window.Add(image);

            var size = new Label($"{texture.width} x {texture.height}");
            size.AddToClassList("text1");
            size.AddToClassList("library-modal__caption");
            window.Add(size);
        }

        // A track plays from the row's own button rather than from the row: pressing a row is "open",
        // and a sound starting because somebody tapped a list entry on a phone is the surprise to avoid.
        // One track at a time, stopped on leaving the page or the tab.
        private void AddPlayButton(VisualElement row, CollectionEntry owner, ResourceRef reference)
        {
            var path = FileOf(owner, reference);
            var button = new Button { tooltip = _text.Get("editor_library_play") };
            button.AddToClassList("btn-icon1");
            button.AddToClassList("list-row1__icon");
            SetPlayIcon(button, path != null && path == _playingPath);
            button.SetEnabled(path != null);
            if (path != null && path == _playingPath) _playingButton = button;

            button.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                TogglePlay(button, path).Forget();
            });
            row.Add(button);
        }

        private void SetPlayIcon(Button button, bool playing) =>
            button.style.backgroundImage =
                new StyleBackground(playing ? _editorSettings.Icons.PlayEnable : _editorSettings.Icons.PlayDisable);

        private async UniTaskVoid TogglePlay(Button button, string path)
        {
            if (path == _playingPath)
            {
                StopAudio();
                return;
            }

            StopAudio();
            var type = ResourceUtils.GetAudioTypeFromFileExtension(Path.GetExtension(path));
            if (type == AudioType.UNKNOWN) return;

            using var request = ResourceUtils.CreateAudioClipRequest(ResourceUtils.ToFileUri(path), type,
                AudioLoadMode.CompressedInMemory);
            await request.SendWebRequest().ToUniTask().SuppressCancellationThrow();
            if (request.result != UnityWebRequest.Result.Success)
            {
                _logger.ErrorKey("editor_library_preview-failed", request.error);
                return;
            }

            var clip = DownloadHandlerAudioClip.GetContent(request);
            if (clip == null) return;

            StopAudio();
            _playingClip = clip;
            _playingPath = path;
            _playingButton = button;
            _playingSource = _audio.Play(clip);
            SetPlayIcon(button, true);
        }

        private void OnAudioFinished(AudioSource source)
        {
            if (source != _playingSource) return;
            _playingSource = null;
            StopAudio();
        }

        private void StopAudio()
        {
            if (_playingSource != null) _audio.Stop(_playingSource);
            _playingSource = null;
            if (_playingButton != null) SetPlayIcon(_playingButton, false);
            _playingButton = null;
            _playingPath = null;
            if (_playingClip != null) UnityEngine.Object.Destroy(_playingClip);
            _playingClip = null;
        }

        // ==================== Target collection ====================

        // The target is chosen once, on the page, rather than per row: a row button then does one thing,
        // and copying a dozen entries into one collection is a dozen presses rather than a dozen dialogs.
        // It is also where Create and Add file put what they make.
        private void BuildTarget()
        {
            var writable = _collections.Entries.Where(entry => entry.IsWritable && entry.Content != null).ToList();
            if (writable.Count == 0) return;

            var names = writable.Select(NameOf).ToList();
            names.Insert(0, _text.Get("editor_library_copy-target-none"));

            var index = writable.FindIndex(entry => entry.Directory.FullName == _copyTarget) + 1;
            var field = new DropdownField(_text.Get("editor_library_copy-target"), names, Math.Max(0, index));
            field.AddToClassList("dropdown1");
            field.AddToClassList("dropdown2");
            field.AddToClassList("library-target");
            field.RegisterValueChangedCallback(_ =>
            {
                _copyTarget = field.index <= 0 ? null : writable[field.index - 1].Directory.FullName;
                Rebuild();
            });
            _targetRow.Add(field);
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