using System;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.Shared.Localization;
using BH.Services.Shared.UI;
using BH.Shared.Extensions;
using UniRx;
using Unity.Mathematics;
using UnityEngine.UIElements;

// ReSharper disable InconsistentNaming

namespace BH.Services.Shared.Utils
{
    public class SettingsValues : IDisposable
    {
        private readonly GameData _gameData;
        private readonly ILocalizedText _text;

        public readonly IntegerField General_ResourceParallelLoadCount;
        public readonly FloatField General_ResourceWebTimeout;
        public readonly DropdownField General_Language;

        // "System" plus whatever locales the project SHIPS, asked of the table rather than listed
        // here. The list used to be fourteen BCP-47 codes against two locale assets, so twelve of
        // the choices were a language the player could select and never see. What a LEVEL may carry
        // is a different question and still unrestricted - any code resolves, falling back rather
        // than being rejected.
        private const string SystemLanguageChoice = "System";

        // The order the markup authored and every index in this file assumes, which is
        // AntiAliasingModeUtils.TypeToIndex's own - not the enum's declaration order.
        private static readonly AntiAliasingType[] AntiAliasingTypeOrder =
        {
            AntiAliasingType.None, AntiAliasingType.Msaa, AntiAliasingType.Fxaa,
        };

        public readonly Slider Audio_Volume;
        public readonly Slider Audio_Game;
        public readonly Slider Audio_UI;

        public readonly DropdownField Graphics_FramerateTarget;
        private readonly LocalizedEnumDropdown<FramerateTarget> Graphics_FramerateTarget_Choices;
        public readonly IntegerField Graphics_FixedFramerate;

        public readonly DropdownField Graphics_AntiAliasing_Type;
        private readonly LocalizedEnumDropdown<AntiAliasingType> Graphics_AntiAliasing_Type_Choices;
        public readonly DropdownField Graphics_AntiAliasing_Msaa;
        public readonly Toggle Graphics_AntiAliasing_Hdr;

        // All three take their dropdown index straight from the enum value, unlike the anti-aliasing
        // pair above: every one of them starts at Auto = 0 and offers every member in declaration
        // order, so there is no list to disagree with.
        public readonly DropdownField Graphics_Textures_Compression;
        private readonly LocalizedEnumDropdown<TextureCompressionMode> Graphics_Textures_Compression_Choices;
        public readonly DropdownField Graphics_Textures_SizeLimit;
        private readonly LocalizedEnumDropdown<TextureSizeLimit> Graphics_Textures_SizeLimit_Choices;
        public readonly DropdownField Graphics_Textures_Mipmaps;
        private readonly LocalizedEnumDropdown<TextureMipmapMode> Graphics_Textures_Mipmaps_Choices;

        public readonly Toggle Graphics_Audio_Render;
        public readonly Toggle Graphics_Audio_RenderEffects;
        public readonly Slider Graphics_Audio_ResyncJumpTime;
        public readonly Slider Graphics_Audio_SyncDeadZone;
        public readonly Slider Graphics_Audio_PitchCorrection;
        public readonly Toggle Graphics_Audio_UseScrub;
        public readonly FloatField Graphics_Audio_ScrubTime;

        public readonly Toggle Graphics_Effects_Render;
        public readonly DropdownField Graphics_Effects_FramerateTarget;
        public readonly IntegerField Graphics_Effects_FixedFramerate;
        public readonly FloatField Graphics_Effects_MaxScrubTime;
        public readonly IntegerField Graphics_Effects_ReplayStepBudget;
        public readonly IntegerField Graphics_Effects_FrameStepBudget;

        public readonly Toggle Graphics_PostProcessing_Render;
        public readonly Toggle Graphics_PostProcessing_RenderBloom;
        public readonly Toggle Graphics_PostProcessing_RenderChroma;
        public readonly Toggle Graphics_PostProcessing_RenderVignette;
        public readonly Toggle Graphics_PostProcessing_RenderLens;
        public readonly Toggle Graphics_PostProcessing_RenderGrain;
        public readonly Toggle Graphics_PostProcessing_RenderMotionBlur;
        public readonly Toggle Graphics_PostProcessing_RenderColorCurves;
        public readonly Toggle Graphics_PostProcessing_RenderLiftGammaGain;
        public readonly Toggle Graphics_PostProcessing_RenderShadowsMidtonesHighlights;
        public readonly Toggle Graphics_PostProcessing_RenderWhiteBalance;
        public readonly Toggle Graphics_PostProcessing_RenderAnalogGlitch;
        public readonly Toggle Graphics_PostProcessing_RenderDigitalGlitch;

        public readonly Toggle Interface_StatsActive;
        public readonly FloatField Interface_StatsAlignmentX;
        public readonly FloatField Interface_StatsAlignmentY;

        // The grid writes nothing itself - it pushes the picked point through the same two fields a
        // hand-typed number goes through, so one change path serves both and the model is written in
        // exactly one place.
        private readonly AlignmentPresetGridWrapper _statsAlignmentPresets;

        public readonly Toggle GameEditor_Autosave;
        public readonly FloatField GameEditor_AutosaveRate;
        public readonly IntegerField GameEditor_MaxAutosaveFiles;
        public readonly FloatField GameEditor_CameraMinSize;
        public readonly FloatField GameEditor_CameraMaxSize;
        public readonly Toggle GameEditor_MultiSelectRequiresHold;
        public readonly Toggle GameEditor_RenderInframes;
        public readonly Toggle GameEditor_PreviewColliderOnSelect;
        public readonly Toggle GameEditor_PickInvisibleAABB;
        public readonly FloatField GameEditor_GridSize;
        public readonly Slider GameEditor_GridOpacity;
        public readonly DropdownField GameEditor_LevelSerializeMode;
        public readonly DropdownField GameEditor_ResourcesSerializeMode;
        public readonly DropdownField GameEditor_CopySerializeMode;

