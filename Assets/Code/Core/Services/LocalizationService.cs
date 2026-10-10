using BH.Core.Extensions;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using UnityEngine;

namespace BH.Core.Services
{
    // The one place that knows the current language. No event on purpose: GameData.OnSettingsChanged is
    // the channel, SettingsApplier calls SetLanguage. Why: Docs/Architecture/RESOURCES.md

    /// <summary>
    /// The active language, and IString resolution against it.
    /// </summary>
    public class LocalizationService
    {
        /// <summary> The language actually in use - never empty, unlike the setting behind it. </summary>
        public string Current { get; private set; } = ValueRules.DefaultLanguageCode;

        public LocalizationService()
        {
            SetLanguage(null);
        }

        // An empty setting means "follow the device", which is why it is not stored resolved: a save
        // file carried to another machine should follow that machine, and freezing the code at first
        // launch would pin it to wherever it was first run.

        /// <summary> Points resolution at a language. Null or empty follows the device's own. </summary>
        /// <returns>True when the active language actually changed.</returns>
        public bool SetLanguage(string languageCode)
        {
            var next = string.IsNullOrEmpty(languageCode) ? SystemLanguageCode() : languageCode;
            if (next == Current) return false;

            Current = next;
            return true;
        }

        /// <summary> Reads the language out of a settings group, applying the same empty-means-system
        /// rule. </summary>
        public bool Apply(GeneralSettings settings) => SetLanguage(settings?.Language);

        /// <summary> Resolves a possibly-localized string for the active language. </summary>
        public string Resolve(IString value)
            => value == null ? string.Empty : value.ToStringItem(Current);

        // Only the SystemLanguage values the format's codes name are mapped; the rest fall back to default.
        /// <summary> The device's own language as a code the format uses. </summary>
        public static string SystemLanguageCode() => Application.systemLanguage switch
        {
            SystemLanguage.English => "en",
            SystemLanguage.Russian => "ru",
            SystemLanguage.Ukrainian => "uk",
            SystemLanguage.Belarusian => "be",
            SystemLanguage.German => "de",
            SystemLanguage.French => "fr",
            SystemLanguage.Spanish => "es",
            SystemLanguage.Portuguese => "pt",
            SystemLanguage.Italian => "it",
            SystemLanguage.Polish => "pl",
            SystemLanguage.Turkish => "tr",
            SystemLanguage.Japanese => "ja",
            SystemLanguage.Korean => "ko",
            SystemLanguage.ChineseSimplified or SystemLanguage.Chinese => "zh-Hans",
            SystemLanguage.ChineseTraditional => "zh-Hant",
            _ => ValueRules.DefaultLanguageCode,
        };
    }
}
