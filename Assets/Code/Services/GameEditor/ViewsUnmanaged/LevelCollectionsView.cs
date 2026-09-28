using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core.Services;
using BH.SDK.Models.Meta;
using BH.SDK.Services.Content;
using BH.SDK.Services.Collections;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // THE LEVEL'S SIDE OF COLLECTIONS, the Level Settings "Collections" tab. Two directions and nothing
    // else: IMPORT takes chosen entries of a collection into this level (through CollectionImportService,
    // so the closure, the conflict question and the one undo step are the same ones a picker gets), and
    // BUILD copies chosen resources of this level into a collection of the player's own. Editing a
    // collection's manifest is the Library tab's job, which exists without a level open.
    //
    // THE CHECKLIST IS KEPT BY REFERENCE, not by row: rows are rebuilt on every change, and the
    // "+N dependencies" line is recomputed from the plan the import itself would make, so what it
    // promises is exactly what a press does.
    //
    // A PROTECTED LEVEL BUILDS NOTHING. Its resources are the protected content, and a collection is
    // a plain folder any tool can read.

    /// <summary> The Level Settings Collections tab: import from a collection, build one from the level. </summary>
    public sealed class LevelCollectionsView : View
    {
        private enum Mode { Import, Build }

        private readonly GameData _gameData;
        private readonly CollectionsService _collections;
        private readonly CollectionImportService _importer;
        private readonly BusyGateService _busy;
        private readonly ILocalizedText _text;
        private readonly LocalizationService _localization;
        private readonly UserLogger _logger;

        private readonly Button _importMode;
        private readonly Button _buildMode;
        private readonly VisualElement _toolbar;
        private readonly Label _status;
        private readonly ScrollView _rows;

        private readonly HashSet<ResourceRef> _selection = new();
        private readonly CompositeDisposable _disposables = new(4);

        private Mode _mode = Mode.Import;
        private CollectionEntry _source;
        private string _buildTarget;
        private string _newName = string.Empty;

        public LevelCollectionsView(GameData gameData, CollectionsService collections, CollectionImportService importer,
            BusyGateService busy, ILocalizedText text, LocalizationService localization, UserLogger logger,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _collections = collections;
            _importer = importer;
            _busy = busy;
            _text = text;
            _localization = localization;
            _logger = logger;

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.flexShrink = 0;
            header.style.height = 75;
            Root.Add(header);

            _importMode = new Button(() => SetMode(Mode.Import));
            _importMode.AddToClassList("btn-check1");
            _importMode.style.flexGrow = 1;
            header.Add(_importMode);

            _buildMode = new Button(() => SetMode(Mode.Build));
            _buildMode.AddToClassList("btn-check1");
            _buildMode.style.flexGrow = 1;
            header.Add(_buildMode);

            _toolbar = new VisualElement();
            _toolbar.style.flexDirection = FlexDirection.Row;
            _toolbar.style.flexWrap = Wrap.Wrap;
            _toolbar.style.alignItems = Align.Center;
            _toolbar.style.flexShrink = 0;
            Root.Add(_toolbar);

            _status = new Label();
            _status.AddToClassList("text1");
            _status.AddToClassList("runtime-text");
            _status.style.whiteSpace = WhiteSpace.Normal;
            _status.style.flexShrink = 0;
            Root.Add(_status);

            _rows = new ScrollView(ScrollViewMode.Vertical);
            _rows.AddToClassList("scrollview1");
            _rows.style.flexGrow = 1;
            Root.Add(_rows);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _collections.EntriesUpdated.Subscribe(_ => Rebuild()).AddTo(_disposables);
            _text.LanguageChanged.Subscribe(_ => Rebuild()).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Rebuild();
            _collections.EnsureFetched().Forget();
        }

        private void SetMode(Mode mode)
        {
            _mode = mode;
            _source = null;
            _selection.Clear();
            Rebuild();
        }

        private void Rebuild()
        {
            _importMode.text = _text.Get("editor_collections_mode-import");
            _buildMode.text = _text.Get("editor_collections_mode-build");
            _importMode.SetCheckedPseudoState(_mode == Mode.Import);
            _buildMode.SetCheckedPseudoState(_mode == Mode.Build);

            _toolbar.Clear();
            _rows.Clear();
            _status.text = string.Empty;

            if (_mode == Mode.Build) BuildBuild();
            else if (_source == null) BuildSources();
            else BuildImport(_source);
        }

        // ==================== Import ====================

        private void BuildSources()
        {
            Button(_toolbar, "editor_library_refresh", () => _collections.Fetch().Forget());

            var any = false;
            foreach (var entry in _collections.Entries)
            {
                if (entry.Content == null) continue;
                any = true;

                var row = Row(NameOf(entry), _text.Get("editor_library_collection-detail",
                    _text.GetOr("editor_library-source_" + entry.SourceId, entry.SourceId),
                    ResourceRows.Count(entry.Content.Resources)));
                var target = entry;
                Button(row, "editor_library_open", () =>
                {
                    _source = target;
                    _selection.Clear();
                    Rebuild();
                });
            }

            if (!any) Row(_text.Get("editor_library_no-collections"), null);
        }

        private void BuildImport(CollectionEntry entry)
        {
            var resources = entry.Content.Resources;

            Button(_toolbar, "editor_library_back", () => SetMode(Mode.Import));
            Button(_toolbar, "editor_collections_select-all", () =>
            {
                foreach (var reference in ResourceRows.All(resources)) _selection.Add(reference);
                Rebuild();
            });
            Button(_toolbar, "editor_collections_select-none", () => { _selection.Clear(); Rebuild(); });
            Button(_toolbar, "editor_collections_import", () => Import(entry).Forget()).SetEnabled(_selection.Count > 0);

            _status.text = _selection.Count == 0
                ? _text.Get("editor_collections_pick-entries", NameOf(entry))
                : _text.Get("editor_collections_import-summary", _selection.Count, DependencyCount(entry));

            foreach (var reference in ResourceRows.All(resources))
                Check(ResourceRows.NameOf(resources, reference), reference);
        }

        private int DependencyCount(CollectionEntry entry)
        {
            var level = _gameData.Level;
            return CollectionImportPlanner.Plan(level.Resources, _gameData.MetaInfo.Meta, entry.Content, _selection,
                Array.Empty<string>()).DependencyCount;
        }

        private async UniTaskVoid Import(CollectionEntry entry)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                if (await _importer.ImportAsync(entry.Content, _selection.ToList()))
                {
                    _selection.Clear();
                    Rebuild();
                }
            }
        }

        // ==================== Build ====================

        private void BuildBuild()
        {
            var info = _gameData.MetaInfo;
            if (info.LevelProtected)
            {
                Row(_text.Get("editor_collections_protected"), null);
                return;
            }

            var resources = _gameData.Level.Resources;
            var writable = _collections.Entries.Where(entry => entry.IsWritable && entry.Content != null).ToList();

            var names = new List<string> { _text.Get("editor_collections_target-new") };
            names.AddRange(writable.Select(NameOf));
            var index = writable.FindIndex(entry => entry.Directory.FullName == _buildTarget) + 1;
            var target = new DropdownField(_text.Get("editor_collections_target"), names, Math.Max(0, index));
            target.RegisterValueChangedCallback(_ =>
            {
                _buildTarget = target.index <= 0 ? null : writable[target.index - 1].Directory.FullName;
                Rebuild();
            });
            target.AddToClassList("field1");
            target.style.minWidth = Length.Percent(40);
            _toolbar.Add(target);

            if (index <= 0)
            {
                var name = new TextField(_text.Get("editor_library_field-name")) { value = _newName };
                name.RegisterValueChangedCallback(evt => _newName = evt.newValue);
                name.AddToClassList("field1");
                name.style.minWidth = Length.Percent(30);
                _toolbar.Add(name);
            }

            Button(_toolbar, "editor_collections_select-all", () =>
            {
                foreach (var reference in ResourceRows.All(resources)) _selection.Add(reference);
                Rebuild();
            });
            Button(_toolbar, "editor_collections_select-none", () => { _selection.Clear(); Rebuild(); });
            Button(_toolbar, "editor_collections_build", () => Build(index <= 0 ? null : writable[index - 1]).Forget())
                .SetEnabled(_selection.Count > 0);

            _status.text = _text.Get("editor_collections_build-summary", _selection.Count);

            foreach (var reference in ResourceRows.All(resources))
                Check(ResourceRows.NameOf(resources, reference), reference);

            if (ResourceRows.Count(resources) == 0) Row(_text.Get("editor_library_empty"), null);
        }

        private async UniTaskVoid Build(CollectionEntry target)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
            {
                if (target == null)
                {
                    var name = string.IsNullOrWhiteSpace(_newName) ? _text.Get("editor_library_new-collection-name") : _newName.Trim();
                    target = await _collections.Create(name);
                    target.Content.Manifest.Authors = _gameData.MetaInfo.Meta.LevelAuthors?.Select(author => (Author)author.Clone()).ToList()
                        ?? target.Content.Manifest.Authors;
                    _buildTarget = target.Directory.FullName;
                }

                var info = _gameData.MetaInfo;
                var store = new DirectoryContentStore(info.LevelDirectory, "level");
                var result = await _collections.CopyInto(target, _gameData.Level.Resources, info.Meta.ResourcesMeta, store,
                    _selection.ToList());

                _logger.InfoKey("editor_library_copied", result.Written.Count, NameOf(target));
                _selection.Clear();
            }

            Rebuild();
        }

        // ==================== Rows ====================

        private string NameOf(CollectionEntry entry)
        {
            var name = entry.Content != null ? _localization.Resolve(entry.Content.Manifest.Name) : null;
            return string.IsNullOrWhiteSpace(name) ? entry.Directory.Name : name;
        }

        private void Check(string name, ResourceRef reference)
        {
            var toggle = new Toggle($"{name}  ·  {_text.Get(ResourceRows.KindKey(reference.Type))}")
            {
                value = _selection.Contains(reference),
            };
            toggle.AddToClassList("runtime-text");
            toggle.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue) _selection.Add(reference);
                else _selection.Remove(reference);
                Rebuild();
            });
            _rows.Add(toggle);
        }

        private VisualElement Row(string name, string detail)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.AddToClassList("container1");

            var label = new Label(name);
            label.AddToClassList("text1");
            label.AddToClassList("runtime-text");
            label.style.flexGrow = 1;
            label.style.flexShrink = 1;
            label.style.whiteSpace = WhiteSpace.Normal;
            row.Add(label);

            if (!string.IsNullOrEmpty(detail))
            {
                var info = new Label(detail);
                info.AddToClassList("text1");
                info.AddToClassList("runtime-text");
                row.Add(info);
            }

            _rows.Add(row);
            return row;
        }

        private Button Button(VisualElement parent, string key, Action onClick)
        {
            var button = new Button(onClick) { text = _text.Get(key) };
            button.AddToClassList("btn1");
            parent.Add(button);
            return button;
        }
    }
}
