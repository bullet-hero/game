using BH.SDK.Models.Objects;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorRectView : BaseInspectorObjectView<RectObject>
    {
        private readonly Label _briefInfo;
        
        private readonly Button _visible;
        private readonly Button _parent;
        private readonly Button _delete;
        
        private readonly DropdownField _objectType;
        private readonly TextField _objectName;
        
        private readonly IntegerField _startFrame;
        private readonly IntegerField _endFrame;
        private readonly IntegerField _layer;
        
        public InspectorRectView(VisualElement root) : base(root)
        {
            _briefInfo = root.Q<Label>("brief-info");
            
            _visible = root.Q<Button>("inspector-visible");
            _parent = root.Q<Button>("inspector-parent-btn");
            _delete = root.Q<Button>("inspector-delete");
            
            _objectType = root.Q<DropdownField>("inspector-type");
            _objectName = root.Q<TextField>("inspector-name");
            
            _startFrame = root.Q<IntegerField>("inspector-start-frame");
            _endFrame = root.Q<IntegerField>("inspector-end-frame");
            _layer = root.Q<IntegerField>("inspector-layer");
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