        private readonly CompositeDisposable _disposables = new();

        private readonly Subject<Unit> _onAnyChanged = new();
        public IObservable<Unit> OnAnyChanged => _onAnyChanged;

        public SettingsValues(GameData gameData, ILocalizedText text, VisualElement root)
        {
            _gameData = gameData;
            _text = text;

            General_ResourceParallelLoadCount = root.Q<IntegerField>("general-resource-parallel-load-count");
            General_ResourceWebTimeout = root.Q<FloatField>("general-resource-web-timeout");
            General_Language = root.Q<DropdownField>("general-language");
            General_Language.choices = BuildLanguageChoices();

            Audio_Volume = root.Q<Slider>("audio-volume");
            Audio_Game = root.Q<Slider>("audio-game");
            Audio_UI = root.Q<Slider>("audio-ui");

            Graphics_FramerateTarget = root.Q<DropdownField>("graphics-framerate-target");

            // The two dropdowns here whose choices are WORDS. MSAA's samples (x2/x4/x8) and the
            // serialization modes (Json/Bson) are identifiers rather than words - translating them
            // would be inventing a second name for something the file format already names, so
            // their choices stay authored in the markup.
            //
            // Nothing else changes: the wrapper only rewrites `choices` and keeps the index across a
            // language change, and every reader here already works in INDEXES rather than in text.
            Graphics_FramerateTarget_Choices =
                new LocalizedEnumDropdown<FramerateTarget>(Graphics_FramerateTarget, text);
            Graphics_FixedFramerate = root.Q<IntegerField>("graphics-fixed-framerate");

            Graphics_AntiAliasing_Type = root.Q<DropdownField>("graphics-antialiasing-type");
            Graphics_AntiAliasing_Type_Choices =
                new LocalizedEnumDropdown<AntiAliasingType>(Graphics_AntiAliasing_Type, text,
                    AntiAliasingTypeOrder);
            Graphics_AntiAliasing_Msaa = root.Q<DropdownField>("graphics-antialiasing-msaa");
            Graphics_AntiAliasing_Hdr = root.Q<Toggle>("graphics-antialiasing-hdr");

            Graphics_Textures_Compression = root.Q<DropdownField>("graphics-textures-compression");
            Graphics_Textures_Compression_Choices =
                new LocalizedEnumDropdown<TextureCompressionMode>(Graphics_Textures_Compression, text);
            Graphics_Textures_SizeLimit = root.Q<DropdownField>("graphics-textures-size-limit");
            Graphics_Textures_SizeLimit_Choices =
                new LocalizedEnumDropdown<TextureSizeLimit>(Graphics_Textures_SizeLimit, text);
            Graphics_Textures_Mipmaps = root.Q<DropdownField>("graphics-textures-mipmaps");
            Graphics_Textures_Mipmaps_Choices =
                new LocalizedEnumDropdown<TextureMipmapMode>(Graphics_Textures_Mipmaps, text);

            Graphics_Audio_Render = root.Q<Toggle>("graphics-audio-render");
            Graphics_Audio_RenderEffects = root.Q<Toggle>("graphics-audio-render-effects");
            Graphics_Audio_ResyncJumpTime = root.Q<Slider>("graphics-audio-resync-jump-time");
            Graphics_Audio_SyncDeadZone = root.Q<Slider>("graphics-audio-sync-dead-zone");
            Graphics_Audio_PitchCorrection = root.Q<Slider>("graphics-audio-pitch-correction");
            Graphics_Audio_UseScrub = root.Q<Toggle>("graphics-audio-use-scrub");
            Graphics_Audio_ScrubTime = root.Q<FloatField>("graphics-audio-scrub-time");

            Graphics_Effects_Render = root.Q<Toggle>("graphics-effects-render");
            Graphics_Effects_FramerateTarget = root.Q<DropdownField>("graphics-effects-framerate-target");
            Graphics_Effects_FixedFramerate = root.Q<IntegerField>("graphics-effects-fixed-framerate");
            Graphics_Effects_MaxScrubTime = root.Q<FloatField>("graphics-effects-max-scrub-time");
            Graphics_Effects_ReplayStepBudget = root.Q<IntegerField>("graphics-effects-replay-step-budget");
            Graphics_Effects_FrameStepBudget = root.Q<IntegerField>("graphics-effects-frame-step-budget");

            Graphics_PostProcessing_Render = root.Q<Toggle>("graphics-postprocessing-render");
            Graphics_PostProcessing_RenderBloom = root.Q<Toggle>("graphics-postprocessing-render-bloom");
            Graphics_PostProcessing_RenderChroma = root.Q<Toggle>("graphics-postprocessing-render-chroma");
            Graphics_PostProcessing_RenderVignette = root.Q<Toggle>("graphics-postprocessing-render-vignette");
            Graphics_PostProcessing_RenderLens = root.Q<Toggle>("graphics-postprocessing-render-lens");
            Graphics_PostProcessing_RenderGrain = root.Q<Toggle>("graphics-postprocessing-render-grain");
            Graphics_PostProcessing_RenderMotionBlur = root.Q<Toggle>("graphics-postprocessing-render-motion-blur");
            Graphics_PostProcessing_RenderColorCurves = root.Q<Toggle>("graphics-postprocessing-render-color-curves");
            Graphics_PostProcessing_RenderLiftGammaGain =
                root.Q<Toggle>("graphics-postprocessing-render-lift-gamma-gain");
            Graphics_PostProcessing_RenderShadowsMidtonesHighlights =
                root.Q<Toggle>("graphics-postprocessing-render-shadows-midtones-highlights");
            Graphics_PostProcessing_RenderWhiteBalance = root.Q<Toggle>("graphics-postprocessing-render-white-balance");
            Graphics_PostProcessing_RenderAnalogGlitch = root.Q<Toggle>("graphics-postprocessing-render-analog-glitch");
            Graphics_PostProcessing_RenderDigitalGlitch =
                root.Q<Toggle>("graphics-postprocessing-render-digital-glitch");

            Interface_StatsActive = root.Q<Toggle>("interface-stats-active");
            Interface_StatsAlignmentX = root.Q<FloatField>("interface-stats-alignment-x");
            Interface_StatsAlignmentY = root.Q<FloatField>("interface-stats-alignment-y");
            _statsAlignmentPresets = new AlignmentPresetGridWrapper(root, "interface-stats-preset");

            GameEditor_Autosave = root.Q<Toggle>("game-editor-autosave");
            GameEditor_AutosaveRate = root.Q<FloatField>("game-editor-autosave-rate");
            GameEditor_MaxAutosaveFiles = root.Q<IntegerField>("game-editor-max-autosave-files");
            GameEditor_CameraMinSize = root.Q<FloatField>("game-editor-camera-min-size");
            GameEditor_CameraMaxSize = root.Q<FloatField>("game-editor-camera-max-size");
            GameEditor_MultiSelectRequiresHold = root.Q<Toggle>("game-editor-multi-select-requires-hold");
            GameEditor_RenderInframes = root.Q<Toggle>("game-editor-render-inframes");
            GameEditor_PreviewColliderOnSelect = root.Q<Toggle>("game-editor-preview-collider-on-select");
            GameEditor_PickInvisibleAABB = root.Q<Toggle>("game-editor-pick-invisible-aabb");
            GameEditor_GridSize = root.Q<FloatField>("game-editor-grid-size");
            GameEditor_GridOpacity = root.Q<Slider>("game-editor-grid-opacity");
            GameEditor_LevelSerializeMode = root.Q<DropdownField>("game-editor-level-serialize-mode");
            GameEditor_ResourcesSerializeMode = root.Q<DropdownField>("game-editor-resources-serialize-mode");
            GameEditor_CopySerializeMode = root.Q<DropdownField>("game-editor-copy-serialize-mode");
        }

