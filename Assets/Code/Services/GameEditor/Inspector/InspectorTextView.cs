using BH.SDK.Models.Objects;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorTextView : BaseInspectorObjectView<TextObject>
    {
        private readonly Foldout _foldout;

        private readonly TextField _text;
        private readonly Button _fontId;
        private readonly Toggle _wordWrap;

        private readonly Button _alignmentLT;
        private readonly Button _alignmentCT;
        private readonly Button _alignmentRT;
        private readonly Button _alignmentLM;
        private readonly Button _alignmentCM;
        private readonly Button _alignmentRM;
        private readonly Button _alignmentLB;
        private readonly Button _alignmentCB;
        private readonly Button _alignmentRB;
        
        public InspectorTextView(VisualElement root) : base(root)
        {
            _foldout = root.Q<Foldout>("inspector-text-foldout");
            
            _text = root.Q<TextField>("inspector-text");
            _fontId = root.Q<Button>("inspector-font-id");
            _wordWrap = root.Q<Toggle>("inspector-word-wrap");
            
            _alignmentLT = root.Q<Button>("inspector-alignment-LT");
            _alignmentCT = root.Q<Button>("inspector-alignment-CT");
            _alignmentRT = root.Q<Button>("inspector-alignment-RT");
            _alignmentLM = root.Q<Button>("inspector-alignment-LM");
            _alignmentCM = root.Q<Button>("inspector-alignment-CM");
            _alignmentRM = root.Q<Button>("inspector-alignment-RM");
            _alignmentLB = root.Q<Button>("inspector-alignment-LB");
            _alignmentCB = root.Q<Button>("inspector-alignment-CB");
            _alignmentRB = root.Q<Button>("inspector-alignment-RB");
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