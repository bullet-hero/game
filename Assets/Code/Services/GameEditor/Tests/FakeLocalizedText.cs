using System;
using System.Collections.Generic;
using BH.Shared.Localization;
using UniRx;

namespace BH.Services.GameEditor.Tests
{
    // Deliberately EMPTY: the tests pin the FALLBACK (humanized key); Set(...) fills one for the other
    // branch.

    /// <summary> An <see cref="ILocalizedText"/> resolving only what a test puts in it. </summary>
    internal sealed class FakeLocalizedText : ILocalizedText
    {
        private readonly Dictionary<string, string> _entries = new(StringComparer.Ordinal);
        private readonly Subject<Unit> _changed = new();

        public IObservable<Unit> LanguageChanged => _changed;

        public IReadOnlyList<string> AvailableLanguages { get; set; } = new List<string>();
        public string CurrentLanguage { get; set; }

        // Per-language entries live under "<language>/<key>", so a test can make one language
        // answer and another miss - which is the branch the copy-name suffix cares about.
        private readonly Dictionary<string, string> _perLanguage = new(StringComparer.Ordinal);

        public void Set(string key, string text) => _entries[key] = text;

        public void Set(string languageCode, string key, string text)
            => _perLanguage[languageCode + "/" + key] = text;

        public void ChangeLanguage() => _changed.OnNext(Unit.Default);

        public bool TryGetTemplate(string key, string languageCode, out string text)
        {
            text = null;
            if (string.IsNullOrEmpty(key)) return false;
            if (languageCode == null) return TryGet(key, out text);
            return _perLanguage.TryGetValue(languageCode + "/" + key, out text)
                   && !string.IsNullOrEmpty(text);
        }

        public bool TryGet(string key, out string text)
        {
            text = null;
            if (string.IsNullOrEmpty(key)) return false;
            return _entries.TryGetValue(key, out text) && !string.IsNullOrEmpty(text);
        }

        public string Get(string key) => TryGet(key, out var text) ? text : key;

        public string GetOr(string key, string fallback) => TryGet(key, out var text) ? text : fallback;

        public string Get(string key, params object[] args)
            => TryGet(key, out var text) ? string.Format(text, args) : key;

        public IReadOnlyList<string> KeysWithPrefix(string prefix)
        {
            var found = new List<string>();
            foreach (var key in _entries.Keys)
                if (key.StartsWith(prefix, StringComparison.Ordinal))
                    found.Add(key);
            found.Sort(StringComparer.Ordinal);
            return found;
        }
    }
}