using System;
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

        public SettingsApplier(GameData gameData, LocalizationService localization, LevelPlayer player,
            AntiAliasingApplier antiAliasing, DisplayApplier display, AudioApplier audio,
            ControlService controls, LocalizationTextService localizedText)
        {
            _gameData = gameData;
            _localization = localization;
            _player = player;
            _antiAliasing = antiAliasing;
            _display = display;
            _audio = audio;
            _controls = controls;
            _localizedText = localizedText;
        }

        public void Initialize()
        {
            _gameData.OnSettingsChanged += OnSettingsChanged;

            // NOTHING HERE HAS SEEN settings.json YET, and every line below has to be read with
            // that in mind. VContainer dispatches IInitializable before IAsyncStartable, so this
            // runs BEFORE RootEntryPoint.LoadSettings - and GameData.Settings is a `new()` that is
            // never null, so the `?.` guards below never fire and what is pushed here is the
            // MODEL'S DEFAULTS. The player's own values arrive one step later through
            // OnSettingsChanged, which PullSettings raises on both of LoadSettings' branches. The
            // comments that used to sit here claimed the opposite order and were simply wrong.
            //
            // Pushing the defaults is still worth doing for these two: each compares before it
            // writes, so the real settings correct them a step later at the cost of one compare,
            // and it is what leaves a session with SOMETHING applied if the load ever throws.
            //
            // THE DISPLAY IS THE EXCEPTION AND IS DELIBERATELY NOT PUSHED HERE - see ApplyDisplay.
            _antiAliasing.Apply(_gameData.Settings?.Graphics?.AntiAliasing);

            // Nothing read UserSettings.Audio at all until this line existed, so a player who had
            // turned the master volume down found it back at full every session.
            _audio.Apply(_gameData.Settings?.Audio);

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
            _display.Restore();
            _antiAliasing.Restore();
            _audio.Restore();
        }

        // CALLED ON CHANGE ONLY, never at boot, and that is the whole of a bug that made an
        // authored window impossible to keep. Screen.SetResolution is applied at the END of the
        // frame while Screen.* keeps reporting the old window until then, so a boot write of the
        // defaults - FullScreenWindow at the display's own size - was still in flight when the real
        // settings arrived; DisplayApplier compared them against a window that had not moved,
        // decided nothing needed doing, and the queued full screen landed with nothing left to undo
        // it. The player log showed both writes in order and the wrong one winning: "Set window:
        // 1920x1080 FullScreenWindow" at boot, "Set window: 640x480 ..." a moment later.
        //
        // It owns the render scale outright - LevelPlayerSettings' per-device value and the
        // player's own multiply inside it, and two writers of one shared URP asset is the desync
        // that file's own header warns about - so the render scale waits for the settings too.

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

        // The whole of "the language changed" from the game's point of view. Level text needs no walk
        // of its own: LevelState's TextsGroup re-resolves in place, which moves each entry's content
        // hash, and TextsProvider already recopies a slot whose version moved, so the next Apply picks
        // it up. The glyph cache does need a nudge, because the character set it warmed is itself
        // localized.
        private void UpdateLanguage(GeneralSettings generalSettings)
        {
            if (!_localization.Apply(generalSettings)) return;

            // Guarded rather than merely tolerated: a language can change before any level exists -
            // the stored language differing from the device's own makes the FIRST Apply of a session
            // return true, right inside RootEntryPoint.LoadSettings - and "there is no level text to
            // re-resolve yet" is a fact this method knows and the group should not have to infer.
            if (_gameData.ValidLevel)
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
            // VSYNC IS NOT WRITTEN HERE, and the framerate below is why they are worth naming
            // together: Unity ignores Application.targetFrameRate whenever vSyncCount is non-zero,
            // so the two are one decision with two owners. DisplayApplier owns the vsync half - it
            // is the player's own display choice and lives in UserSettings.Graphics.Display - and
            // this line used to force it to 0 unconditionally, which is exactly what that setting's
            // Off default reproduces.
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