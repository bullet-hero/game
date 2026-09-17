using System;
using System.Collections.Generic;
using BH.GameEditor.Composites.Fields;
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
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorTextView : BaseInspectorObjectView<TextObject>
    {
        private readonly StringLocalizedEditorView _localizedEditor;
        private readonly SearchPickerView _picker;
        private readonly ReferenceNameService _names;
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
            SearchPickerView picker, ReferenceNameService names,
            VisualElement root, ILocalizedText text)
            : base(editor, operationPool, editorSettings, gameData, text, root)
        {
            _localizedEditor = localizedEditor;
            _picker = picker;
            _names = names;

            _foldout = root.Q<Foldout>("inspector-text-foldout");

            _text = new StringValueView(root, text);
            _fontId = root.Q<Button>("inspector-font-id");
            _wordWrap = root.Q<Toggle>("inspector-word-wrap");

            _appearingMask = root.Q<TextField>("inspector-appearing-mask");

            // Delayed, like every other free-text field in the inspector: a mask commits one
            // operation per edit, and per-keystroke that would be one undo step per character.
            _appearingMask.isDelayed = true;
            _appearingMask.maxLength = TextRules.MaxAppearingMask;

            _textOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-text-override"), ModificationFields.Text);
            _fontIdOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-font-id-override"), ModificationFields.FontResourceId);
            _wordWrapOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-word-wrap-override"), ModificationFields.WordWrap);
            _alignmentOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-alignment-override"),
                ModificationFields.HorizontalAlignment, ModificationFields.VerticalAlignment);
            _appearingMaskOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-appearing-mask-override"), ModificationFields.AppearingMask);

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
            var objects = Objects;
            if (objects.Count == 0) return;

            // Text is a polymorphic IString (plain or localized), so agreement is compared on what
            // the editor actually shows rather than on reference identity.
            _text.Bind(Object.Text);
            _text.SetMixed(!MixedValue.AllEqual(objects, o => o.Text?.ToString()));

            MixedValueUI.Write(_fontId, !MixedValue.AllEqual(objects, o => o.FontResourceId),
                _names.Format(Loc.Get("field_common_font"), Object.FontResourceId));

            var wrapAgrees = MixedValue.TryGetCommon(objects, o => o.WordWrap, out var commonWrap);
            MixedValueUI.Write(_wordWrap, !wrapAgrees, commonWrap);

            // Horizontal and Vertical are one logical field here (OpLevelObjectAlignment edits them
            // atomically), so the grid is mixed if either axis disagrees - there is no cell that
            // could show "these agree on the row but not the column".
            if (MixedValue.AllEqual(objects, o => o.HorizontalAlignment)
                && MixedValue.AllEqual(objects, o => o.VerticalAlignment))
                _alignment.SetCurrent(Object.HorizontalAlignment, Object.VerticalAlignment);
            else _alignment.SetMixed();

            MixedValueUI.Write(_appearingMask, !MixedValue.AllEqual(objects, o => o.AppearingMask),
                Object.AppearingMask);

            _textOverride.Refresh(ObjectIds);
            _fontIdOverride.Refresh(ObjectIds);
            _wordWrapOverride.Refresh(ObjectIds);
            _alignmentOverride.Refresh(ObjectIds);
            _appearingMaskOverride.Refresh(ObjectIds);
        }

        private void OnTextChanged(IString value)
        {
            ExecuteForAll<OpLevelObjectText>((operation, obj) => operation.Init(obj.ObjectId, value));
        }
        private void OnEditLocalizedRequested()
        {
            _localizedEditor.Open(Object.Text, OnTextChanged);
        }
        private void OnFontIdClicked(ClickEvent evt)
        {
            _picker.Open(SearchPickerRequest.For(SearchDomain.Font,
                SearchPayload.Of(Object.FontResourceId),
                payload => OnFontPicked(payload.AsFontResourceId())));
        }
        private void OnFontPicked(FontResourceId fontResourceId)
        {
            ExecuteForAll<OpLevelObjectFontId>((operation, obj) =>
            {
                if (obj.FontResourceId == fontResourceId) return false;
                operation.Init(obj.ObjectId, fontResourceId);
                return true;
            });
        }
        private void OnWordWrapChanged(ChangeEvent<bool> evt)
        {
            var value = evt.newValue;
            ExecuteForAll<OpLevelObjectWordWrap>((operation, obj) =>
            {
                if (obj.WordWrap == value) return false;
                operation.Init(obj.ObjectId, value);
                return true;
            });
        }
        private void OnAlignmentPicked((TextObjectHorizontalAlignment horizontal, TextObjectVerticalAlignment vertical) alignment)
        {
            ExecuteForAll<OpLevelObjectAlignment>((operation, obj) =>
            {
                if (obj.HorizontalAlignment == alignment.horizontal
                    && obj.VerticalAlignment == alignment.vertical) return false;
                operation.Init(obj.ObjectId, alignment.horizontal, alignment.vertical);
                return true;
            });
        }

        // The fill direction and appearing mode used to live here as object-wide dropdowns. They are
        // per-keyframe now (see FillmentKey/AppearingKey), so they are edited beside their own value
        // in the Keyframe tab - only the mask stays object-wide, being the text's own alphabet.

        private void OnAppearingMaskChanged(ChangeEvent<string> evt)
        {
            var value = evt.newValue ?? string.Empty;
            if (value.Length > TextRules.MaxAppearingMask) value = value[..TextRules.MaxAppearingMask];

            ExecuteForAll<OpLevelObjectTextAppearingMask>((operation, obj) =>
            {
                if (obj.AppearingMask == value) return false;
                operation.Init(obj.ObjectId, value);
                return true;
            });
        }
    }
}
