using System;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Enum;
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
        private readonly InspectorTextureView _textureView;
        private readonly InspectorObjectEffectView _effectView;
        private readonly InspectorTextView _textView;
        private readonly InspectorPrefabView _prefabView;

        public InspectorView(GameData gameData, SelectionService selection, LevelEditor editor,
            OperationPool operationPool, EditorSettings editorSettings, ParentSelectorView parentSelectorView,
            TextureSelectorView textureSelectorView, ColliderSelectorView colliderSelectorView,
            EffectSelectorView effectSelectorView, PrefabSelectorView prefabSelectorView,
            PrefabModeService prefabModeService,
            StringLocalizedEditorView stringLocalizedEditorView, FontSelectorView fontSelectorView,
            RegistryManager registryManager, GameResources gameResources, EditorPanelsService panels,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _selection = selection;
            _disposables = new CompositeDisposable(8);

            _rectView = new InspectorRectView(editor, operationPool, editorSettings, gameData, selection, parentSelectorView, prefabModeService, panels, root);
            _textureView = new InspectorTextureView(editor, operationPool, editorSettings, gameData, registryManager,
                gameResources, textureSelectorView, colliderSelectorView, root);
            _effectView = new InspectorObjectEffectView(editor, operationPool, editorSettings, gameData,
                registryManager, textureSelectorView, effectSelectorView, panels, root);
            _textView = new InspectorTextView(editor, operationPool, editorSettings, gameData,
                stringLocalizedEditorView, fontSelectorView, root);
            _prefabView = new InspectorPrefabView(editor, operationPool, editorSettings, gameData,
                prefabSelectorView, prefabModeService, root);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _selection.OnAdd.Subscribe(OnAdd).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnRemove).AddTo(_disposables);

            _rectView.Initialize();
            _textureView.Initialize();
            _effectView.Initialize();
            _textView.Initialize();
            _prefabView.Initialize();

            _rectView.AddTo(_disposables);
            _textureView.AddTo(_disposables);
            _effectView.AddTo(_disposables);
            _textView.AddTo(_disposables);
            _prefabView.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private void OnAdd(ObjectId objectId)
        {
            RectObject obj;
            if (_gameData.ActivePlacement != null && objectId == _gameData.ActivePlacement.ObjectId)
            {
                // The root row in PrefabTimelineView selects the active placement itself - it lives
                // in its own host scope (see GameData.ActivePlacement's own comment), never in
                // ActiveObjectScope (the template currently being edited through it).
                obj = _gameData.ActivePlacement;
            }
            // TryGetValue, not the indexer: while in Prefab Mode (ActiveObjectScope == a Prefab
            // template), a raw 3D-canvas click still resolves against whatever is actually
            // RENDERED - i.e. a real, level-scoped materialized object (see PrefabMaterializer) -
            // never a template-only inner id, since those have no independent visual identity of
            // their own. Such a click's id genuinely doesn't exist in the current scope; ignore it
            // rather than crash. Selecting a template's own inner objects only ever happens through
            // PrefabTimelineView, whose clip ids are already correctly scoped.
            else if (!_gameData.ActiveObjectScope.Objects.TryGetValue(objectId, out obj))
            {
                return;
            }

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
                case ObjectType.TextureObject:
                {
                    _rectView.Bind(obj);
                    _textureView.Bind((TextureObject)obj);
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
        private void OnRemove(ObjectId objectId)
        {
            _textView.Unbind();
            _effectView.Unbind();
            _textureView.Unbind();
            _prefabView.Unbind();
            _rectView.Unbind();
        }
    }
}