using BH.Shared.Localization;

namespace BH.Services.GameEditor.Services
{
    // One control, one label, one action - the editor's whole "what is selected" surface. The toolbar
    // button, the viewport's context menu, the level timeline's and every hierarchy row's all show
    // THE SAME text and do THE SAME thing; only where they sit differs.
    //
    // They used to be two things wearing one name. The status button said "Select (3)" or "Multi
    // select (3)" depending on a mode, while the menus offered "Select" and "Multi Select" as separate
    // items - so the same word meant "how many are picked" in one place and "start picking several" in
    // another, and the count moved around under a name that changed with Ctrl. Collapsing them leaves
    // one question the author can actually answer at a glance: is anything selected, and how much.
    //
    // The control does ONE thing on an ordinary press - it drops the selection - and multi-select mode
    // is behind a deliberate second gesture on it (a double click, or Shift held). Entering a mode
    // that changes what every later click means is not something a single tap on a status line should
    // ever do by accident, and the mode is where an author lands least often.
    //
    // With nothing selected there is nothing to drop and nothing to add to, so the control is inert
    // and says so: the toolbar button goes disabled, and the menus leave the item out entirely rather
    // than showing a dead row.
    //
    // Lives here rather than in MultiSelectModeService because it needs every selection service, and
    // that one deliberately depends on nothing that can reach one (see its own header on the
    // VContainer cycle it would close). Nothing depends on THIS in turn, so it closes none either.

    /// <summary> The selection status control's label and action, shared by every place that shows it. </summary>
    public class SelectionSummaryService
    {
        private readonly SelectionService _objects;
        private readonly KeySelectionService _keys;
        private readonly AudioSelectionService _audio;
        private readonly BeatSelectionService _beats;
        private readonly MultiSelectModeService _multiSelectMode;
        private readonly ILocalizedText _text;

        public SelectionSummaryService(SelectionService objects, KeySelectionService keys,
            AudioSelectionService audio, BeatSelectionService beats,
            MultiSelectModeService multiSelectMode, ILocalizedText text)
        {
            _objects = objects;
            _keys = keys;
            _audio = audio;
            _beats = beats;
            _multiSelectMode = multiSelectMode;
            _text = text;
        }

        /// <summary> How many things are selected, across every domain that has a selection. </summary>
        public int TotalCount => _objects.SelectedCount + _keys.SelectedCount
                                                        + _audio.SelectedCount + _beats.SelectedCount;

        /// <summary> Whether multi-select applies to the click happening right now - the control's
        /// checked state, never its text. </summary>
        public bool IsMultiSelectNow => _multiSelectMode.IsMultiSelectNow;

        /// <summary> Whether the control does anything at all right now - nothing is selected, so
        /// there is nothing to drop and no set to extend. </summary>
        public bool HasSelection => TotalCount > 0;

        /// <summary> The one label every selection control shows. </summary>
        public string Label => TotalCount == 0
            ? _text.Get("editor_multi-select_status")
            : _text.Get("editor_multi-select_count", TotalCount);

        /// <summary> An ordinary press: drop everything selected. </summary>
        public void Activate()
        {
            if (!HasSelection) return;
            DeselectAll();
        }

        /// <summary> The deliberate second gesture on the same control - a double click or Shift -
        /// which enters multi-select mode instead of clearing. Sticky, because the finger that
        /// reached it has no key to hold. </summary>
        public void ActivateMultiSelect()
        {
            if (!HasSelection) return;
            _multiSelectMode.Enter(sticky: true);
        }

        /// <summary> Drops every selection at once, and leaves the mode with them - a mode with
        /// nothing selected has nothing to add to. </summary>
        public void DeselectAll()
        {
            _objects.DeselectAll();
            _keys.DeselectAll();
            _audio.DeselectAll();
            _beats.DeselectAll();
            _multiSelectMode.Exit(); // idempotent - the empty-selection rule reaches it anyway
        }
    }
}