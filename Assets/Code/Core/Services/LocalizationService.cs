using BH.Core.Extensions;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using UnityEngine;

namespace BH.Core.Services
{
    // The one place that knows which language the game is currently being read in. Everything else
    // either asks this to resolve an IString, or - for level text, which is resolved thousands of
    // times a frame - lets LevelState's TextsGroup hold the resolved result and re-resolve on change.
    //
    // No event here. GameData.OnSettingsChanged already exists and is already where screens learn
    // that settings moved; a second notification channel in Core would just be a second thing to
    // subscribe to and forget to unsubscribe from. Services.Root's SettingsApplier is what turns
    // that one event into a call to SetLanguage.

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

        // Unity reports a SystemLanguage enum rather than a code, and its ToString is close enough to
        // useless as one ("ChineseSimplified"). Only the handful the format's own language codes are
        // likely to name are mapped; anything else falls back to the default rather than inventing a
        // code no level would match against.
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
