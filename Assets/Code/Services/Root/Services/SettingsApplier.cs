using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core.Services;
using BH.GamePlayer;
using BH.SDK;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Logging;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    public class SettingsApplier : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly LocalizationService _localization;
        private readonly LevelPlayer _player;
        private readonly AntiAliasingApplier _antiAliasing;
        private readonly DisplayApplier _display;
        private readonly AudioApplier _audio;
        private readonly ControlService _controls;
        private readonly LocalizationTextService _localizedText;
        private readonly PanelSettings _panelSettings;

        /// <summary> The panel's fallback list as the asset authored it, captured on the first
        /// reorder so <see cref="Dispose"/> can hand the shared asset back unchanged. </summary>
        private List<FontAsset> _authoredFallbacks;

        /// <summary> <c>UniTextSettings.Language</c> as the asset authored it, captured on the first
        /// write for the same reason. </summary>
        private string _authoredUniTextLanguage;

        private bool _uniTextLanguageCaptured;

        public SettingsApplier(GameData gameData, LocalizationService localization, LevelPlayer player,
            AntiAliasingApplier antiAliasing, DisplayApplier display, AudioApplier audio,
            ControlService controls, LocalizationTextService localizedText, PanelSettings panelSettings)
        {
            _gameData = gameData;
            _localization = localization;
            _player = player;
            _antiAliasing = antiAliasing;
            _display = display;
            _audio = audio;
            _controls = controls;
            _localizedText = localizedText;
            _panelSettings = panelSettings;
        }

        public void Initialize()
        {
            _gameData.OnSettingsChanged += OnSettingsChanged;

            // Nothing here has seen settings.json yet: IInitializable runs BEFORE LoadSettings, so these
            // push the MODEL'S DEFAULTS and the real values arrive via OnSettingsChanged. Harmless for the
            // two that compare before writing. The display is deliberately NOT pushed: ApplyDisplay.
            _antiAliasing.Apply(_gameData.Settings?.Graphics?.AntiAliasing);

            // Nothing read UserSettings.Audio at all until this line existed, so a player who had
            // turned the master volume down found it back at full every session.
            _audio.Apply(_gameData.Settings?.Audio);

            // Boot order matters here: settings are loaded before any level, so this only pins the
            // language for the first load rather than refreshing anything.
            _localization.Apply(_gameData.Settings?.General);

            // Unconditionally: Apply reports a change, and at boot it usually has none, yet Unity
            // Localization still starts on its asset's default locale.
            ApplyHanFallbackOrder();
            ApplyUnityLocale();
        }

        public void Dispose()
        {
            _gameData.OnSettingsChanged -= OnSettingsChanged;
            _display.Restore();
            _antiAliasing.Restore();
            _audio.Restore();
            RestoreHanFallbackOrder();
        }

        // On change only, never at boot: a boot write of the defaults is still in flight when the real
        // settings arrive. Also owns the render scale. Docs/Architecture/WINDOW_AND_DISPLAY.md

        /// <summary> Pushes the resolved render scale, window mode and window resolution out. </summary>
        private void ApplyDisplay()
        {
            _display.Apply(_gameData.Settings?.Graphics?.Display, _controls.Platform);
        }

        private void OnSettingsChanged(UserSettings settings)
        {
            UpdateGraphics(settings.Graphics);
            UpdateLanguage(settings.General);
            ApplyDisplay();
            _audio.Apply(settings.Audio);
        }

        // All of "the language changed": level text re-resolves in place (TextsProvider recopies a
        // moved version); only the glyph cache needs a nudge, its warmed character set is localized.
        private void UpdateLanguage(GeneralSettings generalSettings)
        {
            if (!_localization.Apply(generalSettings)) return;

            // Guarded: the first Apply of a session can change the language before any level exists.
            if (_gameData.ValidLevel)
                _gameData.LevelState.Texts.RefreshLanguage();

            // Before the locale, so the text every binding repaints with the new strings is already
            // shaped against the new fallback order.
            ApplyHanFallbackOrder();
            ApplyUnityLocale();

            // Last, and that ordering is the contract: everything listening re-resolves keys, and a
            // listener woken before ApplyUnityLocale would read the table on the PREVIOUS locale and
            // paint the old language back over the new one.
            _localizedText.NotifyLanguageChanged();

            if (_gameData.ValidLevel)
                _player.TextCharacterCache.UpdateCache(_gameData.Level.Hints);
        }

        // Unity Localization keeps its own SelectedLocale, which every UXML binding reads; this mirrors
        // LocalizationService's resolved code outwards (it stays the single source of truth).

        /// <summary> Points Unity Localization's <see cref="LocalizationSettings.SelectedLocale"/> at
        /// the language <see cref="LocalizationService.Current"/> resolved to. </summary>
        private void ApplyUnityLocale()
        {
            // Not via LocalizationSettings.InitializationOperation: its handle type lives in
            // Unity.ResourceManager, which this assembly does not reference.
            var code = _localization.Current;
            if (!LocalizationSettings.HasSettings || string.IsNullOrEmpty(code)) return;

            var locales = LocalizationSettings.AvailableLocales;
            if (locales == null) return;

            var locale = locales.GetLocale(new LocaleIdentifier(code));

            // "zh-Hans" asked for with only "zh" shipped: a regional variant of the right language
            // beats an unrelated one - the same fallback ladder IString resolution walks, so the UI
            // and the level's own text never end up on different languages.
            if (locale == null)
            {
                var separator = code.IndexOf('-');
                if (separator > 0) locale = locales.GetLocale(new LocaleIdentifier(code[..separator]));
            }

            // The fallback is silent on screen and looks like "the language never changed": log it.
            if (locale == null)
            {
                locale = locales.GetLocale(new LocaleIdentifier(ValueRules.DefaultLanguageCode));
                BHLogger.LogWarning<SettingsApplier>($"No locale ships for '{code}', so the UI falls " +
                                                     $"back to '{ValueRules.DefaultLanguageCode}' whatever the setting says.");
            }

            if (locale == null || locale == LocalizationSettings.SelectedLocale) return;

            LocalizationSettings.SelectedLocale = locale;
            BHLogger.Log<SettingsApplier>($"Set UI locale: {locale.Identifier.Code}");
        }

        // Han unification: the FONT picks the regional form of a shared ideograph, and the panel's
        // fallback list is authored Simplified-first, so the READER's language reorders it (UniText: the
        // zh-Hans/zh-Hant tags). Shared assets: Dispose restores them, as AntiAliasingApplier does.

        /// <summary> Family of the Traditional Han fallback moved to the front for a Traditional
        /// reader. </summary>
        private const string TraditionalHanFamily = "Noto Sans TC";

        /// <summary> Puts the Traditional Han fallback first for a Traditional-Chinese reader, and
        /// the authored order back for everyone else, in both text engines. Writes only when
        /// something moves. </summary>
        private void ApplyHanFallbackOrder()
        {
            ApplyHanLanguage();

            var textSettings = _panelSettings == null ? null : _panelSettings.textSettings;
            if (textSettings == null || textSettings.fallbackFontAssets == null) return;

            _authoredFallbacks ??= new List<FontAsset>(textSettings.fallbackFontAssets);

            var order = new List<FontAsset>(_authoredFallbacks);
            if (IsTraditionalChinese(_localization.Current))
            {
                var index = order.FindIndex(font => font != null && font.faceInfo.familyName == TraditionalHanFamily);
                if (index > 0)
                {
                    var font = order[index];
                    order.RemoveAt(index);
                    order.Insert(0, font);
                }
            }

            if (order.SequenceEqual(textSettings.fallbackFontAssets)) return;

            textSettings.fallbackFontAssets = order;
            BHLogger.Log<SettingsApplier>(
                $"Set Han fallback order: {string.Join(", ", order.Select(font => font == null ? "null" : font.name))}");
        }

        /// <summary> Points UniText's project-wide language at the reader's Han script, or back at
        /// the authored value for a reader who is not Chinese. </summary>
        private void ApplyHanLanguage()
        {
            if (!_uniTextLanguageCaptured)
            {
                _authoredUniTextLanguage = LightSide.UniTextSettings.Language;
                _uniTextLanguageCaptured = true;
            }

            var language = HanLanguageTag(_localization.Current) ?? _authoredUniTextLanguage;
            if (string.Equals(language ?? string.Empty, LightSide.UniTextSettings.Language ?? string.Empty,
                    StringComparison.Ordinal)) return;

            LightSide.UniTextSettings.Language = language;
            BHLogger.Log<SettingsApplier>($"Set UniText language: '{language}'");
        }

        /// <summary> Hands the shared text settings assets back as they were authored. </summary>
        private void RestoreHanFallbackOrder()
        {
            if (_uniTextLanguageCaptured)
            {
                LightSide.UniTextSettings.Language = _authoredUniTextLanguage;
                _uniTextLanguageCaptured = false;
            }

            var textSettings = _panelSettings == null ? null : _panelSettings.textSettings;
            if (textSettings == null || _authoredFallbacks == null) return;

            textSettings.fallbackFontAssets = _authoredFallbacks;
            _authoredFallbacks = null;
        }

        /// <summary> The BCP 47 tag UniText's CJK stack is keyed by for a reader of
        /// <paramref name="code"/>: <c>zh-Hant</c> for Traditional, <c>zh-Hans</c> for any other
        /// Chinese, null for a reader who is not Chinese. </summary>
        internal static string HanLanguageTag(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            if (IsTraditionalChinese(code)) return "zh-Hant";

            var primary = code.Split('-', '_')[0];
            return string.Equals(primary, "zh", StringComparison.OrdinalIgnoreCase) ? "zh-Hans" : null;
        }

        /// <summary> Whether a BCP 47 tag names Chinese written in Traditional characters: an explicit
        /// <c>Hant</c> script, or no script and a region that writes Traditional (TW, HK, MO). An
        /// explicit <c>Hans</c> wins over any region; a bare <c>zh</c> is Simplified. </summary>
        internal static bool IsTraditionalChinese(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;

            var parts = code.Split('-', '_');
            if (!string.Equals(parts[0], "zh", StringComparison.OrdinalIgnoreCase)) return false;

            var traditionalRegion = false;
            for (var i = 1; i < parts.Length; i++)
            {
                var part = parts[i];
                if (string.Equals(part, "Hant", StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(part, "Hans", StringComparison.OrdinalIgnoreCase)) return false;
                if (string.Equals(part, "TW", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(part, "HK", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(part, "MO", StringComparison.OrdinalIgnoreCase))
                    traditionalRegion = true;
            }

            return traditionalRegion;
        }

        private void UpdateGraphics(GraphicsSettings graphicsSettings)
        {
            // Vsync is not written here: Unity ignores targetFrameRate while vSyncCount is non-zero, and
            // DisplayApplier owns the vsync half (Docs/Architecture/WINDOW_AND_DISPLAY.md).
            var targetHz = graphicsSettings.GetFramerate();
            if (Application.targetFrameRate != targetHz)
            {
                Application.targetFrameRate = targetHz;
                BHLogger.Log<SettingsApplier>($"Set target FPS: {targetHz}");
            }

            // The only device-side switch for the effect pipeline.
            if (_player.EffectsActive != graphicsSettings.Effects.Render)
            {
                _player.EffectsActive = graphicsSettings.Effects.Render;
                BHLogger.Log<SettingsApplier>($"Set effects render: {graphicsSettings.Effects.Render}");
            }

            // Same story, same shape: SettingsValues greyed every audio row out under it while
            // nothing read the flag itself.
            if (_player.AudioActive != graphicsSettings.Audio.Render)
            {
                _player.AudioActive = graphicsSettings.Audio.Render;
                BHLogger.Log<SettingsApplier>($"Set audio render: {graphicsSettings.Audio.Render}");
            }

            // Cheap when nothing moved - the applier compares each of its three writes before
            // making it, which matters because a sample count or HDR change rebuilds URP's targets.
            _antiAliasing.Apply(graphicsSettings.AntiAliasing);

            // Unconditional: the effect framerate and scrub window are two values living on every
            // live pool slot, so there is no single flag here to compare against. Cheap - one sweep
            // over the pool, and only when the settings actually changed.
            _player.ApplyGraphicsSettings(graphicsSettings);
        }
    }
}