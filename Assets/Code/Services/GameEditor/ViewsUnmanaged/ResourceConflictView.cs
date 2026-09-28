using System;
using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models.Resources;
using BH.SDK.Services.Collections;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // THE QUESTION AN IMPORT ASKS WHEN AN ID IS TAKEN: the level already has a DIFFERENT prefab, theme,
    // shape or effect under the id arriving. Nothing is decided silently any more - the old paths either
    // threw or kept the level's copy without a word - so each conflicting resource gets a row with the
    // two answers the SDK knows (ConflictAnswer), preselected on "keep the level's", the answer that
    // changes nothing already authored.
    //
    // BUILT IN CODE INSIDE AN EMPTY HOST, because its content is a list of rows known only when asked.
    // The host is declared twice: in EditorScreen.uxml for a picker, and in LevelSettingsScreen.uxml for
    // a resource tab, since that screen COVERS the editor screen and a modal behind it cannot be
    // reached (ResourceDeleteConfirmView's constraint). ResourceConflictResolver picks the visible one.

    /// <summary> Lets the author settle each conflict of one import. </summary>
    public class ResourceConflictView : View
    {
        private readonly KeybindingsService _keybindings;
        private readonly ILocalizedText _text;

        private readonly Label _title;
        private readonly Label _message;
        private readonly ScrollView _rows;
        private readonly Button _import;
        private readonly Button _cancel;
        private readonly Button _allKeep;
        private readonly Button _allCopy;

        private readonly CompositeDisposable _disposables = new(6);
        private readonly Dictionary<ResourceRef, ConflictAnswer> _answers = new();
        private readonly List<(ResourceRef Ref, Toggle Copy)> _toggles = new();

        private IDisposable _cancelDisposable;
        private UniTaskCompletionSource<Dictionary<ResourceRef, ConflictAnswer>> _pending;

        public ResourceConflictView(KeybindingsService keybindings, ILocalizedText text, VisualElement root)
            : base(root)
        {
            _keybindings = keybindings;
            _text = text;

            var window = new VisualElement { name = "window" };
            window.AddToClassList("background");
            window.AddToClassList("bg1");
            // Layout only, inline: the window is the one the delete confirmation uses (a modal card
            // over the middle of the screen), and every visual comes from Style.uss classes.
            window.style.position = Position.Absolute;
            window.style.top = Length.Percent(15);
            window.style.bottom = Length.Percent(15);
            window.style.left = Length.Percent(20);
            window.style.right = Length.Percent(20);
            Root.Add(window);

            _title = new Label();
            _title.AddToClassList("text1");
            _title.style.fontSize = 44;
            _title.style.unityTextAlign = UnityEngine.TextAnchor.MiddleCenter;
            window.Add(_title);

            _message = new Label();
            _message.AddToClassList("text1");
            _message.AddToClassList("runtime-text");
            _message.style.whiteSpace = WhiteSpace.Normal;
            _message.style.unityTextAlign = UnityEngine.TextAnchor.MiddleCenter;
            window.Add(_message);

            var bulk = new VisualElement();
            bulk.style.flexDirection = FlexDirection.Row;
            bulk.style.justifyContent = Justify.Center;
            _allKeep = MakeButton(bulk, "btn1");
            _allCopy = MakeButton(bulk, "btn1");
            window.Add(bulk);

            _rows = new ScrollView(ScrollViewMode.Vertical);
            _rows.AddToClassList("scrollview1");
            _rows.style.flexGrow = 1;
            window.Add(_rows);

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.Center;
            _import = MakeButton(buttons, "btn1");
            _cancel = MakeButton(buttons, "btn1");
            window.Add(buttons);
        }

        private static Button MakeButton(VisualElement parent, string cssClass)
        {
            var button = new Button();
            button.AddToClassList(cssClass);
            parent.Add(button);
            return button;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _import.SubscribeCallback<ClickEvent>(_ => Finish(true)).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Finish(false)).AddTo(_disposables);
            _allKeep.SubscribeCallback<ClickEvent>(_ => SetAll(false)).AddTo(_disposables);
            _allCopy.SubscribeCallback<ClickEvent>(_ => SetAll(true)).AddTo(_disposables);
            Root.SubscribeBackdropClose(() => Finish(false)).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _pending?.TrySetResult(null);
            _disposables.Dispose();
        }

        /// <summary> Shows one row per conflict and waits. Null when the author cancelled. </summary>
        public UniTask<Dictionary<ResourceRef, ConflictAnswer>> AskAsync(IReadOnlyList<ImportEntry> conflicts,
            LevelResources incoming, CancellationToken token)
        {
            _pending?.TrySetResult(null);
            _pending = new UniTaskCompletionSource<Dictionary<ResourceRef, ConflictAnswer>>();

            _title.text = _text.Get("editor_resource-conflict_title");
            _message.text = _text.Get("editor_resource-conflict_body", conflicts.Count);
            _import.text = _text.Get("editor_resource-conflict_import");
            _cancel.text = _text.Get("editor_resource-conflict_cancel");
            _allKeep.text = _text.Get("editor_resource-conflict_all-keep");
            _allCopy.text = _text.Get("editor_resource-conflict_all-copy");

            _rows.Clear();
            _toggles.Clear();
            foreach (var conflict in conflicts)
            {
                var row = new VisualElement();
                row.AddToClassList("container1");
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;

                var name = ResourceNaming.DisplayName(incoming, conflict.Ref);
                var label = new Label(_text.Get("editor_resource-conflict_row",
                    _text.Get("editor_resource-kind_" + conflict.Ref.Type.ToString().ToLowerInvariant()),
                    string.IsNullOrEmpty(name) ? conflict.Ref.Guid.ToString() : name));
                label.AddToClassList("text1");
                label.AddToClassList("runtime-text");
                label.style.flexGrow = 1;
                label.style.flexShrink = 1;
                row.Add(label);

                var copy = new Toggle(_text.Get("editor_resource-conflict_copy"));
                row.Add(copy);

                _toggles.Add((conflict.Ref, copy));
                _rows.Add(row);
            }

            token.Register(() => _pending?.TrySetResult(null));
            Show();
            return _pending.Task;
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(() => Finish(false));
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _pending?.TrySetResult(null);
            _pending = null;
        }

        private void SetAll(bool copy)
        {
            foreach (var (_, toggle) in _toggles) toggle.SetValueWithoutNotify(copy);
        }

        private void Finish(bool accepted)
        {
            var pending = _pending;
            _pending = null;

            Dictionary<ResourceRef, ConflictAnswer> answers = null;
            if (accepted)
            {
                answers = new Dictionary<ResourceRef, ConflictAnswer>();
                foreach (var (reference, toggle) in _toggles)
                    answers[reference] = toggle.value ? ConflictAnswer.ImportAsCopy : ConflictAnswer.KeepLevels;
            }

            Hide();
            pending?.TrySetResult(answers);
        }
    }

    /// <summary> The same view, hosted inside the Level Settings screen. </summary>
    public sealed class LevelResourceConflictView : ResourceConflictView
    {
        public LevelResourceConflictView(KeybindingsService keybindings, ILocalizedText text, VisualElement root)
            : base(keybindings, text, root)
        {
        }
    }

    /// <summary> Asks through whichever host the author can currently see. </summary>
    public sealed class ResourceConflictResolver : IResourceConflictResolver
    {
        private readonly ResourceConflictView _editorHost;
        private readonly LevelResourceConflictView _levelSettingsHost;

        public ResourceConflictResolver(ResourceConflictView editorHost, LevelResourceConflictView levelSettingsHost)
        {
            _editorHost = editorHost;
            _levelSettingsHost = levelSettingsHost;
        }

        public UniTask<Dictionary<ResourceRef, ConflictAnswer>> AskAsync(IReadOnlyList<ImportEntry> conflicts,
            LevelResources incoming, CancellationToken token)
        {
            ResourceConflictView host = ScreenIsDisplayed(_levelSettingsHost.Root) ? _levelSettingsHost : _editorHost;
            return host.AskAsync(conflicts, incoming, token);
        }

        // The host itself is hidden until asked, so what is checked is the SCREEN around it: the Level
        // Settings host is reachable exactly while every ancestor is displayed.
        private static bool ScreenIsDisplayed(VisualElement host)
        {
            for (var element = host?.parent; element != null; element = element.parent)
                if (element.resolvedStyle.display == DisplayStyle.None)
                    return false;
            return host?.panel != null;
        }
    }
}
