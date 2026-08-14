using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorTextView : BaseInspectorObjectView<TextObject>
    {
        private readonly StringLocalizedEditorView _localizedEditor;
        private readonly FontSelectorView _fontSelector;
        private readonly TextAlignmentGridWrapper _alignment;

        private readonly Foldout _foldout;

        private readonly StringValueView _text;
        private readonly Button _fontId;
        private readonly Toggle _wordWrap;

        private readonly TextField _appearingMask;

        private readonly OverrideToggle _textOverride;
        private readonly OverrideToggle _fontIdOverride;
        private readonly OverrideToggle _wordWrapOverride;
        private readonly OverrideToggle _alignmentOverride;
        private readonly OverrideToggle _appearingMaskOverride;

        public InspectorTextView(LevelEditor editor, OperationPool operationPool,
            EditorSettings editorSettings, GameData gameData, StringLocalizedEditorView localizedEditor,
            FontSelectorView fontSelector, VisualElement root) : base(editor, operationPool, editorSettings, gameData, root)
        {
            _localizedEditor = localizedEditor;
            _fontSelector = fontSelector;

            _foldout = root.Q<Foldout>("inspector-text-foldout");

            _text = new StringValueView(root);
            _fontId = root.Q<Button>("inspector-font-id");
            _wordWrap = root.Q<Toggle>("inspector-word-wrap");

            _appearingMask = root.Q<TextField>("inspector-appearing-mask");

            // Delayed, like every other free-text field in the inspector: a mask commits one
            // operation per edit, and per-keystroke that would be one undo step per character.
            _appearingMask.isDelayed = true;
            _appearingMask.maxLength = TextRules.MaxAppearingMask;

            _textOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-text-override"), Names.Text);
            _fontIdOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-font-id-override"), Names.FontResourceId);
            _wordWrapOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-word-wrap-override"), Names.WordWrap);
            _alignmentOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-alignment-override"),
                Names.HorizontalAlignment, Names.VerticalAlignment);
            _appearingMaskOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-appearing-mask-override"), Names.AppearingMask);

            _alignment = new TextAlignmentGridWrapper();
            _alignment.Add(root.Q<Button>("inspector-alignment-LT"), TextObjectHorizontalAlignment.Left, TextObjectVerticalAlignment.Top);
            _alignment.Add(root.Q<Button>("inspector-alignment-CT"), TextObjectHorizontalAlignment.Center, TextObjectVerticalAlignment.Top);
            _alignment.Add(root.Q<Button>("inspector-alignment-RT"), TextObjectHorizontalAlignment.Right, TextObjectVerticalAlignment.Top);
            _alignment.Add(root.Q<Button>("inspector-alignment-LM"), TextObjectHorizontalAlignment.Left, TextObjectVerticalAlignment.Middle);
            _alignment.Add(root.Q<Button>("inspector-alignment-CM"), TextObjectHorizontalAlignment.Center, TextObjectVerticalAlignment.Middle);
            _alignment.Add(root.Q<Button>("inspector-alignment-RM"), TextObjectHorizontalAlignment.Right, TextObjectVerticalAlignment.Middle);
            _alignment.Add(root.Q<Button>("inspector-alignment-LB"), TextObjectHorizontalAlignment.Left, TextObjectVerticalAlignment.Bottom);
            _alignment.Add(root.Q<Button>("inspector-alignment-CB"), TextObjectHorizontalAlignment.Center, TextObjectVerticalAlignment.Bottom);
            _alignment.Add(root.Q<Button>("inspector-alignment-RB"), TextObjectHorizontalAlignment.Right, TextObjectVerticalAlignment.Bottom);

            Hide();
        }

        protected override void BindImpl()
        {
            RefreshFields();

            _text.ValueChanged.Subscribe(OnTextChanged).AddTo(BindDisposables);
            _text.EditLocalizedRequested.Subscribe(_ => OnEditLocalizedRequested()).AddTo(BindDisposables);
            _fontId.SubscribeCallback<ClickEvent>(OnFontIdClicked).AddTo(BindDisposables);
            _wordWrap.SubscribeCallbackValue(OnWordWrapChanged).AddTo(BindDisposables);
            _alignment.Picked.Subscribe(OnAlignmentPicked).AddTo(BindDisposables);
            _appearingMask.SubscribeCallbackValue(OnAppearingMaskChanged).AddTo(BindDisposables);

            // Keeps every field in sync after Undo/Redo (or any other operation touching this same
            // object), same as InspectorRectView's OnOperationApplied - re-Binding/re-SetCurrent is
            // safe/cheap, none of these guard against being refreshed while already bound.
            Editor.AnyApplied.Subscribe(_ => RefreshFields()).AddTo(BindDisposables);
        }
        protected override void UnbindImpl()
        {
            _text.Unbind();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _alignment.Dispose();
        }

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);

        private void RefreshFields()
        {
            _text.Bind(Object.Text);
            _fontId.text = Object.FontResourceId.ToString();
            _wordWrap.SetValueWithoutNotify(Object.WordWrap);
            _alignment.SetCurrent(Object.HorizontalAlignment, Object.VerticalAlignment);

            _appearingMask.SetValueWithoutNotify(Object.AppearingMask);

            _textOverride.Refresh(Object.ObjectId);
            _fontIdOverride.Refresh(Object.ObjectId);
            _wordWrapOverride.Refresh(Object.ObjectId);
            _alignmentOverride.Refresh(Object.ObjectId);
            _appearingMaskOverride.Refresh(Object.ObjectId);
        }

        private void OnTextChanged(IString value)
        {
            var operation = OperationPool.Get<OpLevelObjectText>();
            operation.Init(Object.ObjectId, value);
            Editor.Execute(operation, GameData);
        }
        private void OnEditLocalizedRequested()
        {
            _localizedEditor.Open(Object.Text, OnTextChanged);
        }
        private void OnFontIdClicked(ClickEvent evt)
        {
            _fontSelector.Open(Object.FontResourceId, OnFontPicked);
        }
        private void OnFontPicked(FontResourceId fontResourceId)
        {
            if (fontResourceId == Object.FontResourceId) return;

            var operation = OperationPool.Get<OpLevelObjectFontId>();
            operation.Init(Object.ObjectId, fontResourceId);
            Editor.Execute(operation, GameData);
        }
        private void OnWordWrapChanged(ChangeEvent<bool> evt)
        {
            var operation = OperationPool.Get<OpLevelObjectWordWrap>();
            operation.Init(Object.ObjectId, evt.newValue);
            Editor.Execute(operation, GameData);
        }
        private void OnAlignmentPicked((TextObjectHorizontalAlignment horizontal, TextObjectVerticalAlignment vertical) alignment)
        {
            var operation = OperationPool.Get<OpLevelObjectAlignment>();
            operation.Init(Object.ObjectId, alignment.horizontal, alignment.vertical);
            Editor.Execute(operation, GameData);
        }

        // The fill direction and appearing mode used to live here as object-wide dropdowns. They are
        // per-keyframe now (see FillmentKey/AppearingKey), so they are edited beside their own value
        // in the Keyframe tab - only the mask stays object-wide, being the text's own alphabet.

        private void OnAppearingMaskChanged(ChangeEvent<string> evt)
        {
            var value = evt.newValue ?? string.Empty;
            if (value.Length > TextRules.MaxAppearingMask) value = value[..TextRules.MaxAppearingMask];
            if (value == Object.AppearingMask) return;

            var operation = OperationPool.Get<OpLevelObjectTextAppearingMask>();
            operation.Init(Object.ObjectId, value);
            Editor.Execute(operation, GameData);
        }
    }
}
