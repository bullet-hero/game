using System;
using UnityEngine;

namespace BH.Services.Shared.Build
{
    // Text that belongs to ONE build and must not exist in the others - a store's own name, an
    // account/legal line only one channel demands, a warning that is true on a phone and false on a
    // desktop. It is stored INSIDE the spec asset rather than in the string table because that is
    // what makes it excludable: the table is Addressable and ships whole no matter who references
    // it, while a spec asset that nothing in the built scene points at is never packed at all.
    //
    // The cost is stated rather than hidden: this text does NOT go through Strings.csv, the Google
    // sheet or a translator's workflow. Anything a translator should see belongs in the table under
    // an ordinary key; this is for the handful of lines that are a property of the BUILD.
    //
    // It is not `StringLocalized` (SDK) even though that models exactly this shape, because that
    // type stores its languages in auto-PROPERTIES and Unity serializes fields - it would reach the
    // inspector as an empty box. The `Key` is an ordinary localization key on purpose: an override
    // has to be addressable by the same name the rest of the UI already asks for.

    /// <summary> One localization key answered by this build instead of by the string table. </summary>
    [Serializable]
    public class BuildSpecText
    {
        [SerializeField] private string _key;
        [SerializeField] private BuildSpecLanguageText[] _values = Array.Empty<BuildSpecLanguageText>();

        /// <summary> The localization key this text stands in for. </summary>
        public string Key => _key;

        /// <summary> One entry per language code. </summary>
        public BuildSpecLanguageText[] Values => _values;

        /// <summary> The text for <paramref name="languageCode"/>, or the first entry when the
        /// language is not among them - a build-specific line missing a translation is still better
        /// shown than swallowed, since the table has no answer for this key at all. </summary>
        public bool TryResolve(string languageCode, out string text)
        {
            text = null;
            if (_values == null || _values.Length == 0) return false;

            foreach (var value in _values)
            {
                if (value == null || value.LanguageCode != languageCode) continue;
                text = value.Text;
                return !string.IsNullOrEmpty(text);
            }

            text = _values[0]?.Text;
            return !string.IsNullOrEmpty(text);
        }
    }

    /// <summary> One language's wording of a <see cref="BuildSpecText"/>. </summary>
    [Serializable]
    public class BuildSpecLanguageText
    {
        [SerializeField] private string _languageCode;
        [SerializeField] [TextArea(1, 10)] private string _text;

        /// <summary> The same code the rest of the game uses - `en`, `ru`. </summary>
        public string LanguageCode => _languageCode;

        public string Text => _text;
    }
}
