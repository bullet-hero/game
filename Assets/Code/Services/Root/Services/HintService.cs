using BH.Shared.Localization;
using BH.Shared.Utils;

namespace BH.Services.Root.Services
{
    // Which KEYS a hint is made of; LocalizationTextService resolves them. The surface is the button's
    // type (HintRequestEvent.Kind). Nothing is cached: a language change leaves an open window stale.

    /// <summary> Turns a hint key into localized text. </summary>
    public class HintService
    {
        /// <summary> The scope every hint key carries. </summary>
        public const string HintKeyPrefix = "hint_";

        private const string MissingKey = "root_hint_missing";
        private const string MissingTooltipKey = "root_hint_missing-tooltip";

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

        // The two surfaces show the MISS rather than swallowing it (their own headers say why), so
        // the sentence they show is text like any other - and it lives here because this is the type
        // that already holds the contract both of them resolve through.

        /// <summary> Title of the window shown for a key that resolves to nothing. </summary>
        public string MissingTitle => _text.GetOr(MissingKey, "Missing hint");

        /// <summary> Tooltip body for a key that resolves to nothing, naming the key so whoever
        /// fixes it knows which one. </summary>
        public string DescribeMissing(string key) => _text.Get(MissingTooltipKey, key);
    }
}