        public void Register()
        {
            General_ResourceParallelLoadCount.SubscribeCallbackValue(General_ResourceParallelLoadCount_Changed)
                .AddTo(_disposables);
            General_ResourceWebTimeout.SubscribeCallbackValue(General_ResourceWebTimeout_Changed).AddTo(_disposables);
            General_Language.SubscribeCallbackValue(General_Language_Changed).AddTo(_disposables);

            Audio_Volume.SubscribeCallbackValue(Audio_Volume_Changed).AddTo(_disposables);
            Audio_Game.SubscribeCallbackValue(Audio_Game_Changed).AddTo(_disposables);
            Audio_UI.SubscribeCallbackValue(Audio_UI_Changed).AddTo(_disposables);

            Graphics_FramerateTarget_Choices.Register().AddTo(_disposables);
            Graphics_AntiAliasing_Type_Choices.Register().AddTo(_disposables);

            Graphics_FramerateTarget.SubscribeCallbackValue(Graphics_FramerateTarget_Changed, Graphics_FramerateTarget)
                .AddTo(_disposables);
            Graphics_FixedFramerate.SubscribeCallbackValue(Graphics_FixedFramerate_Changed).AddTo(_disposables);

            Graphics_AntiAliasing_Type
                .SubscribeCallbackValue(Graphics_AntiAliasing_Type_Changed, Graphics_AntiAliasing_Type)
                .AddTo(_disposables);
            Graphics_AntiAliasing_Msaa
                .SubscribeCallbackValue(Graphics_AntiAliasing_Msaa_Changed, Graphics_AntiAliasing_Msaa)
                .AddTo(_disposables);
            Graphics_AntiAliasing_Hdr.SubscribeCallbackValue(Graphics_AntiAliasing_Hdr_Changed).AddTo(_disposables);

            Graphics_Textures_Compression_Choices.Register().AddTo(_disposables);
            Graphics_Textures_SizeLimit_Choices.Register().AddTo(_disposables);
            Graphics_Textures_Mipmaps_Choices.Register().AddTo(_disposables);

            Graphics_Textures_Compression
                .SubscribeCallbackValue(Graphics_Textures_Compression_Changed, Graphics_Textures_Compression)
                .AddTo(_disposables);
            Graphics_Textures_SizeLimit
                .SubscribeCallbackValue(Graphics_Textures_SizeLimit_Changed, Graphics_Textures_SizeLimit)
                .AddTo(_disposables);
            Graphics_Textures_Mipmaps
                .SubscribeCallbackValue(Graphics_Textures_Mipmaps_Changed, Graphics_Textures_Mipmaps)
                .AddTo(_disposables);

            Graphics_Audio_Render.SubscribeCallbackValue(Graphics_Audio_Render_Changed).AddTo(_disposables);
            Graphics_Audio_RenderEffects.SubscribeCallbackValue(Graphics_Audio_RenderEffects_Changed)
                .AddTo(_disposables);
            Graphics_Audio_ResyncJumpTime.SubscribeCallbackValue(Graphics_Audio_ResyncJumpTime_Changed)
                .AddTo(_disposables);
            Graphics_Audio_SyncDeadZone.SubscribeCallbackValue(Graphics_Audio_SyncDeadZone_Changed).AddTo(_disposables);
            Graphics_Audio_PitchCorrection.SubscribeCallbackValue(Graphics_Audio_PitchCorrection_Changed)
                .AddTo(_disposables);
            Graphics_Audio_UseScrub.SubscribeCallbackValue(Graphics_Audio_UseScrub_Changed).AddTo(_disposables);
            Graphics_Audio_ScrubTime.SubscribeCallbackValue(Graphics_Audio_ScrubTime_Changed).AddTo(_disposables);

            Graphics_Effects_Render.SubscribeCallbackValue(Graphics_Effects_Render_Changed).AddTo(_disposables);
            Graphics_Effects_FramerateTarget
                .SubscribeCallbackValue(Graphics_Effects_FramerateTarget_Changed, Graphics_Effects_FramerateTarget)
                .AddTo(_disposables);
            Graphics_Effects_FixedFramerate.SubscribeCallbackValue(Graphics_Effects_FixedFramerate_Changed)
                .AddTo(_disposables);
            Graphics_Effects_MaxScrubTime.SubscribeCallbackValue(Graphics_Effects_MaxScrubTime_Changed)
                .AddTo(_disposables);
            Graphics_Effects_ReplayStepBudget.SubscribeCallbackValue(Graphics_Effects_ReplayStepBudget_Changed)
                .AddTo(_disposables);
            Graphics_Effects_FrameStepBudget.SubscribeCallbackValue(Graphics_Effects_FrameStepBudget_Changed)
                .AddTo(_disposables);

            Graphics_PostProcessing_Render.SubscribeCallbackValue(Graphics_PostProcessing_Render_Changed)
                .AddTo(_disposables);
            Graphics_PostProcessing_RenderBloom.SubscribeCallbackValue(Graphics_PostProcessing_RenderBloom_Changed)
                .AddTo(_disposables);
            Graphics_PostProcessing_RenderChroma.SubscribeCallbackValue(Graphics_PostProcessing_RenderChroma_Changed)
                .AddTo(_disposables);
            Graphics_PostProcessing_RenderVignette
                .SubscribeCallbackValue(Graphics_PostProcessing_RenderVignette_Changed).AddTo(_disposables);
            Graphics_PostProcessing_RenderLens.SubscribeCallbackValue(Graphics_PostProcessing_RenderLens_Changed)
                .AddTo(_disposables);
            Graphics_PostProcessing_RenderGrain.SubscribeCallbackValue(Graphics_PostProcessing_RenderGrain_Changed)
                .AddTo(_disposables);
            Graphics_PostProcessing_RenderMotionBlur
                .SubscribeCallbackValue(Graphics_PostProcessing_RenderMotionBlur_Changed).AddTo(_disposables);
            Graphics_PostProcessing_RenderColorCurves
                .SubscribeCallbackValue(Graphics_PostProcessing_RenderColorCurves_Changed).AddTo(_disposables);
            Graphics_PostProcessing_RenderLiftGammaGain
                .SubscribeCallbackValue(Graphics_PostProcessing_RenderLiftGammaGain_Changed).AddTo(_disposables);
            Graphics_PostProcessing_RenderShadowsMidtonesHighlights
                .SubscribeCallbackValue(Graphics_PostProcessing_RenderShadowsMidtonesHighlights_Changed)
                .AddTo(_disposables);
            Graphics_PostProcessing_RenderWhiteBalance
                .SubscribeCallbackValue(Graphics_PostProcessing_RenderWhiteBalance_Changed).AddTo(_disposables);
            Graphics_PostProcessing_RenderAnalogGlitch
                .SubscribeCallbackValue(Graphics_PostProcessing_RenderAnalogGlitch_Changed).AddTo(_disposables);
            Graphics_PostProcessing_RenderDigitalGlitch
                .SubscribeCallbackValue(Graphics_PostProcessing_RenderDigitalGlitch_Changed).AddTo(_disposables);

            Interface_StatsActive.SubscribeCallbackValue(Interface_StatsActive_Changed).AddTo(_disposables);
            Interface_StatsAlignmentX.SubscribeCallbackValue(Interface_StatsAlignmentX_Changed).AddTo(_disposables);
            Interface_StatsAlignmentY.SubscribeCallbackValue(Interface_StatsAlignmentY_Changed).AddTo(_disposables);
            _statsAlignmentPresets.Picked.Subscribe(Interface_StatsAlignment_Picked).AddTo(_disposables);

            GameEditor_Autosave.SubscribeCallbackValue(GameEditor_Autosave_Changed).AddTo(_disposables);
            GameEditor_AutosaveRate.SubscribeCallbackValue(GameEditor_AutosaveRate_Changed).AddTo(_disposables);
            GameEditor_MaxAutosaveFiles.SubscribeCallbackValue(GameEditor_MaxAutosaveFiles_Changed).AddTo(_disposables);
            GameEditor_CameraMinSize.SubscribeCallbackValue(GameEditor_CameraMinSize_Changed).AddTo(_disposables);
            GameEditor_CameraMaxSize.SubscribeCallbackValue(GameEditor_CameraMaxSize_Changed).AddTo(_disposables);
            GameEditor_MultiSelectRequiresHold.SubscribeCallbackValue(GameEditor_MultiSelectRequiresHold_Changed)
                .AddTo(_disposables);
            GameEditor_RenderInframes.SubscribeCallbackValue(GameEditor_RenderInframes_Changed).AddTo(_disposables);
            GameEditor_PreviewColliderOnSelect.SubscribeCallbackValue(GameEditor_PreviewColliderOnSelect_Changed)
                .AddTo(_disposables);
            GameEditor_PickInvisibleAABB.SubscribeCallbackValue(GameEditor_PickInvisibleAABB_Changed)
                .AddTo(_disposables);
            GameEditor_GridSize.SubscribeCallbackValue(GameEditor_GridSize_Changed).AddTo(_disposables);
            GameEditor_GridOpacity.SubscribeCallbackValue(GameEditor_GridOpacity_Changed).AddTo(_disposables);
            GameEditor_LevelSerializeMode
                .SubscribeCallbackValue(GameEditor_LevelSerializeMode_Changed, GameEditor_LevelSerializeMode)
                .AddTo(_disposables);
            GameEditor_ResourcesSerializeMode
                .SubscribeCallbackValue(GameEditor_ResourcesSerializeMode_Changed, GameEditor_ResourcesSerializeMode)
                .AddTo(_disposables);
            GameEditor_CopySerializeMode
                .SubscribeCallbackValue(GameEditor_CopySerializeMode_Changed, GameEditor_CopySerializeMode)
                .AddTo(_disposables);
        }

