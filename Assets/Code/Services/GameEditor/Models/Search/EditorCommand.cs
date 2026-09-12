using System;

namespace BH.Services.GameEditor.Models.Search
{
    // An editor action as data, so the four surfaces that offer actions - the toolbar, the context
    // menu, the keyboard and now the palette - describe one action once instead of four times.
    //
    // A command takes NO ARGUMENT, and that is the line between what belongs here and what does not.
    // "Create Rect Here" is not a command: it needs the point the menu was opened on, and a palette
    // row offering it would have nowhere to put the object. Its argument-free sibling ("Add Rect",
    // which the toolbar already has) is one. A context menu keeps its anchored entries as closures
    // and takes only its GLOBAL ones from here.
    //
    // The label is a Func rather than a string because one of them is genuinely dynamic:
    // SelectionSummaryService's control reads "Select (3)" or "No Selection" and must say the same
    // thing on every surface (see the root editor CLAUDE.md - nothing else may format that label).
    // Everything else passes a constant and never thinks about it again.
    //
    // CanExecute gates rather than hides. A palette that dropped unavailable commands would teach
    // nothing about what exists - the same argument ContextMenuItem already makes for showing a
    // disabled row.

    /// <summary> One argument-free editor action, offered identically on every surface. </summary>
    public readonly struct EditorCommand
    {
        /// <summary>Stable key, shaped like an OperationNameKey ("cmd_editor_toggle-play").</summary>
        public readonly string Id;

        /// <summary>Grouping shown beside the label in the palette - "Edit", "Create", "View".</summary>
        public readonly string Category;

        // The ID of a shortcut, not its printed form. It used to be the printed form, which meant
        // "Ctrl+Z" and "Ctrl+Y" sat here advertising bindings that did not exist at all, and every
        // other one would have gone stale the first time anybody rebound it.

        /// <summary>Which catalog shortcut runs this, or null. Resolved to text where it is drawn.</summary>
        public readonly string ShortcutId;

        private readonly string _label;
        private readonly Func<string> _labelProvider;
        private readonly Func<bool> _canExecute;

        // A COMMAND THAT NAMES ITSELF CANNOT BE TRANSLATED, which is what this flag exists to say.
        // Every other command's Id IS its localization key (EditorCommandIds is written in the key
        // grammar), so the registry resolves the text where it is drawn and the string passed at
        // registration is only the English fallback. The one with a provider formats its own label
        // out of live state and owns the wording completely - see SelectionSummaryService.
        public bool NamesItself => _labelProvider != null;

        public readonly Action Execute;

        public EditorCommand(string id, string label, Action execute, string category = null,
            string shortcutId = null, Func<bool> canExecute = null, Func<string> labelProvider = null)
        {
            Id = id;
            _label = label;
            _labelProvider = labelProvider;
            Execute = execute;
            Category = category;
            ShortcutId = shortcutId;
            _canExecute = canExecute;
        }

        /// <summary> What this command is called right now. </summary>
        public string Label => _labelProvider != null ? _labelProvider() : _label;

        /// <summary> Whether running it would do anything right now. </summary>
        public bool CanExecute => _canExecute == null || _canExecute();

        public bool IsValid => !string.IsNullOrEmpty(Id) && Execute != null;
    }
}
