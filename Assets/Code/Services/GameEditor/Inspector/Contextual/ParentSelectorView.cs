using System;
using System.Collections.Generic;
using System.Linq;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal "pick an object" list — opened with the id of the object being edited and a
    /// callback for the chosen result. Currently only used for re-parenting (InspectorRectView),
    /// but deliberately callback-based rather than tied to any specific operation, so it can be
    /// reused for other "pick an object" pickers later.
    /// </summary>
    public class ParentSelectorView : View
    {
        private readonly GameData _gameData;
        private readonly ObjectSearchService _searchService;
        private readonly EditorSettings _editorSettings;

        private readonly TextField _search;
        private readonly Button _noParent;
        private readonly Button _prefabRootParent;
        private readonly Button _cameraParent;
        private readonly ListView _listView;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly List<ObjectSearchEntry> _results = new();
        private readonly CompositeDisposable _disposables = new(8);

        private ObjectId _currentObjectId = ObjectId.Null;
        private Action<ObjectId> _onPicked;

        public ParentSelectorView(GameData gameData, ObjectSearchService searchService, EditorSettings editorSettings,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _searchService = searchService;
            _editorSettings = editorSettings;

            _search = Root.Q<TextField>("search");
            _noParent = Root.Q<Button>("no-parent");
            _prefabRootParent = Root.Q<Button>("prefab-root-parent");
            _cameraParent = Root.Q<Button>("camera-parent");
            _listView = Root.Q<ListView>("content-list");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _listView.makeItem = MakeItem;
            _listView.bindItem = BindItem;
            _listView.itemsSource = _results;
            _listView.selectionType = SelectionType.Single;
            _listView.itemsChosen += OnItemsChosen;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _search.SubscribeCallbackValue(OnSearchChanged).AddTo(_disposables);
            _noParent.SubscribeCallback<ClickEvent>(OnNoParentClicked).AddTo(_disposables);
            _prefabRootParent.SubscribeCallback<ClickEvent>(OnPrefabRootParentClicked).AddTo(_disposables);
            _cameraParent.SubscribeCallback<ClickEvent>(OnCameraParentClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _currentObjectId = ObjectId.Null;
            _onPicked = null;
            _results.Clear();
            _search.SetValueWithoutNotify(string.Empty);
        }

        /// <summary> Opens the picker for objectId (excluded from the list along with its own descendants — see ObjectSearchService.IsSameOrDescendant), invoking onPicked with the chosen parent id ("No Parent"/"Prefab Root" -> ObjectId.Null/ObjectId.PrefabRoot, both of which resolve identically once materialized - see PrefabMaterializer.RemapParents) once, or never if cancelled/closed. </summary>
        public void Open(ObjectId objectId, Action<ObjectId> onPicked)
        {
            // Defensive: a caller could pass an id that doesn't live in ActiveObjectScope (e.g. the
            // active placement itself, which lives in its own host scope - see
            // GameData.ActivePlacement's own comment) - InspectorRectView already disables its
            // "parent" button for that specific case, but this guard keeps Open() itself safe for
            // any future caller too, instead of throwing KeyNotFoundException.
            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(objectId, out var child)) return;

            _currentObjectId = objectId;
            _onPicked = onPicked;
            _search.SetValueWithoutNotify(string.Empty);

            _noParent.text = $"No Parent (object is {child.StartFrame}-{child.EndFrame})";

            // Prefab Root only makes sense inside a Prefab template (see ObjectId.PrefabRoot's own
            // doc comment); Camera is a level-global reserved object with no meaning inside one -
            // the author explicitly asked for these to be mutually exclusive, not just "both work,
            // pick either" (see root CLAUDE.md's Prefab-system plan / this request's own wording).
            var inPrefabMode = _gameData.ActivePrefabId != null;
            _prefabRootParent.style.display = inPrefabMode ? DisplayStyle.Flex : DisplayStyle.None;
            _cameraParent.style.display = inPrefabMode ? DisplayStyle.None : DisplayStyle.Flex;

            Refresh(string.Empty).Forget();
            Show();
        }

        // ObjectSearchService.SearchObjectsAsync supersedes any previous still-in-flight call on
        // its own, so overlapping Refresh calls (fast typing) are already safe — no debounce/
        // cancellation needed here, just await-then-refresh.
        private void OnSearchChanged(ChangeEvent<string> evt) => Refresh(evt.newValue).Forget();
        private async UniTask Refresh(string filter)
        {
            await _searchService.SearchObjectsAsync(_results, filter, _currentObjectId);
            _listView.RefreshItems();
        }

        private VisualElement MakeItem() => _editorSettings.ParentSelectorItemTemplate.Instantiate();
        private void BindItem(VisualElement element, int index)
        {
            var entry = _results[index];
            element.Q<Label>("name").text = $"{entry.Name} ({entry.ObjectId})";
            element.Q<Label>("frame-range").text = $"{entry.StartFrame}-{entry.EndFrame}";

            var logoType = FrameHierarchyEntry.ConvertObject(entry.Type);
            element.Q<Image>("logo").image = _editorSettings.ObjectTypeLogos[(int)logoType];
        }

        private void OnItemsChosen(IEnumerable<object> chosen)
        {
            if (chosen.FirstOrDefault() is ObjectSearchEntry entry)
                Pick(entry.ObjectId);
        }
        private void OnNoParentClicked(ClickEvent evt) => Pick(ObjectId.Null);
        // Explicit alias for "attach to this placement's root" - resolves identically to No Parent
        // once materialized (see PrefabMaterializer.RemapParents), only shown in Prefab Mode.
        private void OnPrefabRootParentClicked(ClickEvent evt) => Pick(ObjectId.PrefabRoot);
        // The camera is a reserved slot (ObjectId.Camera), not a regular authored object, so it
        // never shows up in the searchable list (ObjectSearchService only knows about
        // ActiveObjectScope.Objects entries) - always exists at level scope, so it's offered as its
        // own fixed option there (hidden entirely in Prefab Mode - see Open()).
        private void OnCameraParentClicked(ClickEvent evt) => Pick(ObjectId.Camera);
        private void OnCancelClicked(ClickEvent evt) => Hide();

        private void Pick(ObjectId parentObjectId)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(parentObjectId);
        }
    }
}