        public void Unregister()
        {
            _disposables.Clear();
        }

        // Empty code <-> "System": stored empty means "follow the device", and showing a blank
        // dropdown row for it would read as a broken setting rather than as a choice.
        private List<string> BuildLanguageChoices()
        {
            var languages = _text?.AvailableLanguages;
            var choices = new List<string>((languages?.Count ?? 0) + 1) { SystemLanguageChoice };
            if (languages == null) return choices;

            foreach (var code in languages)
                if (!string.IsNullOrEmpty(code))
                    choices.Add(code);
            return choices;
        }

        private static string ChoiceOfCode(string code)
            => string.IsNullOrEmpty(code) ? SystemLanguageChoice : code;

        private static string CodeOfChoice(string choice)
            => choice == SystemLanguageChoice ? string.Empty : choice;

        public void Dispose()
        {
            Unregister();
            _statsAlignmentPresets.Dispose();
        }

        private void General_ResourceParallelLoadCount_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.General.ResourceParallelLoadCount = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void General_ResourceWebTimeout_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.General.ResourceWebTimeout = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void General_Language_Changed(ChangeEvent<string> e)
        {
            _gameData.Settings.General.Language = CodeOfChoice(e.newValue);
            _onAnyChanged.OnNext(Unit.Default);
        }
        // TODO bug on start, it changes on loading, also for all other enums (i guess)

