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
    /// Modal editor for a GradientValue (Add/Remove Time/RGBA color-key rows and Time/Alpha
    /// alpha-key rows, each capped at ValueRules.MaxGradientKeys - see GradientValueView, the
    /// actual editing UI this just wraps). Same shape as StringLocalizedEditorView/
    /// CurveEditorView: live-applies on every row edit/add/remove via onChanged rather than a
    /// single "pick once" callback - Cancel/Close both just hide, there's nothing to revert.
    /// </summary>
    public class GradientEditorView : View
    {
        private readonly Label _title;
        private readonly GradientValueView _gradientValueView;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(4);
        private Action<GradientValue> _onChanged;

        public GradientEditorView(VisualElement root) : base(root)
        {
            _title = Root.Q<Label>("gradient-editor-title");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _gradientValueView = new GradientValueView { style = { flexGrow = 1 } };
            Root.Q<VisualElement>("gradient-editor-content").Add(_gradientValueView);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _cancel.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _gradientValueView.ValueChanged.Subscribe(value => _onChanged?.Invoke(value)).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _gradientValueView.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _onChanged = null;
            _gradientValueView.Unbind();
        }

        /// <summary> Opens the editor for a GradientValue, invoking onChanged with a brand-new GradientValue after every row edit/add/remove until Cancel/Close. </summary>
        public void Open(string title, GradientValue current, Action<GradientValue> onChanged)
        {
            _title.text = title;
            _onChanged = onChanged;
            _gradientValueView.Bind(current);
            Show();
        }

        private void OnCloseClicked(ClickEvent evt) => Hide();
    }
}
