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

        public InspectorView(GameData gameData, SelectionService selection, LevelEditor editor,
            OperationPool operationPool, EditorSettings editorSettings, ParentSelectorView parentSelectorView,
            TextureSelectorView textureSelectorView, ColliderSelectorView colliderSelectorView,
            EffectSelectorView effectSelectorView,
            StringLocalizedEditorView stringLocalizedEditorView, FontSelectorView fontSelectorView,
            RegistryManager registryManager, GameResources gameResources, EditorPanelsService panels,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _selection = selection;
            _disposables = new CompositeDisposable(8);

            _rectView = new InspectorRectView(editor, operationPool, editorSettings, gameData, selection, parentSelectorView, root);
            _textureView = new InspectorTextureView(editor, operationPool, editorSettings, gameData, registryManager,
                gameResources, textureSelectorView, colliderSelectorView, root);
            _effectView = new InspectorObjectEffectView(editor, operationPool, editorSettings, gameData,
                registryManager, textureSelectorView, effectSelectorView, panels, root);
            _textView = new InspectorTextView(editor, operationPool, editorSettings, gameData,
                stringLocalizedEditorView, fontSelectorView, root);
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

            _rectView.AddTo(_disposables);
            _textureView.AddTo(_disposables);
            _effectView.AddTo(_disposables);
            _textView.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private void OnAdd(ObjectId objectId)
        {
            var objectType = _gameData.LevelState.Instances.ObjectTypes[objectId];
            var obj = _gameData.Level.Game.Objects[objectId];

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
                default: throw new ArgumentOutOfRangeException();
            }
        }
        private void OnRemove(ObjectId objectId)
        {
            _textView.Unbind();
            _effectView.Unbind();
            _textureView.Unbind();
            _rectView.Unbind();
        }
    }
}