        private void Interface_StatsActive_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.StatsActive = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_StatsAlignmentX_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Interface.StatsAlignmentX = e.newValue;
            RefreshStatsAlignmentPresets();
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_StatsAlignmentY_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Interface.StatsAlignmentY = e.newValue;
            RefreshStatsAlignmentPresets();
            _onAnyChanged.OnNext(Unit.Default);
        }

        // Assigning the fields is the whole action: each raises its own ChangeEvent, which writes the
        // model and reports the change exactly as typing the number would.
        private void Interface_StatsAlignment_Picked(float2 preset)
        {
            Interface_StatsAlignmentX.value = preset.x;
            Interface_StatsAlignmentY.value = preset.y;
        }

        private void RefreshStatsAlignmentPresets()
        {
            _statsAlignmentPresets.SetCurrent(new float2(
                _gameData.Settings.Interface.StatsAlignmentX,
                _gameData.Settings.Interface.StatsAlignmentY));
        }

        private void Audio_Volume_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Audio.Volume = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Audio_Game_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Audio.Game = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Audio_UI_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Audio.UI = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_FramerateTarget_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.Graphics.FramerateTarget = (FramerateTarget)field.index;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_FixedFramerate_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.Graphics.FixedFramerate = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // Both dropdowns map through AntiAliasingModeUtils rather than casting the index: the MSAA
        // list does not offer None, so its index is NOT its enum value (see that class's header).
        private void Graphics_AntiAliasing_Type_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.Graphics.AntiAliasing.Type = AntiAliasingModeUtils.TypeFromIndex(field.index);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_AntiAliasing_Msaa_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.Graphics.AntiAliasing.Msaa = AntiAliasingModeUtils.MsaaFromIndex(field.index);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_AntiAliasing_Hdr_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.AntiAliasing.Hdr = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // These three are read when a level's resources LOAD, so nothing applies them here the way
        // AntiAliasingApplier applies its own - the next level (or the next Reimport in the editor)
        // is when they take effect. That is stated in each field's tooltip rather than enforced by
        // reloading every open texture behind the player's back.

