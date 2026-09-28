using System;
using System.Collections.Generic;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    // FOLD EVERY SECTION ON ONE PAGE, stored the way GameEditor's HierarchyExpansion stores the same
    // answer for the frame hierarchy: a DEFAULT plus the sections that disagree with it. The set
    // therefore holds ONLY what the author has opened or closed by hand since the last press, which
    // is what makes a press one write plus a Clear rather than a flag per section - and what makes
    // "everything is folded" a question with one answer instead of a poll over the page.
    //
    // CHECKED MEANS "EVERYTHING IS FOLDED", i.e. the button reports the DEFAULT rather than whether
    // any one section happens to be folded - the same contract BaseTimelineView's own Collapse All
    // carries, and for the same reason: a button reporting "something, somewhere, is folded" can
    // never be pressed back into an off state.
    //
    // It is view state and lives for the session only: nothing here is written to a setting or to
    // disk, so reopening the game puts every section back on the `value` its UXML authors.
    //
    // A FOLDOUT IS NOT THE ONLY THING ON A SETTINGS PAGE THAT RAISES ChangeEvent<bool> - every
    // `toggle1` row inside a section raises one too, and it bubbles straight through the foldout
    // that holds it. The target check below is what tells the two apart; without it, ticking an
    // ordinary setting would be recorded as the author having opened its section.

    /// <summary> One page's `fold every section / unfold everything` button, plus which sections
    /// disagree with the state it last wrote. </summary>
    public sealed class FoldoutCollapseGroup : IDisposable
    {
        private readonly Button _button;
        private readonly IReadOnlyList<Foldout> _sections;
        private readonly HashSet<Foldout> _exceptions = new();
        private readonly CompositeDisposable _disposables = new();

        // Pushing writes every section in one go, and each write raises the same ChangeEvent the
        // author's own click does. Ignoring edits made while pushing is the discipline every
        // Controls panel here keeps for the same reason - see Services/Root/Views' CLAUDE.md.
        private bool _pushing;

        public FoldoutCollapseGroup(Button button, IReadOnlyList<Foldout> sections)
        {
            _button = button;
            _sections = sections ?? Array.Empty<Foldout>();
        }

        /// <summary> What a section nobody has touched since the last press answers. A section the
        /// UXML authors folded is recorded as an exception on <see cref="Register"/>, so the page
        /// opens exactly as authored and the first press still reads the page correctly. </summary>
        public bool DefaultExpanded { get; private set; } = true;

        /// <summary> The sections that disagree with <see cref="DefaultExpanded"/> - every one of
        /// them, and nothing else. </summary>
        public IReadOnlyCollection<Foldout> Exceptions => _exceptions;

        public bool IsExpanded(Foldout section) => DefaultExpanded ^ _exceptions.Contains(section);

        /// <summary> Wires the button and the sections up. A page that authors neither is left
        /// alone, so a group may be built for a tab that has no sections at all. </summary>
        public void Register()
        {
            if (_sections.Count == 0) return;

            for (var i = 0; i < _sections.Count; i++)
            {
                NoteSectionChanged(_sections[i], _sections[i].value);
                _sections[i].SubscribeCallbackValue(OnSectionChanged).AddTo(_disposables);
            }

            if (_button == null) return;

            _button.SubscribeCallback<ClickEvent>(_ => Toggle()).AddTo(_disposables);
            PushButton();
        }

        /// <summary> Folds everything, or unfolds everything - whichever the page is not already
        /// in - and forgets every section that disagreed. </summary>
        public void Toggle()
        {
            DefaultExpanded = !DefaultExpanded;
            _exceptions.Clear();
            Push();
        }

        /// <summary> Records that the author opened or closed one section themselves. Public
        /// because it is the half of this type a test can reach: an element on no panel sends no
        /// event at all, so the callback below cannot be provoked without a live UI. </summary>
        public void NoteSectionChanged(Foldout section, bool expanded)
        {
            if (section == null) return;

            if (expanded == DefaultExpanded) _exceptions.Remove(section);
            else _exceptions.Add(section);
        }

        public void Dispose() => _disposables.Dispose();

        private void Push()
        {
            _pushing = true;
            try
            {
                for (var i = 0; i < _sections.Count; i++)
                    _sections[i].value = DefaultExpanded;
            }
            finally
            {
                _pushing = false;
            }

            PushButton();
        }

        private void PushButton() => _button?.SetCheckedPseudoState(!DefaultExpanded);

        private void OnSectionChanged(ChangeEvent<bool> evt)
        {
            if (_pushing) return;
            if (evt.target is not Foldout section) return;

            NoteSectionChanged(section, evt.newValue);
        }
    }
}