using System;
using System.Threading;
using BH.Core.Services;
using BH.Services.Shared.Build;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Shared.ViewsUnmanaged
{
    /// <summary> What was refused as newer, which decides the sentence the update window says. </summary>
    public enum UpdateRequiredReason
    {
        /// <summary> A level - its metadata, its document or its minimum generation. </summary>
        Level,

        /// <summary> The system clipboard held editor content written by a newer build. </summary>
        Clipboard,

        /// <summary> A level archive being imported. </summary>
        Archive,

        /// <summary> settings.json or the global statistics - the startup question. </summary>
        Saves,
    }

    /// <summary> How the startup question about newer saves was answered. </summary>
    public enum NewerSavesAnswer
    {
        /// <summary> Leave SuppressGameSaves on - also what closing the window any other way means. </summary>
        KeepSuppressed,

        /// <summary> Write defaults over the newer files and turn the mode off. </summary>
        Overwrite,
    }

    // A NEWER FILE IS REFUSED, NOT DEGRADED (Docs/VERSIONING.md), and this is where every refusal the
    // player can see ends up: the level browser, Play, the editor, a copy, an archive import and a
    // clipboard paste all open it. The only useful thing to say about a file this build cannot read
    // is where to get one that can, so Download opens the site's page (SiteLinks) - one address on
    // every channel, Steam included.
    //
    // IT IS NOT DangerousActionView, whose labels are fixed in the markup and whose question is "are
    // you sure". Here every label is filled from C#, because one window answers several callers with
    // several sentences, and the startup question adds two buttons nobody else shows.

    /// <summary> Tells the player a file is from a newer version of the game, and where to update. </summary>
    public class UpdateRequiredView : View, IInitializable
    {
        private const string TitleKey = "root_update-required_title";
        private const string DownloadKey = "root_update-required_download";
        private const string KeepKey = "root_update-required_keep";
        private const string OverwriteKey = "root_update-required_overwrite";

        private readonly ILocalizedText _text;
        private readonly LocalizationService _localization;
        private readonly KeybindingsService _keybindings;

        private readonly Label _title;
        private readonly Label _message;
        private readonly Button _keep;
        private readonly Button _download;
        private readonly Button _overwrite;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(6);
        private IDisposable _cancelDisposable;

        private UpdateRequiredReason _reason;
        private bool _canOverwrite;
        private UniTaskCompletionSource<NewerSavesAnswer> _pending;

        public UpdateRequiredView(ILocalizedText text, LocalizationService localization, VisualElement root,
            KeybindingsService keybindings) : base(root)
        {
            _text = text;
            _localization = localization;
            _keybindings = keybindings;

            _title = Root.Q<Label>("update-required-title");
            _message = Root.Q<Label>("update-required-message");
            _keep = Root.Q<Button>("update-required-keep");
            _download = Root.Q<Button>("update-required-download");
            _overwrite = Root.Q<Button>("update-required-overwrite");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RefreshLabels();

            _download.SubscribeCallback<ClickEvent>(_ => SiteLinks.Open(SiteLinks.Download(_localization.Current)))
                .AddTo(_disposables);
            _keep.SubscribeCallback<ClickEvent>(_ => Answer(NewerSavesAnswer.KeepSuppressed)).AddTo(_disposables);
            _overwrite.SubscribeCallback<ClickEvent>(_ => Answer(NewerSavesAnswer.Overwrite)).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Answer(NewerSavesAnswer.KeepSuppressed)).AddTo(_disposables);
            Root.SubscribeBackdropClose(() => Answer(NewerSavesAnswer.KeepSuppressed)).AddTo(_disposables);

            _text.LanguageChanged.Subscribe(_ => RefreshLabels()).AddTo(_disposables);

            Hide();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings?.SubscribeCancelWindow(() => Answer(NewerSavesAnswer.KeepSuppressed));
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
            Answer(NewerSavesAnswer.KeepSuppressed);
            _disposables.Dispose();
        }

        /// <summary> Says that something is from a newer version, and offers the download page. </summary>
        public void Open(UpdateRequiredReason reason)
        {
            Answer(NewerSavesAnswer.KeepSuppressed);
            Present(reason, false, false);
        }

        // KEEP IS THE DEFAULT AND THE FOCUSED BUTTON, and every way out that is not Overwrite answers
        // it: the question is whether to destroy a newer file, and the answer that can be taken back
        // is the one a stray press lands on.

        /// <summary> The startup question: settings or statistics are newer. Overwrite is offered only
        /// when <paramref name="canOverwrite"/> - false while the launch argument holds the mode on. </summary>
        public async UniTask<NewerSavesAnswer> AskNewerSavesAsync(bool canOverwrite, CancellationToken token = default)
        {
            Answer(NewerSavesAnswer.KeepSuppressed);

            _pending = new UniTaskCompletionSource<NewerSavesAnswer>();
            var pending = _pending;
            Present(UpdateRequiredReason.Saves, true, canOverwrite);
            _keep.Focus();

            using (token.Register(() => Answer(NewerSavesAnswer.KeepSuppressed)))
                return await pending.Task;
        }

        private void Present(UpdateRequiredReason reason, bool question, bool canOverwrite)
        {
            _reason = reason;
            _canOverwrite = canOverwrite;

            _keep.style.display = question ? DisplayStyle.Flex : DisplayStyle.None;
            _overwrite.style.display = question && canOverwrite ? DisplayStyle.Flex : DisplayStyle.None;
            _keep.EnableInClassList("nav-first", question);
            _download.EnableInClassList("nav-first", !question);

            RefreshLabels();
            Show();
        }

        private void RefreshLabels()
        {
            _title.text = _text.Get(TitleKey);
            _message.text = _text.Get(MessageKeyOf(_reason, _canOverwrite));
            _download.text = _text.Get(DownloadKey);
            _keep.text = _text.Get(KeepKey);
            _overwrite.text = _text.Get(OverwriteKey);
        }

        private static string MessageKeyOf(UpdateRequiredReason reason, bool canOverwrite)
        {
            switch (reason)
            {
                case UpdateRequiredReason.Clipboard: return "root_update-required_clipboard";
                case UpdateRequiredReason.Archive: return "root_update-required_archive";
                case UpdateRequiredReason.Saves:
                    return canOverwrite ? "root_update-required_saves" : "root_update-required_saves-forced";
                default: return "root_update-required_level";
            }
        }

        private void Answer(NewerSavesAnswer answer)
        {
            var pending = _pending;
            _pending = null;

            if (IsVisible) Hide();
            pending?.TrySetResult(answer);
        }
    }
}