        private void Graphics_Textures_Compression_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.Graphics.Textures.Compression = (TextureCompressionMode)field.index;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Textures_SizeLimit_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.Graphics.Textures.SizeLimit = (TextureSizeLimit)field.index;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Textures_Mipmaps_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.Graphics.Textures.Mipmaps = (TextureMipmapMode)field.index;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Audio_Render_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.Audio.Render = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Audio_RenderEffects_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.Audio.RenderEffects = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Audio_ResyncJumpTime_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Graphics.Audio.ResyncJumpTime = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Audio_SyncDeadZone_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Graphics.Audio.SyncDeadZone = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Audio_PitchCorrection_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Graphics.Audio.PitchCorrection = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Audio_UseScrub_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.Audio.UseScrub = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Audio_ScrubTime_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Graphics.Audio.ScrubTime = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Effects_Render_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.Effects.Render = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Effects_FramerateTarget_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.Graphics.Effects.FramerateTarget = (FramerateTarget)field.index;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Effects_FixedFramerate_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.Graphics.Effects.FixedFramerate = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Effects_MaxScrubTime_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Graphics.Effects.MaxScrubTime = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Effects_ReplayStepBudget_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.Graphics.Effects.ReplayStepBudget = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Effects_FrameStepBudget_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.Graphics.Effects.FrameStepBudget = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_Render_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.Render = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderBloom_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderBloom = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderChroma_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderChroma = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderVignette_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderVignette = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderLens_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderLens = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderGrain_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderGrain = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderMotionBlur_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderMotionBlur = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderColorCurves_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderColorCurves = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderLiftGammaGain_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderLiftGammaGain = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderShadowsMidtonesHighlights_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderShadowsMidtonesHighlights = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderWhiteBalance_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderWhiteBalance = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderAnalogGlitch_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderAnalogGlitch = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_PostProcessing_RenderDigitalGlitch_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.PostProcessing.RenderDigitalGlitch = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Autosave_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Autosave = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_AutosaveRate_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.AutosaveRate = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_MaxAutosaveFiles_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.GameEditor.MaxAutosaveFiles = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_CameraMinSize_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.CameraMinSize = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_CameraMaxSize_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.CameraMaxSize = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_MultiSelectRequiresHold_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.MultiSelectRequiresHold = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_RenderInframes_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.RenderInframes = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_PreviewColliderOnSelect_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.PreviewColliderOnSelect = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_PickInvisibleAABB_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.PickInvisibleAABB = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // A cell of zero or less is not a grid at all - it would divide the whole viewport by nothing
        // and ask the overlay for an unbounded line count, so the model never holds one (the SDK's
        // own RuleMinValue says the same thing about the stored value).
        private void GameEditor_GridSize_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.GridSize = math.max(e.newValue, ValueRules.MinGridSize);
            _onAnyChanged.OnNext(Unit.Default);
        }

        // Only the grid's ALPHA is authored - its hue is the inverse of whatever the camera is
        // showing on the current frame, and the camera's own alpha never takes part (see
        // GridOverlayService.ResolveColor).
        private void GameEditor_GridOpacity_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.GridOpacity = math.saturate(e.newValue);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_LevelSerializeMode_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.GameEditor.LevelSerializeMode = SerializationModeUtils.FromIndex(field.index);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_ResourcesSerializeMode_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.GameEditor.ResourcesSerializeMode = SerializationModeUtils.FromIndex(field.index);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_CopySerializeMode_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.GameEditor.CopySerializeMode = SerializationModeUtils.FromIndex(field.index);
            _onAnyChanged.OnNext(Unit.Default);
        }


        public void Push()
        {
            General_ResourceParallelLoadCount.value = _gameData.Settings.General.ResourceParallelLoadCount;
            General_ResourceWebTimeout.value = _gameData.Settings.General.ResourceWebTimeout;
            General_Language.value = ChoiceOfCode(_gameData.Settings.General.Language);

            Audio_Volume.value = _gameData.Settings.Audio.Volume;
            Audio_Game.value = _gameData.Settings.Audio.Game;
            Audio_UI.value = _gameData.Settings.Audio.UI;

            Graphics_FramerateTarget.index = (int)_gameData.Settings.Graphics.FramerateTarget;
            Graphics_FixedFramerate.value = _gameData.Settings.Graphics.FixedFramerate;

            Graphics_AntiAliasing_Type.index =
                AntiAliasingModeUtils.TypeToIndex(_gameData.Settings.Graphics.AntiAliasing.Type);
            Graphics_AntiAliasing_Msaa.index =
                AntiAliasingModeUtils.MsaaToIndex(_gameData.Settings.Graphics.AntiAliasing.Msaa);
            Graphics_AntiAliasing_Hdr.value = _gameData.Settings.Graphics.AntiAliasing.Hdr;

            Graphics_Textures_Compression.index = (int)_gameData.Settings.Graphics.Textures.Compression;
            Graphics_Textures_SizeLimit.index = (int)_gameData.Settings.Graphics.Textures.SizeLimit;
            Graphics_Textures_Mipmaps.index = (int)_gameData.Settings.Graphics.Textures.Mipmaps;

            Graphics_Audio_Render.value = _gameData.Settings.Graphics.Audio.Render;
            Graphics_Audio_RenderEffects.value = _gameData.Settings.Graphics.Audio.RenderEffects;
            Graphics_Audio_ResyncJumpTime.value = _gameData.Settings.Graphics.Audio.ResyncJumpTime;
            Graphics_Audio_SyncDeadZone.value = _gameData.Settings.Graphics.Audio.SyncDeadZone;
            Graphics_Audio_PitchCorrection.value = _gameData.Settings.Graphics.Audio.PitchCorrection;
            Graphics_Audio_UseScrub.value = _gameData.Settings.Graphics.Audio.UseScrub;
            Graphics_Audio_ScrubTime.value = _gameData.Settings.Graphics.Audio.ScrubTime;

            Graphics_Effects_Render.value = _gameData.Settings.Graphics.Effects.Render;
            Graphics_Effects_FramerateTarget.index = (int)_gameData.Settings.Graphics.Effects.FramerateTarget;
            Graphics_Effects_FixedFramerate.value = _gameData.Settings.Graphics.Effects.FixedFramerate;
            Graphics_Effects_MaxScrubTime.value = _gameData.Settings.Graphics.Effects.MaxScrubTime;
            Graphics_Effects_ReplayStepBudget.value = _gameData.Settings.Graphics.Effects.ReplayStepBudget;
            Graphics_Effects_FrameStepBudget.value = _gameData.Settings.Graphics.Effects.FrameStepBudget;

            Graphics_PostProcessing_Render.value = _gameData.Settings.Graphics.PostProcessing.Render;
            Graphics_PostProcessing_RenderBloom.value = _gameData.Settings.Graphics.PostProcessing.RenderBloom;
            Graphics_PostProcessing_RenderChroma.value = _gameData.Settings.Graphics.PostProcessing.RenderChroma;
            Graphics_PostProcessing_RenderVignette.value = _gameData.Settings.Graphics.PostProcessing.RenderVignette;
            Graphics_PostProcessing_RenderLens.value = _gameData.Settings.Graphics.PostProcessing.RenderLens;
            Graphics_PostProcessing_RenderGrain.value = _gameData.Settings.Graphics.PostProcessing.RenderGrain;
            Graphics_PostProcessing_RenderMotionBlur.value =
                _gameData.Settings.Graphics.PostProcessing.RenderMotionBlur;
            Graphics_PostProcessing_RenderColorCurves.value =
                _gameData.Settings.Graphics.PostProcessing.RenderColorCurves;
            Graphics_PostProcessing_RenderLiftGammaGain.value =
                _gameData.Settings.Graphics.PostProcessing.RenderLiftGammaGain;
            Graphics_PostProcessing_RenderShadowsMidtonesHighlights.value =
                _gameData.Settings.Graphics.PostProcessing.RenderShadowsMidtonesHighlights;
            Graphics_PostProcessing_RenderWhiteBalance.value =
                _gameData.Settings.Graphics.PostProcessing.RenderWhiteBalance;
            Graphics_PostProcessing_RenderAnalogGlitch.value =
                _gameData.Settings.Graphics.PostProcessing.RenderAnalogGlitch;
            Graphics_PostProcessing_RenderDigitalGlitch.value =
                _gameData.Settings.Graphics.PostProcessing.RenderDigitalGlitch;

            Interface_StatsActive.value = _gameData.Settings.Interface.StatsActive;
            Interface_StatsAlignmentX.value = _gameData.Settings.Interface.StatsAlignmentX;
            Interface_StatsAlignmentY.value = _gameData.Settings.Interface.StatsAlignmentY;
            RefreshStatsAlignmentPresets();

            GameEditor_Autosave.value = _gameData.Settings.GameEditor.Autosave;
            GameEditor_AutosaveRate.value = _gameData.Settings.GameEditor.AutosaveRate;
            GameEditor_MaxAutosaveFiles.value = _gameData.Settings.GameEditor.MaxAutosaveFiles;
            GameEditor_CameraMinSize.value = _gameData.Settings.GameEditor.CameraMinSize;
            GameEditor_CameraMaxSize.value = _gameData.Settings.GameEditor.CameraMaxSize;
            GameEditor_MultiSelectRequiresHold.value = _gameData.Settings.GameEditor.MultiSelectRequiresHold;
            GameEditor_RenderInframes.value = _gameData.Settings.GameEditor.RenderInframes;
            GameEditor_PreviewColliderOnSelect.value = _gameData.Settings.GameEditor.PreviewColliderOnSelect;
            GameEditor_PickInvisibleAABB.value = _gameData.Settings.GameEditor.PickInvisibleAABB;
            GameEditor_GridSize.value = _gameData.Settings.GameEditor.GridSize;
            GameEditor_GridOpacity.value = _gameData.Settings.GameEditor.GridOpacity;
            GameEditor_LevelSerializeMode.index =
                SerializationModeUtils.ToIndex(_gameData.Settings.GameEditor.LevelSerializeMode);
            GameEditor_ResourcesSerializeMode.index =
                SerializationModeUtils.ToIndex(_gameData.Settings.GameEditor.ResourcesSerializeMode);
            GameEditor_CopySerializeMode.index =
                SerializationModeUtils.ToIndex(_gameData.Settings.GameEditor.CopySerializeMode);
        }

        public void Pull()
        {
            _gameData.Settings.General.ResourceParallelLoadCount = General_ResourceParallelLoadCount.value;
            _gameData.Settings.General.ResourceWebTimeout = General_ResourceWebTimeout.value;
            _gameData.Settings.General.Language = CodeOfChoice(General_Language.value);

            _gameData.Settings.Audio.Volume = Audio_Volume.value;
            _gameData.Settings.Audio.Game = Audio_Game.value;
            _gameData.Settings.Audio.UI = Audio_UI.value;

            _gameData.Settings.Graphics.FramerateTarget = (FramerateTarget)Graphics_FramerateTarget.index;
            _gameData.Settings.Graphics.FixedFramerate = Graphics_FixedFramerate.value;

            _gameData.Settings.Graphics.AntiAliasing.Type =
                AntiAliasingModeUtils.TypeFromIndex(Graphics_AntiAliasing_Type.index);
            _gameData.Settings.Graphics.AntiAliasing.Msaa =
                AntiAliasingModeUtils.MsaaFromIndex(Graphics_AntiAliasing_Msaa.index);
            _gameData.Settings.Graphics.AntiAliasing.Hdr = Graphics_AntiAliasing_Hdr.value;

            _gameData.Settings.Graphics.Textures.Compression =
                (TextureCompressionMode)Graphics_Textures_Compression.index;
            _gameData.Settings.Graphics.Textures.SizeLimit =
                (TextureSizeLimit)Graphics_Textures_SizeLimit.index;
            _gameData.Settings.Graphics.Textures.Mipmaps =
                (TextureMipmapMode)Graphics_Textures_Mipmaps.index;

            _gameData.Settings.Graphics.Audio.Render = Graphics_Audio_Render.value;
            _gameData.Settings.Graphics.Audio.RenderEffects = Graphics_Audio_RenderEffects.value;
            _gameData.Settings.Graphics.Audio.ResyncJumpTime = Graphics_Audio_ResyncJumpTime.value;
            _gameData.Settings.Graphics.Audio.SyncDeadZone = Graphics_Audio_SyncDeadZone.value;
            _gameData.Settings.Graphics.Audio.PitchCorrection = Graphics_Audio_PitchCorrection.value;
            _gameData.Settings.Graphics.Audio.UseScrub = Graphics_Audio_UseScrub.value;
            _gameData.Settings.Graphics.Audio.ScrubTime = Graphics_Audio_ScrubTime.value;

            _gameData.Settings.Graphics.Effects.Render = Graphics_Effects_Render.value;
            _gameData.Settings.Graphics.Effects.FramerateTarget =
                (FramerateTarget)Graphics_Effects_FramerateTarget.index;
            _gameData.Settings.Graphics.Effects.FixedFramerate = Graphics_Effects_FixedFramerate.value;
            _gameData.Settings.Graphics.Effects.MaxScrubTime = Graphics_Effects_MaxScrubTime.value;
            _gameData.Settings.Graphics.Effects.ReplayStepBudget = Graphics_Effects_ReplayStepBudget.value;
            _gameData.Settings.Graphics.Effects.FrameStepBudget = Graphics_Effects_FrameStepBudget.value;

            _gameData.Settings.Graphics.PostProcessing.Render = Graphics_PostProcessing_Render.value;
            _gameData.Settings.Graphics.PostProcessing.RenderBloom = Graphics_PostProcessing_RenderBloom.value;
            _gameData.Settings.Graphics.PostProcessing.RenderChroma = Graphics_PostProcessing_RenderChroma.value;
            _gameData.Settings.Graphics.PostProcessing.RenderVignette = Graphics_PostProcessing_RenderVignette.value;
            _gameData.Settings.Graphics.PostProcessing.RenderLens = Graphics_PostProcessing_RenderLens.value;
            _gameData.Settings.Graphics.PostProcessing.RenderGrain = Graphics_PostProcessing_RenderGrain.value;
            _gameData.Settings.Graphics.PostProcessing.RenderMotionBlur =
                Graphics_PostProcessing_RenderMotionBlur.value;
            _gameData.Settings.Graphics.PostProcessing.RenderColorCurves =
                Graphics_PostProcessing_RenderColorCurves.value;
            _gameData.Settings.Graphics.PostProcessing.RenderLiftGammaGain =
                Graphics_PostProcessing_RenderLiftGammaGain.value;
            _gameData.Settings.Graphics.PostProcessing.RenderShadowsMidtonesHighlights =
                Graphics_PostProcessing_RenderShadowsMidtonesHighlights.value;
            _gameData.Settings.Graphics.PostProcessing.RenderWhiteBalance =
                Graphics_PostProcessing_RenderWhiteBalance.value;
            _gameData.Settings.Graphics.PostProcessing.RenderAnalogGlitch =
                Graphics_PostProcessing_RenderAnalogGlitch.value;
            _gameData.Settings.Graphics.PostProcessing.RenderDigitalGlitch =
                Graphics_PostProcessing_RenderDigitalGlitch.value;

            _gameData.Settings.Interface.StatsActive = Interface_StatsActive.value;
            _gameData.Settings.Interface.StatsAlignmentX = Interface_StatsAlignmentX.value;
            _gameData.Settings.Interface.StatsAlignmentY = Interface_StatsAlignmentY.value;

            _gameData.Settings.GameEditor.Autosave = GameEditor_Autosave.value;
            _gameData.Settings.GameEditor.AutosaveRate = GameEditor_AutosaveRate.value;
            _gameData.Settings.GameEditor.MaxAutosaveFiles = GameEditor_MaxAutosaveFiles.value;
            _gameData.Settings.GameEditor.CameraMinSize = GameEditor_CameraMinSize.value;
            _gameData.Settings.GameEditor.CameraMaxSize = GameEditor_CameraMaxSize.value;
            _gameData.Settings.GameEditor.MultiSelectRequiresHold = GameEditor_MultiSelectRequiresHold.value;
            _gameData.Settings.GameEditor.RenderInframes = GameEditor_RenderInframes.value;
            _gameData.Settings.GameEditor.PreviewColliderOnSelect = GameEditor_PreviewColliderOnSelect.value;
            _gameData.Settings.GameEditor.PickInvisibleAABB = GameEditor_PickInvisibleAABB.value;
            _gameData.Settings.GameEditor.LevelSerializeMode =
                SerializationModeUtils.FromIndex(GameEditor_LevelSerializeMode.index);
            _gameData.Settings.GameEditor.ResourcesSerializeMode =
                SerializationModeUtils.FromIndex(GameEditor_ResourcesSerializeMode.index);
            _gameData.Settings.GameEditor.CopySerializeMode =
                SerializationModeUtils.FromIndex(GameEditor_CopySerializeMode.index);
        }
    }
}