using BH.SDK.Models.Objects;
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
        
        public InspectorTextureView(VisualElement root) : base(root)
        {
            _foldout = root.Q<Foldout>("inspector-texture-foldout");
            
            _textureId = root.Q<Button>("inspector-texture-id");
            _texturePreview = root.Q<Button>("inspector-texture-preview");
            
            _collisionActive = root.Q<Button>("inspector-collision");
            _collisionId = root.Q<Button>("inspector-collision-id");
            _collisionPreview = root.Q<Image>("inspector-collision-preview");
        }

        protected override void BindImpl()
        {
            throw new System.NotImplementedException();
        }
        protected override void UnbindImpl()
        {
            throw new System.NotImplementedException();
        }
    }
}