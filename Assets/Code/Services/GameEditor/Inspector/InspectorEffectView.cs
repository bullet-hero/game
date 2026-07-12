using BH.SDK.Models.Objects;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorEffectView : BaseInspectorObjectView<EffectObject>
    {
        private readonly Foldout _foldout;

        private readonly Button _hasStopTime;
        private readonly IntegerField _stopTime;
        
        private readonly IntegerField _particleCount;
        private readonly Button _textureId;
        private readonly Image _texturePreview;

        private readonly Button _parameters;
        
        public InspectorEffectView(VisualElement root) : base(root)
        {
            _foldout = root.Q<Foldout>("inspector-effect-foldout");
            
            _hasStopTime = root.Q<Button>("inspector-effect-has-stop-time");
            _stopTime = root.Q<IntegerField>("inspector-effect-stop-time");
            
            _particleCount = root.Q<IntegerField>("inspector-effect-particle-count");
            _textureId = root.Q<Button>("inspector-effect-texture-id");
            _texturePreview = root.Q<Image>("inspector-effect-texture-preview");
            
            _parameters = root.Q<Button>("inspector-effect-parameters");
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