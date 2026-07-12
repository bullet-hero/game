using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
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

        public InspectorTextView(LevelEditor editor, OperationPool operationPool,
            EditorSettings editorSettings, GameData gameData, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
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