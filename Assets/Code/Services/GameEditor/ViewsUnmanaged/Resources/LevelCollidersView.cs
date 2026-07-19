using System;
using System.Collections.Generic;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Lists the current level's CompositeColliders. Doesn't fit BaseLevelResourceView (no
    /// file/URI/browse/reimport concept — colliders are pure in-editor-authored data) so it's a
    /// standalone View; Add/Edit both hand off to CompositeColliderEditorView, Remove goes
    /// straight through LevelCollidersService.
    /// </summary>
    public class LevelCollidersView : View
    {
        private readonly GameData _gameData;
        private readonly LevelCollidersService _collidersService;
        private readonly CompositeColliderEditorView _editor;
        private readonly EditorSettings _editorSettings;

        private readonly ListView _list;
        private readonly Button _add;

        // Level.Resources.CompositeShapes is a Dictionary<ColliderId,CompositeCollider> (unordered,
        // not IList) - ListView needs an IList itemsSource, so this is a snapshot rebuilt in
        // Refresh() and read positionally in BindItem - same approach as LevelThemesView.
        private readonly List<CompositeCollider> _colliders = new();

        private readonly CompositeDisposable _disposables = new(8);

        public LevelCollidersView(GameData gameData, LevelCollidersService collidersService,
            CompositeColliderEditorView editor, EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _collidersService = collidersService;
            _editor = editor;
            _editorSettings = editorSettings;

            _list = Root.Q<ListView>("resources-colliders-list");
            _add = Root.Q<Button>("resources-colliders-add");

            _list.makeItem = MakeItem;
            _list.bindItem = BindItem;
            _list.selectionType = SelectionType.None;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _add.SubscribeCallback<ClickEvent>(OnAddClicked).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh();
        }

        private void Refresh()
        {
            if (!_gameData.ValidLevel) return;
            _colliders.Clear();
            _colliders.AddRange(_gameData.Level.Resources.CompositeShapes.Values);
            _list.itemsSource = _colliders;
            _list.RefreshItems();
        }

        // Same "wire once in MakeItem, repoint via ItemState in BindItem" pattern as
        // BaseLevelResourceView — avoids stacking click handlers on pooled/reused rows. The row
        // itself is the "open editor" button; remove stops propagation so it doesn't also open it.
        private VisualElement MakeItem()
        {
            var element = _editorSettings.LevelColliderItemTemplate.Instantiate();
            var state = new ItemState();
            element.userData = state;
            element.RegisterCallback<ClickEvent>(_ => state.OnEdit?.Invoke());
            element.Q<Button>("remove").RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                state.OnRemove?.Invoke();
            });
            return element;
        }
        private sealed class ItemState
        {
            public Action OnEdit;
            public Action OnRemove;
        }
        private void BindItem(VisualElement element, int index)
        {
            var collider = _colliders[index];
            var name = string.IsNullOrEmpty(collider.ColliderName) ? "(unnamed)" : collider.ColliderName;
            element.Q<Label>("name").text = $"{name} ({collider.ColliderId}): {collider.Triangles.Count} triangles";

            var state = (ItemState)element.userData;
            state.OnEdit = () => _editor.OpenExisting(collider.ColliderId, collider.ColliderName, collider.Triangles, Refresh);
            state.OnRemove = () =>
            {
                _collidersService.RemoveCollider(collider.ColliderId);
                Refresh();
            };
        }

        private void OnAddClicked(ClickEvent evt) => _editor.OpenNew(Refresh);
    }
}
