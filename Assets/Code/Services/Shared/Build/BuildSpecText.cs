using System;
using UnityEngine;

namespace BH.Services.Shared.Build
{
    // Stored INSIDE the spec asset, not in the string table, so it is excludable from other builds; it skips
    // the public YAML and translators. Not `StringLocalized`: that stores languages in auto-properties, which
    // Unity does not serialize. `Key` is an ordinary localization key. Why: BUILD_SPECIFICATIONS.md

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