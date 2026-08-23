using System.Collections.Generic;
using BH.Services.Root.Models;
using BH.Services.Shared.Localization;
using BH.Shared.Utils;

namespace BH.Services.Root.Services
{
    // The hint half of localization: which KEYS a hint is made of and how the Guidelines index is
    // derived from them. Resolving a key to text is LocalizationTextService's job - this service
    // used to do both, and every reason it had for touching UnityEngine.Localization directly (the
    // table GUID, GetTableEntry over GetLocalizedString, warn-once on a missing key) moved there
    // when code outside hints started needing the same path.
    //
    // The service does NOT decide which surface a hint opens in. That is the button's type, carried
    // through HintRequestEvent.Kind - which is what keeps the tooltip and the window two separate
    // implementations rather than one that morphs.
    //
    // Nothing is cached, and the visible consequence is worth stating: change language with a hint
    // window already open and its text stays in the old language until it is reopened. The window is
    // transient and the language dropdown sits on a different screen, so a binding through
    // LocalizedBinder would cost more than the case is worth.

    /// <summary> Turns a hint key into localized text. </summary>
    public class HintService
    {
        /// <summary> The scope every hint key carries, and what the Guidelines index selects on. </summary>
        public const string HintKeyPrefix = "hint_";

        private readonly ILocalizedText _text;

        public HintService(ILocalizedText text)
        {
            _text = text;
        }

        /// <summary> Text for a tooltip hint. False when the key resolves to nothing. </summary>
        public bool TryResolveTooltip(string key, out string body) => _text.TryGet(key, out body);

        /// <summary> Header and body for a window hint. False when NEITHER half resolves. </summary>
        public bool TryResolveWindow(string key, out string header, out string body)
        {
            var hasHeader = _text.TryGet(LocalizationKeyFormat.Header(key), out header);
            var hasBody = _text.TryGet(LocalizationKeyFormat.Body(key), out body);
            return hasHeader || hasBody;
        }

        // The Guidelines index is derived from the TABLE, never from a second list kept in step with
        // it. Every window hint is a key ending in the header suffix, so the table already knows the
        // whole set - and a hint added later shows up in the index by existing, with nobody having
        // to remember to register it anywhere.

        /// <summary> Every window hint, as (base key, area, header), ordered for display. </summary>
        public IReadOnlyList<HintIndexEntry> GetWindowHints()
        {
            var found = new List<HintIndexEntry>();

            foreach (var key in _text.KeysWithPrefix(HintKeyPrefix))
            {
                if (!key.EndsWith(LocalizationKeyFormat.HeaderSuffix)) continue;

                var baseKey = key[..^LocalizationKeyFormat.HeaderSuffix.Length];
                if (!_text.TryGet(key, out var header)) continue;

                found.Add(new HintIndexEntry(baseKey, AreaOf(baseKey), header));
            }

            found.Sort(static (a, b) =>
            {
                var byArea = string.CompareOrdinal(a.Area, b.Area);
                return byArea != 0 ? byArea : string.CompareOrdinal(a.Header, b.Header);
            });
            return found;
        }

        // `hint_<area>_<name>`: the area is what the index groups by, and it is the second segment
        // rather than the first, since the first is always the `hint` scope itself.
        private static string AreaOf(string baseKey)
        {
            var parts = baseKey.Split(LocalizationKeyFormat.SegmentSeparator);
            return parts.Length > 1 ? parts[1] : string.Empty;
        }
    }
}