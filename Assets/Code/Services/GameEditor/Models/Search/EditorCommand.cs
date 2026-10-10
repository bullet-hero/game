using System;

namespace BH.Services.GameEditor.Models.Search
{
    // An editor action as data, shared by the toolbar, context menu, keyboard and palette. A command takes
    // NO ARGUMENT ("Add Rect" is one, "Create Rect Here" is not); CanExecute gates, it never hides.
    // The label is a Func because SelectionSummaryService's is dynamic. Docs/Editor/SEARCH_PROVIDERS.md.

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

        // A command that names itself cannot be translated: every other Id IS its localization key and the
        // registry resolves the text, while one with a provider formats its own label from live state.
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
