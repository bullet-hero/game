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

        private readonly LoadingScreenService _loading;
        private readonly ILocalizedText _text;

        private readonly LoadingImageView _image;
        private readonly Label _stage;

        private readonly CompositeDisposable _disposables = new();

        private LoadingStage _shownStage = LoadingStage.None;

        public LoadingScreenView(LoadingScreenService loading, ILocalizedText text, VisualElement root)
            : base(root, ManagedMode.View)
        {
            _loading = loading;
            _text = text;

            _image = new LoadingImageView(root.Q("loading-image"));
            _stage = root.Q<Label>("stage");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _loading.Changed.Subscribe(OnStageChanged).AddTo(_disposables);

            // A language switch while a level is loading is not a scenario anyone plans for, but the
            // shown text is resolved and therefore stale after one - and re-resolving is one lookup.
            _text.LanguageChanged.Subscribe(_ => RefreshStage(force: true)).AddTo(_disposables);

            Apply(_loading.IsActive);
            RefreshStage(force: true);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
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
    }
}