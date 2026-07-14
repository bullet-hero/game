using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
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
        private readonly TextureSelectorView _textureSelector;

        private readonly Foldout _foldout;

        private readonly Button _textureId;
        private readonly Image _texturePreview;

        private readonly Button _collisionActive; // TODO this
        private readonly Button _collisionId;
        private readonly Image _collisionPreview;

        public InspectorTextureView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, RegistryManager registryManager, TextureSelectorView textureSelector,
            VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
        {
            _registryManager = registryManager;
            _textureSelector = textureSelector;

            _foldout = root.Q<Foldout>("inspector-texture-foldout");

            _textureId = root.Q<Button>("inspector-texture-id");
            _texturePreview = root.Q<Image>("inspector-texture-preview");

            _collisionActive = root.Q<Button>("inspector-collision");
            _collisionId = root.Q<Button>("inspector-collision-id");
            _collisionPreview = root.Q<Image>("inspector-collision-preview");

            Hide();
        }

        protected override void BindImpl()
        {
            RefreshFields();
            _textureId.SubscribeCallback<ClickEvent>(OnTextureIdClicked).AddTo(BindDisposables);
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
                _texturePreview.image = entry.Item2;
                _texturePreview.uv = new Rect(uv.z, uv.w, uv.x, uv.y);
            }
            else
            {
                _texturePreview.image = null;
            }
        }

        private void OnTextureIdClicked(ClickEvent evt)
        {
            _textureSelector.Open(OnTexturePicked);
        }
        private void OnTexturePicked(int textureResourceId)
        {
            if (textureResourceId == Object.TextureResourceId) return;

            var operation = OperationPool.Get<OpLevelObjectTextureId>();
            operation.Init(Object.ObjectId, textureResourceId);
            Editor.Execute(operation, GameData);
        }

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
    }
}
