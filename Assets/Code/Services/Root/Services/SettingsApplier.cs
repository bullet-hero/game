using System;
using BH.Core.Services;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.Services.Shared;
using BH.Shared.Logging;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    public class SettingsApplier : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelPlayerSettings _playerSettings;
        private readonly LocalizationService _localization;
        private readonly LevelPlayer _player;
        private readonly AntiAliasingApplier _antiAliasing;
        private readonly LocalizationTextService _localizedText;

        private bool _renderScaleApplied;
        private float _renderScaleBeforeApply;

        public SettingsApplier(GameData gameData, LevelPlayerSettings playerSettings,
            LocalizationService localization, LevelPlayer player,
            AntiAliasingApplier antiAliasing, LocalizationTextService localizedText)
        {
            _gameData = gameData;
            _playerSettings = playerSettings;
            _localization = localization;
            _player = player;
            _antiAliasing = antiAliasing;
            _localizedText = localizedText;
        }

        public void Initialize()
        {
            _gameData.OnSettingsChanged += OnSettingsChanged;
            ApplyRenderScale();

            // Applied at boot as well as on change, unlike everything else here: settings are read
            // from disk before this runs and never raise OnSettingsChanged for it, so a player who
            // chose anything other than the default would boot rendering with the default.
            _antiAliasing.Apply(_gameData.Settings?.Graphics?.AntiAliasing);

            // Boot order matters here: settings are loaded before any level, so this only pins the
            // language for the first load rather than refreshing anything.
            _localization.Apply(_gameData.Settings?.General);

            // Unconditionally, unlike UpdateLanguage below: Apply reports whether the language
            // CHANGED, and at boot it usually has not - it was resolved to the same code by
            // LocalizationService's own constructor. Unity Localization still starts on whichever
            // locale its settings asset defaults to, so the two only agree once this has run.
            ApplyUnityLocale();
        }

        public void Dispose()
        {
            _gameData.OnSettingsChanged -= OnSettingsChanged;
            RestoreRenderScale();
            _antiAliasing.Restore();
        }

        // Applied once at boot rather than from OnSettingsChanged: this is a per-device build
        // constant off LevelPlayerSettings, not a user setting, and URP rebuilds its render targets
        // on every renderScale write. See the note above LevelPlayerSettings.RenderScale for why
        // UniversalRP.asset itself must stay at 1.

        /// <summary> Pushes the device's authored render scale into the live URP asset. </summary>
        private void ApplyRenderScale()
        {
            if (_renderScaleApplied) return;
            if (!RenderScaleUtils.TryGet(out _renderScaleBeforeApply)) return;

            var renderScale = _playerSettings.RenderScale;
            if (Mathf.Approximately(renderScale, _renderScaleBeforeApply)) return;
            if (!RenderScaleUtils.TrySet(renderScale)) return;

            _renderScaleApplied = true;
            BHLogger.Log<SettingsApplier>($"Set render scale: {renderScale:0.###}");
        }

        /// <summary> Undoes <see cref="ApplyRenderScale"/> so an Editor session never leaves the
        /// shared URP asset mutated after Play mode exits. </summary>
        private void RestoreRenderScale()
        {
            if (!_renderScaleApplied) return;

            RenderScaleUtils.TrySet(_renderScaleBeforeApply);
            _renderScaleApplied = false;
        }

        private void OnSettingsChanged(UserSettings settings)
        {
            UpdateGraphics(settings.Graphics);
            UpdateLanguage(settings.General);
        }

        // The whole of "the language changed" from the game's point of view. Level text needs no walk
        // of its own: LevelState's TextsGroup re-resolves in place, which moves each entry's content
        // hash, and TextsProvider already recopies a slot whose version moved, so the next Apply picks
        // it up. The glyph cache does need a nudge, because the character set it warmed is itself
        // localized.
        private void UpdateLanguage(GeneralSettings generalSettings)
        {
            if (!_localization.Apply(generalSettings)) return;

            _gameData.LevelState.Texts.RefreshLanguage();
            ApplyUnityLocale();

            // Last, and that ordering is the contract: everything listening re-resolves keys, and a
            // listener woken before ApplyUnityLocale would read the table on the PREVIOUS locale and
            // paint the old language back over the new one.
            _localizedText.NotifyLanguageChanged();

            if (_gameData.ValidLevel)
                _player.TextCharacterCache.UpdateCache(_gameData.Level.Hints);
        }

        // Unity Localization keeps its own idea of the active language (LocalizationSettings
        // .SelectedLocale), and that is what every UXML LocalizedString binding reads. Nothing kept
        // the two in step, so the game's own text followed the setting while the UI chrome stayed on
        // whichever locale the settings asset happened to default to. LocalizationService stays the
        // single source of truth - this only mirrors its resolved code outwards.

        /// <summary> Points Unity Localization's <see cref="LocalizationSettings.SelectedLocale"/> at
        /// the language <see cref="LocalizationService.Current"/> resolved to. </summary>
        private void ApplyUnityLocale()
        {
            // Deliberately not routed through LocalizationSettings.InitializationOperation, even
            // though that is the documented "wait until locales exist" hook: its handle type lives in
            // Unity.ResourceManager, which this assembly does not reference. It costs nothing here -
            // ILocalesProvider.GetLocale force-loads the locale list on first access anyway, and the
            // project ships two of them.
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

            // The fallback is SILENT on screen and indistinguishable from "the language never
            // changed", which is exactly what a settings file holding a code no locale answers to
            // looks like - the UI simply reads English and nothing says why. One line here is the
            // difference between that and a diagnosis.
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

        private void UpdateGraphics(GraphicsSettings graphicsSettings)
        {
            // TODO implement VSync options
            if (QualitySettings.vSyncCount != 0)
            {
                QualitySettings.vSyncCount = 0;
            }

            var targetHz = graphicsSettings.GetFramerate();
            if (Application.targetFrameRate != targetHz)
            {
                Application.targetFrameRate = targetHz;
                BHLogger.Log<SettingsApplier>($"Set target FPS: {targetHz}");
            }

            // This setting existed with no consumer at all - SettingsValues wrote it, Push/Pull
            // round-tripped it, and nothing ever read it, so the whole VFX pipeline ran regardless.
            // It is also the only device-side switch for the effect pipeline, which is what makes it
            // worth wiring rather than deleting.
            if (_player.EffectsActive != graphicsSettings.Effects.Render)
            {
                _player.EffectsActive = graphicsSettings.Effects.Render;
                BHLogger.Log<SettingsApplier>($"Set effects render: {graphicsSettings.Effects.Render}");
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