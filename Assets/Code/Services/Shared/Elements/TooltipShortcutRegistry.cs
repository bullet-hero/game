using System.Collections.Generic;

namespace BH.Services.Shared.Elements
{
    // Which control's tooltip ends in " (Ctrl+D)", and which shortcut it prints. Filled by whoever
    // owns the screen - in practice EditorView, beside the command registry it already fills - and
    // read once per tooltip, at the moment it opens.
    //
    // RESOLVED AT SHOW TIME, NEVER WRITTEN INTO THE TEXT, and that single decision is what removes
    // every update path this would otherwise need. A shortcut printed into a localization entry
    // lies the moment the author rebinds it, and needs the same sentence maintained in two
    // languages besides; a shortcut appended by a binder would need one subscription for
    // KeybindingsService.Rebuild and another for ILocalizedText.LanguageChanged, both against
    // elements that are pooled. Composing the line on every hover costs one dictionary lookup and
    // is correct by construction - the base text is kept current by the uxml binding or by
    // LocalizedBinder, and the suffix is read from the live keybindings.
    //
    // THE KEY IS THE ELEMENT'S NAME, NOT THE ELEMENT. The timeline toolbar is authored five times
    // over in EditorScreen.uxml plus once for the beat window, so `timeline-reset` is six different
    // VisualElements with one meaning; list rows are pooled and rebound thousands of times a
    // session. One row here covers every copy, present and future, and no view has to register
    // anything per instance.
    //
    // It lives in Services.Shared because that is where ShortcutId and KeybindingsService already
    // are, and because Services.Root (which reads it) sits below every screen assembly (which
    // writes it).

    /// <summary> Maps a control's element name to the shortcut its tooltip should print. </summary>
    public class TooltipShortcutRegistry
    {
        private readonly Dictionary<string, string> _byName = new(32);

        /// <summary> Adds every pair in <paramref name="map"/>, replacing any name already there. </summary>
        public void Register(IReadOnlyDictionary<string, string> map)
        {
            if (map == null) return;
            foreach (var pair in map) _byName[pair.Key] = pair.Value;
        }

        /// <summary> Drops every registered pair. Called by a screen on its way out. </summary>
        public void Clear() => _byName.Clear();

        /// <summary> The shortcut id for <paramref name="elementName"/>, or null when it has none. </summary>
        public string TryGetShortcutId(string elementName)
        {
            if (string.IsNullOrEmpty(elementName)) return null;
            return _byName.GetValueOrDefault(elementName);
        }
    }
}
