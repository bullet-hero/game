using System;
using System.Collections.Generic;
using BH.Core.Services;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Utils;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    // THE FOUR LIBRARY BROWSERS WERE ONE CLASS FOUR TIMES, differing in a name expression and a
    // dictionary. With collections they would also have had to learn sources, filtering, read-only rows
    // and closure imports four times over, so the class is written once and each kind supplies only
    // what is genuinely its own: its row template, its list element and how one of its models is named.
    //
    // A ROW IS AN ENTRY, NOT AN ID. The same id can be offered by the personal library and by a
    // collection at once, and they may differ; picking a row imports THAT entry, from its own
    // collection, with everything it needs (CollectionImportService), and a row whose source the
    // author filtered out is simply not listed.
    //
    // SOURCE CHIPS ARE BUILT HERE, IN CODE, into a row inserted under the title - the level browser's
    // shape (LevelBrowserView.BuildSourceChips) on a smaller scale: one toggle per source that currently
    // offers anything, all on, and the last one on cannot be switched off.

    /// <summary> A modal browser over one kind of the device library, personal and collections alike. </summary>
    public abstract class LibraryBrowserView<TId, TModel> : View where TModel : class
    {
        private readonly ResourceLibrary<TId, TModel> _library;
        private readonly CollectionImportService _importer;
        private readonly BusyGateService _busy;
        private readonly KeybindingsService _keybindings;
        private readonly VisualTreeAsset _itemTemplate;
        private readonly LocalizationService _localization;

        /// <summary> For a row's text and the chips' labels. </summary>
        protected readonly ILocalizedText Text;

        /// <summary> For whether a row is already in the open level. </summary>
        protected readonly GameData GameData;

        private readonly ListView _list;
        private readonly VisualElement _chips;
        private readonly Button _refresh;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly AsyncRunner _fetchRunner;
        private readonly CompositeDisposable _disposables = new(8);
        private readonly List<LibraryEntry<TModel>> _shown = new();
        private readonly HashSet<string> _hiddenSources = new();

        private IDisposable _cancelDisposable;
        private Action _onImported;

        protected LibraryBrowserView(ResourceLibrary<TId, TModel> library, CollectionImportService importer,
            GameData gameData, BusyGateService busy, ILocalizedText text, LocalizationService localization,
            KeybindingsService keybindings, VisualTreeAsset itemTemplate, string listName, VisualElement root)
            : base(root)
        {
            _localization = localization;
            _library = library;
            _importer = importer;
            GameData = gameData;
            _busy = busy;
            Text = text;
            _keybindings = keybindings;
            _itemTemplate = itemTemplate;

            _fetchRunner = new AsyncRunner(Fetch);

            _list = Root.Q<ListView>(listName);
            _refresh = Root.Q<Button>("refresh");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _chips = new VisualElement();
            _chips.style.flexDirection = FlexDirection.Row;
            _chips.style.flexWrap = Wrap.Wrap;
            _chips.style.justifyContent = Justify.Center;
            var window = Root.Q("window");
            window.Insert(Math.Min(1, window.childCount), _chips);

            _list.itemsSource = _shown;
            _list.makeItem = MakeItem;
            _list.bindItem = BindItem;
            _list.selectionType = SelectionType.None;
        }

        /// <summary> What a row says about one model. </summary>
        protected abstract string RowText(TModel model);

        /// <summary> Whether the open level already holds a resource with this model's id. </summary>
        protected abstract bool IsInLevel(TModel model);

        /// <summary> The model as a typed resource reference. </summary>
        protected abstract ResourceRef RefOf(TModel model);

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _refresh.SubscribeCallback<ClickEvent>(_ => _fetchRunner.CallAsync()).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
            _library.EntriesUpdated.Subscribe(_ => Rebuild()).AddTo(_disposables);
            _fetchRunner.AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every modal in
        // this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
            Rebuild();
            _fetchRunner.CallAsync();
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _fetchRunner.Cancel();
            _onImported = null;
        }

        /// <summary> Opens the browser, invoking onImported once something was imported. </summary>
        public void Open(Action onImported)
        {
            _onImported = onImported;
            Show();
        }

        // A refresh re-reads the collections too: the browser is where an author comes to see what a
        // new subscription or a dropped-in folder brought, and the personal half alone would not show it.
        private async UniTask Fetch(System.Threading.CancellationToken token)
        {
            await _library.Collections.Fetch(token);
            await _library.Fetch(token);
        }

        private void Rebuild()
        {
            BuildChips();

            _shown.Clear();
            foreach (var entry in _library.Entries)
                if (!_hiddenSources.Contains(entry.RootId))
                    _shown.Add(entry);

            _list.RefreshItems();
        }

        private void BuildChips()
        {
            var sources = new List<string>();
            foreach (var entry in _library.Entries)
                if (!sources.Contains(entry.RootId))
                    sources.Add(entry.RootId);

            _chips.Clear();
            if (sources.Count < 2) return; // one source needs no filter

            foreach (var source in sources)
            {
                var id = source;
                var chip = new Toggle(Text.GetOr("editor_library-source_" + id, id))
                {
                    value = !_hiddenSources.Contains(id),
                };
                chip.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue) _hiddenSources.Remove(id);
                    else if (_hiddenSources.Count + 1 < sources.Count) _hiddenSources.Add(id);
                    else chip.SetValueWithoutNotify(true); // the last one on stays on

                    Rebuild();
                });
                _chips.Add(chip);
            }
        }

        private VisualElement MakeItem()
        {
            var element = _itemTemplate.Instantiate();
            var state = new ItemState();
            element.userData = state;
            element.RegisterCallback<ClickEvent>(_ => state.OnPick?.Invoke());
            element.Q<Button>("delete").RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                state.OnDelete?.Invoke();
            });
            return element;
        }

        private sealed class ItemState
        {
            public Action OnPick;
            public Action OnDelete;
        }

        private void BindItem(VisualElement element, int index)
        {
            var entry = _shown[index];
            var manifest = entry.Collection?.Content?.Manifest;
            var source = manifest != null ? _localization.Resolve(manifest.Name) : null;
            var row = RowText(entry.Model);
            element.Q<Label>("name").text = string.IsNullOrEmpty(source)
                ? row
                : Text.Get("editor_library_row-in-collection", row, source);

            var inLevel = GameData.ValidLevel && IsInLevel(entry.Model);
            element.Q<Label>("in-level").style.display = inLevel ? DisplayStyle.Flex : DisplayStyle.None;
            element.Q<Button>("delete").style.display = entry.IsWritable ? DisplayStyle.Flex : DisplayStyle.None;

            var state = (ItemState)element.userData;
            state.OnPick = () => Pick(entry).Forget();
            state.OnDelete = () => Delete(entry).Forget();
        }

        // A row button is pooled and rebound, so the busy slot is its whole guard.
        private async UniTaskVoid Delete(LibraryEntry<TModel> entry)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using (slot)
                await _library.Delete(entry);
        }

        private async UniTaskVoid Pick(LibraryEntry<TModel> entry)
        {
            if (!_busy.TryEnter(out var slot)) return;

            bool imported;
            using (slot)
            {
                var source = entry.Collection?.Content ?? CollectionImportService.FromLibrary(entry.Model);
                imported = await _importer.ImportAsync(source, new[] { RefOf(entry.Model) });
            }

            if (!imported) return;

            var callback = _onImported;
            Hide();
            callback?.Invoke();
        }
    }
}
