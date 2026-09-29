using System;
using System.Collections.Generic;
using BH.GameEditor.Raw;
using BH.SDK.Serialization;
using BH.Services.GameEditor.Services;
using BH.Shared.Localization;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Raw
{
    // The + half of Raw's collection editing, and the one place in the feature that builds a form
    // rather than a tree row. Everything in it is generated per opening from the target slot: which
    // concrete types may go in (RawTypeCatalog, by reflection - no hand-written variant table to drift
    // from ObjectConverter's switch), whether a key is needed at all, and the new element's own leaf
    // fields through the same RawFieldFactory the tree uses.
    //
    // Only LEAF fields are offered. Anything nested keeps its constructor's default and is edited in
    // the tree afterwards - a modal that recursed would be the tree again, in a smaller box.
    //
    // A key is minted on opening, which bumps the level's id counter even if the author then cancels.
    // That is deliberate and harmless: ids have to be unique, not dense, and the bump lands on the
    // DRAFT - cancelling the whole session throws it away with everything else.
    //
    // Same Open(payload, callback) / confirm-once / cancel-does-nothing shape as every contextual
    // picker in this assembly. It lives in LevelSettingsScreen.uxml rather than EditorScreen.uxml
    // because the Level Settings screen is a sibling instance drawn OVER the editor screen - a modal
    // declared on the other side would open underneath it and look like nothing happened.

    /// <summary> Builds and inserts one new element into a Raw list or dictionary. </summary>
    public class RawAddView : View
    {
        private readonly RawEditService _rawEdit;
        private readonly ILocalizedText _loc;
        private readonly SerializationService _serialization;
        private readonly UserLogger _logger;

        private readonly Label _path;
        private readonly VisualElement _typeRow;
        private readonly DropdownField _type;
        private readonly VisualElement _keyRow;
        private readonly TextField _key;
        private readonly Button _mint;
        private readonly Label _warning;
        private readonly ScrollView _fields;
        private readonly Button _insert;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly RawTreeBuilder _builder = new();
        private readonly List<Type> _candidates = new();
        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(8);

        private RawNode _target;
        private Action _onInserted;
        private object _draft;

        public RawAddView(RawEditService rawEdit, SerializationService serialization, UserLogger logger, ILocalizedText loc,
            VisualElement root, KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _loc = loc;
            _rawEdit = rawEdit;
            _serialization = serialization;
            _logger = logger;

            _path = Root.Q<Label>("raw-add-path");
            _typeRow = Root.Q<VisualElement>("raw-add-type-row");
            _type = Root.Q<DropdownField>("raw-add-type");
            _keyRow = Root.Q<VisualElement>("raw-add-key-row");
            _key = Root.Q<TextField>("raw-add-key");
            _mint = Root.Q<Button>("raw-add-key-mint");
            _warning = Root.Q<Label>("raw-add-warning");
            _fields = Root.Q<ScrollView>("raw-add-fields");
            _insert = Root.Q<Button>("raw-add-insert");
            _cancel = Root.Q<Button>("raw-add-cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _insert.SubscribeCallback<ClickEvent>(OnInsertClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Cancel).AddTo(_disposables);
            _mint.SubscribeCallback<ClickEvent>(OnMintClicked).AddTo(_disposables);
            _type.SubscribeCallbackValue<string>(_ => RebuildDraft()).AddTo(_disposables);
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Cancel);
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        public void Open(RawNode node, Action onInserted)
        {
            if (node == null) return;

            _target = node;
            _onInserted = onInserted;
            _warning.text = string.Empty;
            _path.text = node.Path;

            var elementType = RawCollectionOps.GetElementType(node);
            _candidates.Clear();
            _candidates.AddRange(RawTypeCatalog.GetCandidates(elementType));

            var names = new List<string>(_candidates.Count);
            for (var i = 0; i < _candidates.Count; i++)
                names.Add(_candidates[i].Name);

            _type.choices = names;
            _typeRow.style.display = _candidates.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            if (names.Count > 0) _type.SetValueWithoutNotify(names[0]);

            var wantsKey = node.Kind == RawNodeKind.Dictionary;
            _keyRow.style.display = wantsKey ? DisplayStyle.Flex : DisplayStyle.None;
            _key.SetValueWithoutNotify(string.Empty);
            if (wantsKey) MintKey();

            if (_candidates.Count > 1)
            {
                _warning.text = "Reflection lists every concrete type that fits. One the serializer "
                                + "has no converter branch for inserts fine and fails on save.";
            }

            RebuildDraft();
            Show();
        }

        private void OnCancelClicked(ClickEvent evt) => Cancel();

        private void Cancel()
        {
            Hide();
            _target = null;
            _draft = null;
            _onInserted = null;
            _fields.Clear();
        }

        private void OnMintClicked(ClickEvent evt) => MintKey();

        private void MintKey()
        {
            if (_target == null) return;

            if (!RawCollectionOps.TryMintKey(_target, _rawEdit.Model, out var key, out var error))
            {
                _warning.text = error;
                return;
            }

            var keyType = RawCollectionOps.GetKeyType(_target);
            _key.SetValueWithoutNotify(RawValueCodec.ToText(key, keyType, _serialization.Serializer));
        }

        private void RebuildDraft()
        {
            _fields.Clear();
            _draft = null;

            var type = ResolveSelectedType();
            if (type == null)
            {
                _insert.SetEnabled(false);
                _warning.text = _loc.Get("editor_raw_no-types");
                return;
            }

            if (!RawCollectionOps.TryCreateInstance(type, out _draft, out var error))
            {
                _insert.SetEnabled(false);
                _warning.text = error;
                return;
            }

            _insert.SetEnabled(true);
            BuildFields();
        }

        private Type ResolveSelectedType()
        {
            if (_candidates.Count == 0) return null;
            if (_candidates.Count == 1) return _candidates[0];

            var index = _type.choices.IndexOf(_type.value);
            return index >= 0 && index < _candidates.Count ? _candidates[index] : _candidates[0];
        }

        // One level deep on purpose: the draft's own leaves get a control, anything nested keeps its
        // constructor's default and is reached through the tree once the element exists.
        private void BuildFields()
        {
            var root = _builder.BuildRoot("new", "new", _draft);
            while (_builder.ExpandChunk(root, RawRules.ChildrenChunk) > 0) { }
            if (root.Children == null) return;

            foreach (var node in root.Children)
            {
                if (node.Kind != RawNodeKind.Leaf) continue;
                _fields.Add(BuildFieldRow(node));
            }
        }

        private VisualElement BuildFieldRow(RawNode node)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;

            var label = new Label(node.Name);
            label.AddToClassList("text1");
            label.style.width = new Length(30, LengthUnit.Percent);
            label.style.fontSize = 30;
            row.Add(label);

            // Same three-controls-one-visible shape the tree rows use, so the modal and the tree agree
            // on what a given type is edited with. Here they genuinely are built per opening - the form
            // IS the thing being generated on demand.
            var toggle = RawFieldFactory.CreateToggle();
            var dropdown = RawFieldFactory.CreateDropdown();
            var field = RawFieldFactory.CreateTextField();

            Type enumType = null;
            RawFieldFactory.Bind(node, _serialization.Serializer, toggle, dropdown, field, ref enumType);

            toggle.RegisterValueChangedCallback(evt => Commit(node, evt.newValue.ToString()));
            dropdown.RegisterValueChangedCallback(evt => Commit(node, evt.newValue));
            field.RegisterValueChangedCallback(evt => Commit(node, evt.newValue));

            row.Add(toggle);
            row.Add(dropdown);
            row.Add(field);

            return row;
        }

        private void Commit(RawNode node, string text)
        {
            if (RawWriter.TryWrite(node, text, _serialization.Serializer, out var error)) return;
            _warning.text = node.Name + ": " + error;
        }

        private void OnInsertClicked(ClickEvent evt)
        {
            if (_target == null || _draft == null) return;

            if (_target.Kind == RawNodeKind.Dictionary)
            {
                if (!RawCollectionOps.TryParseKey(_target, _key.value, _serialization.Serializer,
                        out var key, out var keyError))
                {
                    _warning.text = keyError;
                    return;
                }
                if (!RawCollectionOps.TryInsert(_target, key, _draft, out var insertError))
                {
                    _warning.text = insertError;
                    return;
                }
            }
            else if (!RawCollectionOps.TryAppend(_target, _draft, out var appendError))
            {
                _warning.text = appendError;
                return;
            }

            _logger.InfoKey("editor_raw_inserted", _draft.GetType().Name, _target.Path);

            var callback = _onInserted;
            OnCancelClicked(null);
            callback?.Invoke();
        }
    }
}
