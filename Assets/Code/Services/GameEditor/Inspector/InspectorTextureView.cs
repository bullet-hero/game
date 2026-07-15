using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorTextureView : BaseInspectorObjectView<TextureObject>
    {
        private readonly RegistryManager _registryManager;
        private readonly GameResources _gameResources;
        private readonly TextureSelectorView _textureSelector;
        private readonly ColliderSelectorView _colliderSelector;

        private readonly Foldout _foldout;

        private readonly Button _textureId;
        private readonly Image _texturePreview;

        private readonly Button _collisionActive;
        private readonly Button _collisionId;
        private readonly ColliderPreviewCanvas _collisionPreview;

        public InspectorTextureView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, RegistryManager registryManager, GameResources gameResources,
            TextureSelectorView textureSelector, ColliderSelectorView colliderSelector,
            VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
        {
            _registryManager = registryManager;
            _gameResources = gameResources;
            _textureSelector = textureSelector;
            _colliderSelector = colliderSelector;

            _foldout = root.Q<Foldout>("inspector-texture-foldout");

            _textureId = root.Q<Button>("inspector-texture-id");
            _texturePreview = root.Q<Image>("inspector-texture-preview");

            _collisionActive = root.Q<Button>("inspector-collision");
            _collisionId = root.Q<Button>("inspector-collision-id");

            _collisionPreview = new ColliderPreviewCanvas(editorSettings);
            _collisionPreview.style.width = Length.Percent(100);
            _collisionPreview.style.height = Length.Percent(100);
            root.Q<VisualElement>("inspector-collision-preview").Add(_collisionPreview);

            Hide();
        }

        protected override void BindImpl()
        {
            RefreshFields();
            _textureId.SubscribeCallback<ClickEvent>(OnTextureIdClicked).AddTo(BindDisposables);
            _collisionActive.SubscribeCallback<ClickEvent>(OnCollisionActiveClicked).AddTo(BindDisposables);
            _collisionId.SubscribeCallback<ClickEvent>(OnCollisionIdClicked).AddTo(BindDisposables);
            Editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(BindDisposables);
        }
        protected override void UnbindImpl()
        {
        }

        private void OnOperationApplied(LevelEditorOperation operation) => RefreshFields();

        private void RefreshFields()
        {
            _textureId.text = $"TextureId={Object.TextureResourceId}";

            if (_registryManager.Textures.Indexes.TryGetValue(Object.TextureResourceId, out var entry))
            {
                var uv = entry.Item3; // (scale.x, scale.y, offset.z, offset.w) — see TextureRegistry.Register

                // Every game-defined texture preset shares the SAME atlas Texture (see
                // RegistryManager.RegisterGameDefined) and only differs by `uv` - re-assigning the
                // identical Texture reference doesn't reliably repaint the Image's UV-mapped mesh,
                // so force a real "changed" transition by clearing it first.
                _texturePreview.image = null;
                _texturePreview.image = entry.Item2;
                _texturePreview.uv = new Rect(uv.z, uv.w, uv.x, uv.y);
            }
            else
            {
                _texturePreview.image = null;
            }

            _collisionActive.style.backgroundImage = Object.Collider ? EditorSettings.CollisionEnable : EditorSettings.CollisionDisable;
            _collisionId.text = $"CollisionId={Object.ColliderId}";
            _collisionPreview.SetTriangles(ColliderPreviewUtils.GetTriangles(_gameResources, GameData, Object.ColliderId));
        }

        private void OnTextureIdClicked(ClickEvent evt)
        {
            _textureSelector.Open(Object.TextureResourceId, OnTexturePicked);
        }
        private void OnTexturePicked(int textureResourceId)
        {
            if (textureResourceId == Object.TextureResourceId) return;

            var operation = OperationPool.Get<OpLevelObjectTextureId>();
            operation.Init(Object.ObjectId, textureResourceId);
            Editor.Execute(operation, GameData);
        }

        private void OnCollisionActiveClicked(ClickEvent evt)
        {
            var operation = OperationPool.Get<OpLevelObjectCollider>();
            operation.Init(Object.ObjectId, !Object.Collider);
            Editor.Execute(operation, GameData);
        }

        private void OnCollisionIdClicked(ClickEvent evt)
        {
            _colliderSelector.Open(Object.ColliderId, OnColliderPicked);
        }
        private void OnColliderPicked(int colliderId)
        {
            if (colliderId == Object.ColliderId) return;

            var operation = OperationPool.Get<OpLevelObjectColliderId>();
            operation.Init(Object.ObjectId, colliderId);
            Editor.Execute(operation, GameData);
        }

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
    }
}
