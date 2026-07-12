using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorTextureView : BaseInspectorObjectView<TextureObject>
    {
        private readonly Foldout _foldout;

        private readonly Button _textureId;
        private readonly Button _texturePreview;

        private readonly Button _collisionActive;
        private readonly Button _collisionId;
        private readonly Image _collisionPreview;

        public InspectorTextureView(LevelEditor editor, OperationPool operationPool,
            EditorSettings editorSettings, GameData gameData, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
        {
            _foldout = root.Q<Foldout>("inspector-texture-foldout");
            
            _textureId = root.Q<Button>("inspector-texture-id");
            _texturePreview = root.Q<Button>("inspector-texture-preview");
            
            _collisionActive = root.Q<Button>("inspector-collision");
            _collisionId = root.Q<Button>("inspector-collision-id");
            _collisionPreview = root.Q<Image>("inspector-collision-preview");

            Hide();
        }

        protected override void BindImpl()
        {
            
        }
        protected override void UnbindImpl()
        {
            
        }

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
    }
}