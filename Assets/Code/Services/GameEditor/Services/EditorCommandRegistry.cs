using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;
using BH.Shared.Localization;
using BH.Shared.Logging;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    // The one list of argument-free editor actions. Filled by whoever owns the action - in practice
    // EditorView, which already holds every service the toolbar drives - and read by the palette, the
    // context menu and the toolbar itself.
    //
    // Registration is IMPERATIVE rather than reflective, unlike GeneratorRegistry next door. A
    // generator is data whose whole point is that adding one costs no wiring; a command is a delegate
    // over live services, so it has to be handed in by something holding them, and a reflective
    // version would only be able to find commands that need nothing.
    //
    // Ids are asserted unique on registration. Two commands under one id is not a merge - the palette
    // would show one of them and the toolbar would run the other, and which is which depends on
    // registration order.

    /// <summary> Every registered editor command, by id. </summary>
    public class EditorCommandRegistry
    {
        private readonly Dictionary<string, EditorCommand> _byId = new();
        private readonly List<EditorCommand> _ordered = new();

        private readonly KeybindingsService _keybindings;
        private readonly ILocalizedText _text;

        // Optional so an EditMode test can build a registry with no input stack and no string table
        // behind it - every command still registers, it simply has no key to print and answers in
        // the English its caller passed.
        public EditorCommandRegistry(KeybindingsService keybindings = null, ILocalizedText text = null)
        {
            _keybindings = keybindings;
            _text = text;
        }

        // RESOLVED HERE RATHER THAN AT REGISTRATION, for the reason the shortcut display is: a
        // command is registered once when the screen comes up, and language - like a rebind -
        // changes afterwards. Registration passes plain English and the ID, which is written in the
        // localization key grammar (EditorCommandIds), is what the table is asked for; a missing
        // entry falls back to that English rather than to the key, since this text is a BUTTON on
        // three surfaces and "cmd_editor_add-rect" on one of them is worse than an untranslated
        // word.

        /// <summary> What to draw for this command, in the language currently up. </summary>
        public string GetLabel(in EditorCommand command)
            => command.NamesItself || _text == null
                ? command.Label
                : _text.GetOr(command.Id, command.Label);

        /// <summary> <see cref="GetLabel(in EditorCommand)"/> by id, for a caller holding only that. </summary>
        public string GetLabel(string id) => TryGet(id, out var command) ? GetLabel(command) : id;

        /// <summary> How a command's shortcut is currently printed, or empty when it has none. The
        /// registry resolves it rather than storing it, so a rebind reaches every surface at once. </summary>
        public string GetShortcutDisplay(string shortcutId)
        {
            if (string.IsNullOrEmpty(shortcutId) || _keybindings == null) return string.Empty;
            return _keybindings.GetDisplay(shortcutId);
        }

        /// <summary>Registration order, which is the order the palette shows them in at equal score.</summary>
        public IReadOnlyList<EditorCommand> All => _ordered;

        public void Register(in EditorCommand command)
        {
            if (!command.IsValid)
            {
                BHLogger.LogError<EditorCommandRegistry>(
                    $"command '{command.Id}' has no id or no action and was not registered");
                return;
            }

            if (_byId.ContainsKey(command.Id))
            {
                BHLogger.LogError<EditorCommandRegistry>(
                    $"command '{command.Id}' is already registered; keeping the first");
                return;
            }

            _byId[command.Id] = command;
            _ordered.Add(command);
        }

        /// <summary> Registers one command from its parts - the shape almost every caller wants. </summary>
        public void Register(string id, string label, System.Action execute, string category = null,
            string shortcutId = null, System.Func<bool> canExecute = null,
            System.Func<string> labelProvider = null)
            => Register(new EditorCommand(id, label, execute, category, shortcutId, canExecute, labelProvider));

        public bool TryGet(string id, out EditorCommand command) => _byId.TryGetValue(id, out command);

        // Runs nothing when the command is unavailable rather than throwing: every surface offering it
        // already shows it disabled, so reaching here with an unavailable id means a keyboard shortcut
        // fired against a state that has since changed - ordinary, not exceptional.

        /// <summary> Runs the command if it exists and is currently available. </summary>
        public bool Execute(string id)
        {
            if (!_byId.TryGetValue(id, out var command))
            {
                BHLogger.LogError<EditorCommandRegistry>($"no command registered as '{id}'");
                return false;
            }

            if (!command.CanExecute) return false;

            command.Execute();
            return true;
        }

        /// <summary> Everything registered is dropped - the scope this belongs to is going away. </summary>
        public void Clear()
        {
            _byId.Clear();
            _ordered.Clear();
        }
    }
}
