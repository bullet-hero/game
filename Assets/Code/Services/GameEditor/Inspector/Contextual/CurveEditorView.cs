using System;
using BH.GameEditor.Composites.Values;
using BH.SDK.Models.Values;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal editor for a CurveValue (Add/Remove Time/Value key rows, capped at
    /// ValueRules.MaxCurveKeys - see CurveValueView, the actual editing UI this just wraps).
    /// Same shape as StringLocalizedEditorView: live-applies on every row edit/add/remove via
    /// onChanged rather than a single "pick once" callback, since it edits a compound value in
    /// place - Cancel/Close both just hide, there's nothing to revert.
    /// </summary>
    public class CurveEditorView : View
    {
        private readonly Label _title;
        private readonly CurveValueView _curveValueView;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(4);
        private Action<CurveValue> _onChanged;

        public CurveEditorView(VisualElement root) : base(root)
        {
            _title = Root.Q<Label>("curve-editor-title");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _curveValueView = new CurveValueView { style = { flexGrow = 1 } };
            Root.Q<VisualElement>("curve-editor-content").Add(_curveValueView);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _cancel.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _curveValueView.ValueChanged.Subscribe(value => _onChanged?.Invoke(value)).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _curveValueView.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _onChanged = null;
            _curveValueView.Unbind();
        }

        /// <summary> Opens the editor for a CurveValue, invoking onChanged with a brand-new CurveValue after every row edit/add/remove until Cancel/Close. </summary>
        public void Open(string title, CurveValue current, Action<CurveValue> onChanged)
        {
            _title.text = title;
            _onChanged = onChanged;
            _curveValueView.Bind(current);
            Show();
        }

        private void OnCloseClicked(ClickEvent evt) => Hide();
    }
}
