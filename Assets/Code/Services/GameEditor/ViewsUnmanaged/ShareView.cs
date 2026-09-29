using System;
using System.Collections.Generic;
using System.Threading;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services.Search.Sources;
using BH.Services.GameEditor.Services.Share;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.UI;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // ONE SHARING SURFACE FOR EVERYTHING THAT CAN LEAVE THE DEVICE: the Publication tab hosts it for the
    // open level, and the Library tab hosts it in a modal for a collection or a single resource. It owns
    // the choice of destination and the run button; what a destination asks and checks is the
    // destination's own (Services/Share), drawn into the body this view hands it.
    //
    // THE DESTINATION IS PICKED IN THE GENERIC SEARCH PICKER, not a dropdown, and it opens above every
    // screen (EditorPickers.uxml), so the same modal serves Level Settings and the Library tab. The last
    // choice is remembered per KIND of subject for the session - a collection and a level are shared
    // differently, and a choice made for one is no guess for the other.
    //
    // THE RUN TAKES THE BUSY SLOT FOR ITS WHOLE LENGTH, picker included, and greys through a
    // BusyButtonView whose predicate is the session's own CanRun.

    /// <summary> The share surface: a destination, its controls and check, and the run button. </summary>
    public sealed class ShareView : IDisposable
    {
        private readonly ShareViewFactory _context;
        private readonly Button _pick;
        private readonly Label _description;
        private readonly Label _none;
        private readonly VisualElement _body;
        private readonly Button _run;
        private readonly Label _status;
        private readonly VisualElement _outcome;
        private readonly BusyButtonView _runBusy;
        private readonly CompositeDisposable _disposables = new(4);

        private ShareSubject _subject;
        private IShareDestination _destination;
        private IShareSession _session;
        private IDisposable _sessionChanged;

        public ShareView(ShareViewFactory context, VisualElement host)
        {
            _context = context;

            var root = new VisualElement();
            root.AddToClassList("share");
            host.Add(root);

            var row = new VisualElement();
            row.AddToClassList("share-row");
            root.Add(row);

            var label = new Label(context.Text.Get("editor_share_destination"));
            label.AddToClassList("text1");
            label.AddToClassList("runtime-text");
            label.AddToClassList("share-row__label");
            row.Add(label);

            _pick = new Button(Pick);
            _pick.AddToClassList("btn1");
            _pick.AddToClassList("share-row__pick");
            row.Add(_pick);

            _description = Line(root);
            _description.AddToClassList("share-description");
            _none = Line(root);

            _body = new VisualElement();
            _body.AddToClassList("share-body");
            root.Add(_body);

            // Progress reads beside the button that started it; how the run ended goes under both, past
            // a separator, so the result never reads as one more finding of the report above.
            var runRow = new VisualElement();
            runRow.AddToClassList("share-run-row");
            root.Add(runRow);

            _status = Line(runRow);
            _status.AddToClassList("share-run-row__status");

            _run = new Button(() => Run().Forget());
            _run.AddToClassList("btn-safe1");
            _run.AddToClassList("share-run");
            runRow.Add(_run);

            _outcome = new VisualElement();
            _outcome.AddToClassList("share-outcome");
            _outcome.style.display = DisplayStyle.None;
            root.Add(_outcome);

            _runBusy = new BusyButtonView(context.Busy, _run, () => _session?.CanRun == true);
            _runBusy.Register().AddTo(_disposables);
            context.Text.LanguageChanged.Subscribe(_ => Reopen()).AddTo(_disposables);
        }

        /// <summary> Shows the destinations for <paramref name="subject"/>, the last one used first. </summary>
        public void Open(ShareSubject subject)
        {
            _subject = subject;
            _status.text = string.Empty;
            ClearOutcome();

            var available = _context.Registry.For(subject);
            var remembered = _context.Remembered(subject.Kind);
            var choice = available.Find(destination => destination.Id == remembered)
                         ?? (available.Count > 0 ? available[0] : null);
            Select(choice);
        }

        /// <summary> Closes the open destination, dropping any check still running. </summary>
        public void Close()
        {
            CloseSession();
            _subject = null;
            _destination = null;
        }

        public void Dispose()
        {
            Close();
            _disposables.Dispose();
        }

        private void Reopen()
        {
            if (_subject == null) return;
            _context.Remember(_subject.Kind, _destination?.Id);
            Open(_subject);
        }

        private void Select(IShareDestination destination)
        {
            CloseSession();
            _destination = destination;
            var text = _context.Text;

            var any = destination != null;
            _pick.text = any ? text.Get(destination.NameKey) : string.Empty;
            _pick.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            _description.text = any ? text.Get(destination.DescriptionKey) : string.Empty;
            _none.text = any ? string.Empty : text.Get("editor_share_none");
            _none.style.display = any ? DisplayStyle.None : DisplayStyle.Flex;
            _run.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;

            if (any)
            {
                _run.text = text.Get(destination.RunKey);
                _context.Remember(_subject.Kind, destination.Id);
                _session = destination.Open(_subject, _body);
                _sessionChanged = _session.Changed.Subscribe(_ => _runBusy.Refresh());
            }

            _runBusy.Refresh();
        }

        private void CloseSession()
        {
            _sessionChanged?.Dispose();
            _sessionChanged = null;
            _session?.Dispose();
            _session = null;
            _body.Clear();
            ClearOutcome();
        }

        private void ClearOutcome()
        {
            _outcome.Clear();
            _outcome.style.display = DisplayStyle.None;
        }

        private void Pick()
        {
            if (_subject == null) return;

            var provider = _context.Provider;
            provider.Subject = _subject;
            _context.Index.Invalidate(SearchDomainMask.ShareDestination);

            var registry = _context.Registry;
            var current = SearchPayload.FromInt(_destination == null ? -1 : registry.IndexOf(_destination));
            var subject = _subject;
            _context.Picker.Open(SearchPickerRequest.For(SearchDomain.ShareDestination, current, payload =>
            {
                if (_subject != subject) return; // closed or reopened for something else meanwhile
                var index = payload.Int;
                if (index >= 0 && index < registry.All.Count) Select(registry.All[index]);
            }));
        }

        private async UniTaskVoid Run()
        {
            var session = _session;
            if (session == null || !session.CanRun) return;
            if (!_context.Busy.TryEnter(out var slot)) return;

            using (slot)
            {
                _status.text = string.Empty;
                ClearOutcome();
                await session.Run(_status, _outcome, CancellationToken.None);
            }
        }

        private static Label Line(VisualElement parent)
        {
            var label = new Label();
            label.AddToClassList("text1");
            label.AddToClassList("runtime-text");
            label.AddToClassList("share-line");
            parent.Add(label);
            return label;
        }
    }

    /// <summary> What every <see cref="ShareView"/> needs, and the choices they remember between them. </summary>
    public sealed class ShareViewFactory
    {
        private readonly Dictionary<ShareSubjectKind, string> _remembered = new();

        internal readonly ShareDestinationRegistry Registry;
        internal readonly ShareDestinationSearchProvider Provider;
        internal readonly SearchIndexService Index;
        internal readonly SearchPickerView Picker;
        internal readonly BusyGateService Busy;
        internal readonly ILocalizedText Text;

        public ShareViewFactory(ShareDestinationRegistry registry, ShareDestinationSearchProvider provider,
            SearchIndexService index, SearchPickerView picker, BusyGateService busy, ILocalizedText text)
        {
            Registry = registry;
            Provider = provider;
            Index = index;
            Picker = picker;
            Busy = busy;
            Text = text;
        }

        /// <summary> A share surface drawn into <paramref name="host"/>. The caller disposes it. </summary>
        public ShareView Create(VisualElement host) => new(this, host);

        internal string Remembered(ShareSubjectKind kind) => _remembered.TryGetValue(kind, out var id) ? id : null;

        internal void Remember(ShareSubjectKind kind, string id)
        {
            if (id != null) _remembered[kind] = id;
        }
    }
}
