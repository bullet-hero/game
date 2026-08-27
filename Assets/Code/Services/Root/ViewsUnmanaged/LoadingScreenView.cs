using BH.Services.Shared.Progress;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Localization;
using BH.Shared.Progress;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // Registered once, in `RootChildLifetimeScope`, for the same reason `StatsOverlayView` is: a
    // loading screen that exists on only some screens is a loading screen that is missing exactly when
    // a screen swap needs it. It is deliberately NOT a managed View either - nothing but the service
    // shows or hides it, and a Back press must never reach it.
    //
    // IT SHOWS ITSELF ON BUILD, and that line is the whole reason this works across a screen swap. The
    // state lives in `LoadingScreenService`, which outlives every screen; the panel this view belongs
    // to is built one or more frames AFTER `ScopeManager.Load` destroyed the previous one. So the new
    // screen's copy of this view asks, on its first frame, whether a load is still running - and puts
    // itself up if it is, without anyone having pushed anything at it.
    //
    // The stage label is resolved rather than bound: the `Label` carries `runtime-text` and this fills
    // it, because what it says depends on a value no `.uxml` binding can see.

    /// <summary> The full-screen loading indicator every screen carries. </summary>
    public class LoadingScreenView : View, IInitializable, ITickable
    {
        /// <summary> Localization key prefix; the stage's own name completes it. </summary>
        private const string StageKeyPrefix = "root_loading_";

        /// <summary> The one key here that is written out rather than derived from a stage. </summary>
        private const string CancelKey = "root_loading_cancel";

        private readonly LoadingScreenService _loading;
        private readonly ILocalizedText _text;

        private readonly LoadingImageView _image;
        private readonly Label _stage;
        private readonly Label _progress;
        private readonly Button _cancel;

        private readonly CompositeDisposable _disposables = new();

        private LoadingStage _shownStage = LoadingStage.None;
        private int _shownPercent = -1;

        public LoadingScreenView(LoadingScreenService loading, ILocalizedText text, VisualElement root)
            : base(root, ManagedMode.View)
        {
            _loading = loading;
            _text = text;

            _image = new LoadingImageView(root.Q("loading-image"));
            _stage = root.Q<Label>("stage");
            _progress = root.Q<Label>("progress");
            _cancel = root.Q<Button>("cancel");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _loading.Changed.Subscribe(OnStageChanged).AddTo(_disposables);
            _loading.ProgressChanged.Subscribe(OnProgressChanged).AddTo(_disposables);
            _cancel.RegisterCallback<ClickEvent>(OnCancel);

            // A language switch while a level is loading is not a scenario anyone plans for, but the
            // shown text is resolved and therefore stale after one - and re-resolving is one lookup.
            _text.LanguageChanged.Subscribe(_ => RefreshStage(force: true)).AddTo(_disposables);

            Apply(_loading.IsActive);
            RefreshStage(force: true);
            RefreshProgress(force: true);
            RefreshCancel();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancel.UnregisterCallback<ClickEvent>(OnCancel);
            _disposables.Dispose();
        }

        public void Tick()
        {
            if (IsVisible) _image.Tick();
        }

        private void OnStageChanged(LoadingStage stage)
        {
            Apply(_loading.IsActive);
            RefreshStage(force: false);

            // The cancel offer rides the stage signal rather than one of its own - see
            // LoadingScreenService.SetCancel for why a second subscription nobody remembers is worse
            // than one redundant comparison per stage change.
            RefreshCancel();
        }

        private void OnProgressChanged(float progress) => RefreshProgress(force: false);

        // The button is disabled on the press rather than only hidden by the service's answer: the
        // service drops the offer synchronously, but the operation it cancels finishes on its own
        // schedule, and a button still live for those frames invites a second press at something that
        // is already stopping.
        private void OnCancel(ClickEvent e)
        {
            _cancel.SetEnabled(false);
            _loading.Cancel();
        }

        private void Apply(bool active)
        {
            if (active == IsVisible) return;

            if (active)
            {
                Show();
                _image.Show();
            }
            else
            {
                _image.Hide();
                Hide();
            }
        }

        // Writing a label's text is layout plus text shaping, so it is worth the one comparison: the
        // service raises `Changed` for the close as well as for every step, and several of those
        // resolve to the same stage in a row when one operation nests inside another.
        private void RefreshStage(bool force)
        {
            var stage = _loading.Stage;
            if (!force && stage == _shownStage) return;

            _shownStage = stage;

            // Nothing to say while closing - the panel is on its way out, and blanking it avoids one
            // frame of the previous stage's word under a spinner that has already stopped.
            _stage.text = stage == LoadingStage.None
                ? string.Empty
                : _text.Get(StageKeyPrefix + stage.ToString().ToLowerInvariant());
        }

        // ROUNDED TO WHOLE PERCENT AND COMPARED AS AN INT, because the sweep reports every slice -
        // dozens of times a second - and writing a Label is layout plus text shaping. What the player
        // can read changes a hundred times over a bake; what the service says changes thousands.

        private void RefreshProgress(bool force)
        {
            var progress = _loading.Progress;
            var percent = progress < 0f ? -1 : (int)(progress * 100f);
            if (!force && percent == _shownPercent) return;

            _shownPercent = percent;

            _progress.style.display = percent < 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (percent >= 0) _progress.text = percent + "%";
        }

        private void RefreshCancel()
        {
            var canCancel = _loading.CanCancel;

            _cancel.style.display = canCancel ? DisplayStyle.Flex : DisplayStyle.None;
            if (!canCancel) return;

            // Re-enabled every time the offer appears: the same view outlives many loads, and the
            // press that disabled it belongs to the one that is over.
            _cancel.SetEnabled(true);
            _cancel.text = _text.Get(CancelKey);
        }
    }
}