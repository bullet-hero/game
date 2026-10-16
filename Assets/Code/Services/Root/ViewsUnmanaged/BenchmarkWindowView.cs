using System;
using System.Collections.Generic;
using System.Threading;
using BH.SDK.Utils.Performance;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Audio;
using BH.Services.Shared.Elements;
using BH.Services.Shared.Performance;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    /// <summary> What the stress test found, in the words and numbers the result half shows. </summary>
    public sealed class BenchmarkWindowResult
    {
        /// <summary> The band the gauge shows; unknown hides it. </summary>
        public PerformanceBand Band;

        public string Headline;
        public string Details;

        /// <summary> Levels per band, indexed by <see cref="PerformanceBand"/>; null hides the row.
        /// </summary>
        public int[] LevelCounts;

        /// <summary> Shown in the advice colour; null hides it. </summary>
        public string Advice;
    }

    // DangerousActionView's shape (IInitializable, an awaited answer, any other close is a no). The run
    // itself is the caller's: the window is closed while it plays, since the world has to be visible.

    /// <summary> The stress test's window: what to do before a run, then what it found. </summary>
    public class BenchmarkWindowView : View, IInitializable
    {
        private const string Prefix = "settings_graphics-performance_";

        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;
        private readonly AppAudioService _audio;

        private readonly Label _title;
        private readonly VisualElement _intro;
        private readonly Label _introText;
        private readonly Label _introSteps;
        private readonly VisualElement _result;
        private readonly GaugeBars _gauge;
        private readonly Label _headline;
        private readonly Label _details;
        private readonly Label _levelsTitle;
        private readonly VisualElement _levels;
        private readonly Label _advice;
        private readonly Button _primary;
        private readonly Button _secondary;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(4);

        private UniTaskCompletionSource<bool> _pending;
        private IDisposable _cancelDisposable;

        public BenchmarkWindowView(ILocalizedText text, KeybindingsService keybindings, AppAudioService audio,
            VisualElement root) : base(root)
        {
            _text = text;
            _keybindings = keybindings;
            _audio = audio;

            _title = Root.Q<Label>("benchmark-window-title");
            _intro = Root.Q<VisualElement>("benchmark-window-intro");
            _introText = Root.Q<Label>("benchmark-window-intro-text");
            _introSteps = Root.Q<Label>("benchmark-window-intro-steps");
            _result = Root.Q<VisualElement>("benchmark-window-result");
            _gauge = Root.Q<GaugeBars>("benchmark-window-gauge");
            _headline = Root.Q<Label>("benchmark-window-headline");
            _details = Root.Q<Label>("benchmark-window-details");
            _levelsTitle = Root.Q<Label>("benchmark-window-levels-title");
            _levels = Root.Q<VisualElement>("benchmark-window-levels");
            _advice = Root.Q<Label>("benchmark-window-advice");
            _primary = Root.Q<Button>("benchmark-window-primary");
            _secondary = Root.Q<Button>("benchmark-window-secondary");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _primary.SubscribeCallback<ClickEvent>(_ => Answer(true)).AddTo(_disposables);
            _secondary.SubscribeCallback<ClickEvent>(_ => Answer(false)).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Answer(false)).AddTo(_disposables);
            Root.SubscribeBackdropClose(() => Answer(false)).AddTo(_disposables);

            Hide();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            Answer(false);
            _disposables.Clear();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings?.SubscribeCancelWindow(() => Answer(false));
        }

        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
        }

        /// <summary> Says what the run needs from the player; true when they start it. </summary>
        public UniTask<bool> AskStartAsync(CancellationToken token)
        {
            _title.text = _text.GetOr(Prefix + "measure", "Measure This Device");
            _introText.text = _text.Get(Prefix + "intro", (int)DeviceBenchmarkService.MaxRunSeconds);
            _introSteps.text = string.Join("\n",
                "- " + _text.GetOr(Prefix + "intro-apps", "Close other apps and games"),
                "- " + _text.GetOr(Prefix + "intro-power", "Plug a phone or a laptop into a charger"),
                "- " + _text.GetOr(Prefix + "intro-hands", "Do not touch the device until it finishes"));
            _primary.text = _text.GetOr(Prefix + "start", "Start");
            _secondary.text = _text.GetOr(Prefix + "cancel", "Cancel");
            _intro.style.display = DisplayStyle.Flex;
            _result.style.display = DisplayStyle.None;

            return AskAsync(token);
        }

        /// <summary> Shows what the run found; true when the player measures again. </summary>
        public UniTask<bool> ShowResultAsync(BenchmarkWindowResult result, CancellationToken token)
        {
            _title.text = _text.GetOr(Prefix + "result-title", "Measurement Result");
            PerformanceText.Show(_gauge, result.Band);
            _gauge.style.display = result.Band == PerformanceBand.Unknown ? DisplayStyle.None : DisplayStyle.Flex;
            Assign(_headline, result.Headline);
            Assign(_details, result.Details);
            Assign(_advice, result.Advice);
            FillLevels(result.LevelCounts);
            _primary.text = _text.GetOr(Prefix + "done", "Done");
            _secondary.text = _text.GetOr(Prefix + "again", "Measure Again");
            _intro.style.display = DisplayStyle.None;
            _result.style.display = DisplayStyle.Flex;

            // Measuring again is the secondary answer here, so false means done.
            return AskAsync(token).ContinueWith(done => !done);
        }

        private async UniTask<bool> AskAsync(CancellationToken token)
        {
            Answer(false);
            _audio.PlayUi(UiSound.Open);
            Show();
            _pending = new UniTaskCompletionSource<bool>();

            using (token.Register(() => Answer(false)))
                return await _pending.Task;
        }

        // Hide first, then answer, as DangerousActionView: the caller usually opens or plays something next.
        private void Answer(bool primary)
        {
            var pending = _pending;
            _pending = null;
            if (IsVisible) Hide();
            pending?.TrySetResult(primary);
        }

        private void FillLevels(IReadOnlyList<int> counts)
        {
            _levels.Clear();
            var any = counts != null;
            _levelsTitle.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            _levels.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            if (!any) return;

            _levelsTitle.text = _text.GetOr(Prefix + "levels", "Your levels on this device");
            for (var band = PerformanceBand.Holds; band <= PerformanceBand.DoesNotHold; band++)
            {
                var item = new VisualElement { pickingMode = PickingMode.Ignore };
                item.AddToClassList("benchmark-window-level-count");
                var gauge = new GaugeBars();
                PerformanceText.Show(gauge, band);
                item.Add(gauge);
                var count = new Label(counts[(int)band].ToString()) { pickingMode = PickingMode.Ignore };
                count.AddToClassList("text1");
                count.AddToClassList("runtime-text");
                item.Add(count);
                item.tooltip = PerformanceText.Band(_text, band);
                _levels.Add(item);
            }

            if (counts[(int)PerformanceBand.Unknown] == 0) return;

            var unknown = new Label(PerformanceText.Band(_text, PerformanceBand.Unknown) + ": " +
                                    counts[(int)PerformanceBand.Unknown]) { pickingMode = PickingMode.Ignore };
            unknown.AddToClassList("text1");
            unknown.AddToClassList("runtime-text");
            _levels.Add(unknown);
        }

        private static void Assign(Label label, string value)
        {
            label.text = value ?? string.Empty;
            label.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
