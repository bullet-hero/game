using System;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorView : View
    {
        private readonly GameData _gameData;
        private readonly SelectionService _selection;
        private readonly CompositeDisposable _disposables;

        private readonly InspectorRectView _rectView;
        private readonly InspectorShapeView _shapeView;
        private readonly InspectorObjectEffectView _effectView;
        private readonly InspectorTextView _textView;
        private readonly InspectorPrefabView _prefabView;

        private readonly VisualElement _scrollView;
        private readonly VisualElement _placeholder;

        public InspectorView(GameData gameData, SelectionService selection, LevelEditor editor,
            OperationPool operationPool, EditorSettings editorSettings, ParentSelectorView parentSelectorView,
            TextureSelectorView textureSelectorView, ShapeSelectorView colliderSelectorView,
            EffectSelectorView effectSelectorView, PrefabSelectorView prefabSelectorView,
            PrefabModeService prefabModeService,
            StringLocalizedEditorView stringLocalizedEditorView, FontSelectorView fontSelectorView,
            RegistryManager registryManager, GameResources gameResources, EditorPanelsService panels,
            FrameSpanContextService spanContext,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _selection = selection;
            _disposables = new CompositeDisposable(8);

            _rectView = new InspectorRectView(editor, operationPool, editorSettings, gameData, selection, parentSelectorView, prefabModeService, panels, spanContext, root);
            _shapeView = new InspectorShapeView(editor, operationPool, editorSettings, gameData, registryManager,
                gameResources, textureSelectorView, colliderSelectorView, root);
            _effectView = new InspectorObjectEffectView(editor, operationPool, editorSettings, gameData,
                registryManager, gameResources, textureSelectorView, colliderSelectorView,
                effectSelectorView, panels, root);
            _textView = new InspectorTextView(editor, operationPool, editorSettings, gameData,
                stringLocalizedEditorView, fontSelectorView, root);
            _prefabView = new InspectorPrefabView(editor, operationPool, editorSettings, gameData,
                prefabSelectorView, prefabModeService, selection, root);

            _scrollView = root.Q<VisualElement>("inspector-scrollview");
            _placeholder = root.Q<VisualElement>("inspector-object-placeholder");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _selection.OnAdd.Subscribe(OnAdd).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnRemove).AddTo(_disposables);

            UpdateSelectionVisibility(_selection.SelectedCount > 0);

            _rectView.Initialize();
            _shapeView.Initialize();
            _effectView.Initialize();
            _textView.Initialize();
            _prefabView.Initialize();

            _rectView.AddTo(_disposables);
            _shapeView.AddTo(_disposables);
            _effectView.AddTo(_disposables);
            _textView.AddTo(_disposables);
            _prefabView.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private void UpdateSelectionVisibility(bool hasSelection)
        {
            _scrollView.style.display = hasSelection ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = hasSelection ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void OnAdd(ObjectId objectId)
        {
            // TryGetValue, not the indexer: a raw 3D-canvas click still resolves against whatever is
            // actually RENDERED - i.e. a real, level-scoped materialized object (see
            // PrefabMaterializer) - which can legitimately not exist in ActiveObjectScope in edge
            // cases; ignore it rather than crash. Prefab-template objects never reach here at all
            // any more - PrefabTimelineView binds them directly via BindPrefabObject, bypassing
            // SelectionService entirely (see that type's own header comment).
            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(objectId, out var obj)) return;

            UpdateSelectionVisibility(true);
            BindObjectImpl(obj);
        }
        private void OnRemove(ObjectId objectId)
        {
            UnbindObjectImpl();
            if (_selection.SelectedCount == 0) UpdateSelectionVisibility(false);
        }

        /// <summary> Direct entry point for PrefabTimelineView - bypasses SelectionService entirely
        /// (Prefab Mode never shares selection with the rest of the editor). </summary>
        public void BindPrefabObject(RectObject obj)
        {
            UpdateSelectionVisibility(true);
            BindObjectImpl(obj);
        }
        public void UnbindPrefabObject()
        {
            UnbindObjectImpl();
            UpdateSelectionVisibility(false);
        }

        private void BindObjectImpl(RectObject obj)
        {
            // Read the type off the model directly, not LevelState.Instances.ObjectTypes - an inner
            // template object selected while in Prefab Mode has no LevelState entry at all (see
            // BH.Core.Services.PrefabMaterializer's own doc comment on why materialization is
            // edit-time only).
            var objectType = obj.GetModelType();

            switch (objectType)
            {
                case ObjectType.RectObject:
                {
                    _rectView.Bind(obj);
                    break;
                }
                case ObjectType.ShapeObject:
                {
                    _rectView.Bind(obj);
                    _shapeView.Bind((ShapeObject)obj);
                    break;
                }
                case ObjectType.EffectObject:
                {
                    _rectView.Bind(obj);
                    _effectView.Bind((EffectObject)obj);
                    break;
                }
                case ObjectType.TextObject:
                {
                    _rectView.Bind(obj);
                    _textView.Bind((TextObject)obj);
                    break;
                }
                case ObjectType.PrefabObject:
                {
                    _rectView.Bind(obj);
                    _prefabView.Bind((PrefabObject)obj);
                    break;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        private void UnbindObjectImpl()
        {
            _textView.Unbind();
            _effectView.Unbind();
            _shapeView.Unbind();
            _prefabView.Unbind();
            _rectView.Unbind();
        }
    }
}