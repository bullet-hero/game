using System.Collections.Generic;

namespace BH.Services.Shared.Elements
{
    // Which control's tooltip ends in " (Ctrl+D)". RESOLVED AT SHOW TIME, never written into the text (it
    // lies after a rebind). THE KEY IS THE ELEMENT'S NAME: `timeline-reset` is six VisualElements with one
    // meaning. Lives in Shared beside ShortcutId and KeybindingsService.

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
