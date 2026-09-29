using System;
using System.Collections.Generic;
using System.Globalization;
using BH.Core.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.SDK.Rules;
using BH.Shared.Localization;
using BH.Services.Shared.Elements;
using BH.Services.Shared.UI;
using BH.Shared.UI;
using BH.Shared.Extensions;
using BH.Shared.Profiling;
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

        public readonly Toggle General_ShowAllFoundContent;
        public readonly IntegerField General_ResourceParallelLoadCount;
        public readonly FloatField General_ResourceWebTimeout;
        public readonly DropdownField General_Language;

        // "System" plus whatever locales the project SHIPS, asked of the table rather than listed
        // here. The list used to be fourteen BCP-47 codes against two locale assets, so twelve of
        // the choices were a language the player could select and never see. What a LEVEL may carry
        // is a different question and still unrestricted - any code resolves, falling back rather
        // than being rejected.
        private const string SystemLanguageChoice = "System";

        /// <summary>The localized "follow the device" row, captioned with the locale on screen
        /// ("System (en)"). Every other row names its language in itself ("Русский (ru)").</summary>
        private const string SystemLanguageKey = "settings_general_language_system";

        private const string NativeResolutionKey = "settings_graphics_resolution_native";

        // Resolved once and kept, because it is also the SENTINEL: an empty stored language means
        // "follow the device", and the row standing for it is matched by this exact string. A
        // language change re-resolves it and rebuilds both lists (RefreshLocalizedChoices), which is
        // the one moment the two could disagree.
        private string _systemLanguageChoice = SystemLanguageChoice;

        /// <summary> The code behind each row of <see cref="General_Language"/>, index for index;
        /// the empty code is "System". </summary>
        private readonly List<string> _languageCodes = new();

        // The order the markup authored and every index in this file assumes, which is
        // AntiAliasingModeUtils.TypeToIndex's own - not the enum's declaration order.
        private static readonly AntiAliasingType[] AntiAliasingTypeOrder =
        {
            AntiAliasingType.None, AntiAliasingType.Msaa, AntiAliasingType.Fxaa,
        };

        public readonly Slider Audio_Volume;
        public readonly Slider Audio_Game;
        public readonly Slider Audio_UI;
        public readonly Slider Audio_EditorUI;
        public readonly Slider Audio_EditorGame;

        // THE FOUR AUDIO SLIDERS ARE THE ONLY ONES THAT SHOW A NUMBER, and it is a Label this class
        // writes rather than UI Toolkit's own `show-input-field`. That field formats with a plain
        // ToString, so a level of 0.5 draws as "0.5" and 0.75 as "0.75" - the digits stop lining up
        // under each other, which is exactly what the number was added to fix. Two decimals, always,
        // invariant culture: the same form the launch options' speed slider already reads in.
        private readonly Label Audio_Volume_Value;
        private readonly Label Audio_Game_Value;
        private readonly Label Audio_UI_Value;
        private readonly Label Audio_EditorUI_Value;
        private readonly Label Audio_EditorGame_Value;

        public readonly DropdownField Graphics_FramerateTarget;
        private readonly LocalizedEnumDropdown<FramerateTarget> Graphics_FramerateTarget_Choices;
        public readonly IntegerField Graphics_FixedFramerate;
        public readonly DropdownField Graphics_WindowMode;
        private readonly LocalizedEnumDropdown<WindowMode> Graphics_WindowMode_Choices;
        public readonly DropdownField Graphics_Resolution;
        private readonly ResolutionDropdown Graphics_Resolution_Choices;
        public readonly Slider Graphics_RenderScale;
        public readonly DropdownField Graphics_VSync;
        private readonly LocalizedEnumDropdown<VSyncMode> Graphics_VSync_Choices;

        public readonly DropdownField Graphics_AntiAliasing_Type;
        private readonly LocalizedEnumDropdown<AntiAliasingType> Graphics_AntiAliasing_Type_Choices;
        public readonly DropdownField Graphics_AntiAliasing_Msaa;
        public readonly Toggle Graphics_AntiAliasing_Hdr;

        // All three take their dropdown index straight from the enum value, unlike the anti-aliasing
        // pair above: every one of them starts at Auto = 0 and offers every member in declaration
        // order, so there is no list to disagree with.
        public readonly Toggle Graphics_CollidersMode_Active;
        public readonly Toggle Graphics_CollidersMode_UseAlpha;
        public readonly ColorWheelView Graphics_CollidersMode_Color;
        public readonly ColorWheelView Graphics_CollidersMode_Background;
        public readonly DropdownField Graphics_Textures_Compression;
        private readonly LocalizedEnumDropdown<TextureCompressionMode> Graphics_Textures_Compression_Choices;
        public readonly DropdownField Graphics_Textures_SizeLimit;
        private readonly LocalizedEnumDropdown<TextureSizeLimit> Graphics_Textures_SizeLimit_Choices;
        public readonly DropdownField Graphics_Textures_Mipmaps;
        private readonly LocalizedEnumDropdown<TextureMipmapMode> Graphics_Textures_Mipmaps_Choices;
        public readonly DropdownField Graphics_Textures_Filtering;
        private readonly LocalizedEnumDropdown<TextureFilterMode> Graphics_Textures_Filtering_Choices;
        public readonly DropdownField Graphics_Textures_CompressionQuality;
        private readonly LocalizedEnumDropdown<TextureCompressionQuality> Graphics_Textures_CompressionQuality_Choices;

        public readonly Toggle Graphics_Audio_Render;
        public readonly Toggle Graphics_Audio_RenderEffects;
        public readonly Slider Graphics_Audio_ResyncJumpTime;
        public readonly Slider Graphics_Audio_SyncDeadZone;
        public readonly Slider Graphics_Audio_PitchCorrection;
        public readonly Toggle Graphics_Audio_UseScrub;
        public readonly FloatField Graphics_Audio_ScrubTime;

        public readonly Toggle Graphics_Effects_Render;
        public readonly Toggle Graphics_Avatar_Render;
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

        public readonly Toggle Interface_OpenMenuOnLose;
        public readonly DropdownField Interface_MenuBackground;
        private readonly LocalizedEnumDropdown<MenuBackgroundKind> Interface_MenuBackground_Choices;
        public readonly DropdownField Interface_LevelsLayout;
        private readonly LocalizedEnumDropdown<LevelBrowserLayout> Interface_LevelsLayout_Choices;
        public readonly DropdownField Interface_ScreenOrientation;
        private readonly LocalizedEnumDropdown<ScreenOrientationLock> Interface_ScreenOrientation_Choices;
        public readonly Toggle Interface_ShowGameProgress;
        public readonly Toggle Interface_ShowGamePause;
        public readonly Toggle Interface_ShowGameInterface;
        public readonly Slider Interface_HitboxRingOpacity;
        public readonly Toggle Interface_AlertOnException;
        public readonly Toggle Interface_StatsActive;
        public readonly Toggle Interface_StatsFrameObjects;
        public readonly Toggle Interface_StatsLevelObjects;
        public readonly Toggle Interface_StatsMemory;
        public readonly Toggle Interface_StatsProfiling;
        public readonly FloatField Interface_StatsAlignmentX;
        public readonly FloatField Interface_StatsAlignmentY;

        // The grid writes nothing itself - it pushes the picked point through the same two fields a
        // hand-typed number goes through, so one change path serves both and the model is written in
        // exactly one place.
        private readonly AlignmentPresetGridWrapper _statsAlignmentPresets;

        // The grid's own container, held only so the nine buttons go dead together with the two
        // alignment fields beside them when the overlay is off. The wrapper above owns the buttons
        // and answers about the PICKED preset, which is a different question.
        private readonly VisualElement _statsAlignmentPresetsRoot;

        public readonly Toggle GameEditor_Autosave;

        /// <summary> What `--autosave` forced for this process, or null. While set, the toggle SHOWS it
        /// and the setting is never written from the toggle - the override is not the author's own tick. </summary>
        public bool? AutosaveOverride { get; set; }

        public readonly FloatField GameEditor_AutosaveRate;
        public readonly IntegerField GameEditor_MaxAutosaveFiles;
        public readonly FloatField GameEditor_CameraMinSize;
        public readonly FloatField GameEditor_CameraMaxSize;
        public readonly Toggle GameEditor_MultiSelectRequiresHold;
        public readonly Toggle GameEditor_RenderInframes;
        public readonly Toggle GameEditor_SyncTimelineExpansion;
        public readonly DropdownField GameEditor_HierarchyExpansion;
        private readonly LocalizedEnumDropdown<ExpansionMode> GameEditor_HierarchyExpansion_Choices;
        public readonly DropdownField GameEditor_TimelineExpansion;
        private readonly LocalizedEnumDropdown<ExpansionMode> GameEditor_TimelineExpansion_Choices;
        public readonly Toggle GameEditor_ToolResetOnTabChange;

        // THE ONE CONTROL ON THIS SCREEN THAT IS NOT A FIELD, and it breaks the triad in exactly one
        // way: Register and Pull have nothing to do for it. EnumMaskEditor subscribes its own toggles
        // when it is built, and its write callback has already written the model by the time anything
        // else here would read it back.
        public readonly EnumMaskEditor<ObjectTypeMask> GameEditor_ExpansionMask;
        public readonly Toggle GameEditor_PreviewColliderOnSelect;
        public readonly Toggle GameEditor_PickInvisibleAABB;
        public readonly Toggle GameEditor_GridActiveDefault;
        public readonly Toggle GameEditor_EffectsActiveDefault;
        public readonly FloatField GameEditor_GridSize;
        public readonly Slider GameEditor_GridOpacity;
        public readonly DropdownField GameEditor_TimeFormat;
        private readonly LocalizedEnumDropdown<TimelineTimeFormat> GameEditor_TimeFormat_Choices;
        public readonly DropdownField GameEditor_LevelSerializeMode;
        public readonly DropdownField GameEditor_ResourcesSerializeMode;
        public readonly DropdownField GameEditor_PublishLanguage;
        private readonly LocalizedEnumDropdown<PublishLanguage> GameEditor_PublishLanguage_Choices;

        public readonly IntegerField GameEditor_Savings_HistoryLength;
        public readonly IntegerField GameEditor_Savings_HistoryObjects;
        public readonly Toggle GameEditor_Camera_Invert;
        public readonly FloatField GameEditor_Camera_SensitivityX;
        public readonly FloatField GameEditor_Camera_SensitivityY;
        public readonly FloatField GameEditor_Camera_WheelMultiplier;
        public readonly Toggle GameEditor_Camera_ZoomToMouse;
        public readonly Toggle GameEditor_Player_ActiveDefault;
        public readonly Toggle GameEditor_Player_ResetGizmos;
        public readonly Toggle GameEditor_Player_BotControl;
        public readonly Toggle GameEditor_Player_BotDebug;
        public readonly Toggle GameEditor_Player_BotDebugGrid;
        public readonly Toggle GameEditor_Player_BotDebugTarget;
        public readonly Toggle GameEditor_Player_BotDebugReach;
        public readonly FloatField GameEditor_Selection_LongPressDelay;
        public readonly FloatField GameEditor_Selection_LongPressThreshold;
        public readonly Slider GameEditor_Selection_ColliderOpacity;
        public readonly Slider GameEditor_Selection_ColliderOpacityView;
        public readonly FloatField GameEditor_Gizmos_Scale;
        public readonly FloatField GameEditor_Creation_ShapeSizeX;
        public readonly FloatField GameEditor_Creation_ShapeSizeY;
        public readonly FloatField GameEditor_Creation_TextSizeX;
        public readonly FloatField GameEditor_Creation_TextSizeY;
        public readonly FloatField GameEditor_Timeline_SnapThreshold;
        public readonly FloatField GameEditor_Timeline_EdgeHandle;
        public readonly Toggle GameEditor_Timeline_LoopGlobal;
        public readonly Toggle GameEditor_Timeline_LoopLocal;
        public readonly FloatField GameEditor_Interface_DirtyFieldDelay;
        public readonly Toggle GameEditor_Interface_LogClamps;
        public readonly Toggle GameEditor_Interface_LogRules;
        public readonly Toggle GameEditor_Interface_LinkCollider;
        public readonly Toggle GameEditor_Interface_AutoOpenPanel;

        public readonly DropdownField GameEditor_Interface_RotationUnit;
        private readonly LocalizedEnumDropdown<AngleDisplayUnit> GameEditor_Interface_RotationUnit_Choices;
        public readonly DropdownField GameEditor_Interface_LevelsLayout;
        private readonly LocalizedEnumDropdown<LevelBrowserLayout> GameEditor_Interface_LevelsLayout_Choices;

        private readonly CompositeDisposable _disposables = new();

        private readonly Subject<Unit> _onAnyChanged = new();
        public IObservable<Unit> OnAnyChanged => _onAnyChanged;

        public SettingsValues(GameData gameData, ILocalizedText text, VisualElement root)
        {
            _gameData = gameData;
            _text = text;
            _systemLanguageChoice = ResolveSystemChoice();

            General_ShowAllFoundContent = root.Q<Toggle>("general-show-all-found-content");
            General_ResourceParallelLoadCount = root.Q<IntegerField>("general-resource-parallel-load-count");
            General_ResourceWebTimeout = root.Q<FloatField>("general-resource-web-timeout");
            General_Language = root.Q<DropdownField>("general-language");
            General_Language.choices = BuildLanguageChoices();

            Audio_Volume = root.Q<Slider>("audio-volume");
            Audio_Game = root.Q<Slider>("audio-game");
            Audio_UI = root.Q<Slider>("audio-ui");
            Audio_EditorUI = root.Q<Slider>("audio-editor-ui");
            Audio_EditorGame = root.Q<Slider>("audio-editor-game");
            Audio_Volume_Value = root.Q<Label>("audio-volume-value");
            Audio_Game_Value = root.Q<Label>("audio-game-value");
            Audio_UI_Value = root.Q<Label>("audio-ui-value");
            Audio_EditorUI_Value = root.Q<Label>("audio-editor-ui-value");
            Audio_EditorGame_Value = root.Q<Label>("audio-editor-game-value");

            Graphics_FramerateTarget = root.Q<DropdownField>("graphics-framerate-target");

            // The two dropdowns here whose choices are WORDS. MSAA's samples (x2/x4/x8) and the
            // serialization modes (Json/Blob) are identifiers rather than words - translating them
            // would be inventing a second name for something the file format already names, so
            // their choices stay authored in the markup.
            //
            // Nothing else changes: the wrapper only rewrites `choices` and keeps the index across a
            // language change, and every reader here already works in INDEXES rather than in text.
            Graphics_FramerateTarget_Choices =
                new LocalizedEnumDropdown<FramerateTarget>(Graphics_FramerateTarget, text);
            Graphics_FixedFramerate = root.Q<IntegerField>("graphics-fixed-framerate");
            Graphics_WindowMode = root.Q<DropdownField>("graphics-window-mode");
            Graphics_WindowMode_Choices =
                new LocalizedEnumDropdown<WindowMode>(Graphics_WindowMode, text);
            Graphics_Resolution = root.Q<DropdownField>("graphics-resolution");
            Graphics_Resolution_Choices = new ResolutionDropdown(Graphics_Resolution,
                text == null
                    ? ResolutionDropdown.NativeChoice
                    : text.GetOr(NativeResolutionKey, ResolutionDropdown.NativeChoice));
            Graphics_RenderScale = root.Q<Slider>("graphics-render-scale");
            Graphics_VSync = root.Q<DropdownField>("graphics-vsync");
            Graphics_VSync_Choices = new LocalizedEnumDropdown<VSyncMode>(Graphics_VSync, text);

            Graphics_AntiAliasing_Type = root.Q<DropdownField>("graphics-antialiasing-type");
            Graphics_AntiAliasing_Type_Choices =
                new LocalizedEnumDropdown<AntiAliasingType>(Graphics_AntiAliasing_Type, text,
                    AntiAliasingTypeOrder);
            Graphics_AntiAliasing_Msaa = root.Q<DropdownField>("graphics-antialiasing-msaa");
            Graphics_AntiAliasing_Hdr = root.Q<Toggle>("graphics-antialiasing-hdr");

            // Every one of these five states its order explicitly (SettingsEnumOrders) rather than
            // letting LocalizedEnumDropdown fall back to Enum.GetValues, which sorts by the member's
            // NUMBER - and a number here is what a settings file stores, so a rung appended to
            // TextureSizeLimit lands wherever it was appended rather than where it belongs on the
            // ladder. Supplying an order is also what makes an index stop equalling a member's value,
            // which is why all five read through Value and write through SetValueWithoutNotify.
            Graphics_CollidersMode_Active = root.Q<Toggle>("graphics-colliders-mode-active");
            Graphics_CollidersMode_UseAlpha = root.Q<Toggle>("graphics-colliders-mode-use-alpha");
            Graphics_CollidersMode_Color = new ColorWheelView(
                root.Q<VisualElement>("graphics-colliders-mode-color"), includeAlpha: true);
            Graphics_CollidersMode_Background = new ColorWheelView(
                root.Q<VisualElement>("graphics-colliders-mode-background"), includeAlpha: false);
            Graphics_Textures_Compression = root.Q<DropdownField>("graphics-textures-compression");
            Graphics_Textures_Compression_Choices =
                new LocalizedEnumDropdown<TextureCompressionMode>(Graphics_Textures_Compression, text,
                    SettingsEnumOrders.TextureCompression);
            Graphics_Textures_SizeLimit = root.Q<DropdownField>("graphics-textures-size-limit");
            Graphics_Textures_SizeLimit_Choices =
                new LocalizedEnumDropdown<TextureSizeLimit>(Graphics_Textures_SizeLimit, text,
                    SettingsEnumOrders.TextureSize);
            Graphics_Textures_Mipmaps = root.Q<DropdownField>("graphics-textures-mipmaps");
            Graphics_Textures_Mipmaps_Choices =
                new LocalizedEnumDropdown<TextureMipmapMode>(Graphics_Textures_Mipmaps, text,
                    SettingsEnumOrders.TextureMipmaps);
            Graphics_Textures_Filtering = root.Q<DropdownField>("graphics-textures-filtering");
            Graphics_Textures_Filtering_Choices =
                new LocalizedEnumDropdown<TextureFilterMode>(Graphics_Textures_Filtering, text,
                    SettingsEnumOrders.TextureFilter);
            Graphics_Textures_CompressionQuality =
                root.Q<DropdownField>("graphics-textures-compression-quality");
            Graphics_Textures_CompressionQuality_Choices =
                new LocalizedEnumDropdown<TextureCompressionQuality>(
                    Graphics_Textures_CompressionQuality, text,
                    SettingsEnumOrders.TextureCompressionQuality);

            Graphics_Audio_Render = root.Q<Toggle>("graphics-audio-render");
            Graphics_Audio_RenderEffects = root.Q<Toggle>("graphics-audio-render-effects");
            Graphics_Audio_ResyncJumpTime = root.Q<Slider>("graphics-audio-resync-jump-time");
            Graphics_Audio_SyncDeadZone = root.Q<Slider>("graphics-audio-sync-dead-zone");
            Graphics_Audio_PitchCorrection = root.Q<Slider>("graphics-audio-pitch-correction");
            Graphics_Audio_UseScrub = root.Q<Toggle>("graphics-audio-use-scrub");
            Graphics_Audio_ScrubTime = root.Q<FloatField>("graphics-audio-scrub-time");

            Graphics_Effects_Render = root.Q<Toggle>("graphics-effects-render");
            Graphics_Avatar_Render = root.Q<Toggle>("graphics-avatar-render");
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

            Interface_OpenMenuOnLose = root.Q<Toggle>("interface-open-menu-on-lose");
            Interface_MenuBackground = root.Q<DropdownField>("interface-menu-background");
            Interface_MenuBackground_Choices =
                new LocalizedEnumDropdown<MenuBackgroundKind>(Interface_MenuBackground, text);
            Interface_LevelsLayout = root.Q<DropdownField>("interface-levels-layout");
            Interface_LevelsLayout_Choices =
                new LocalizedEnumDropdown<LevelBrowserLayout>(Interface_LevelsLayout, text);
            Interface_ScreenOrientation = root.Q<DropdownField>("interface-screen-orientation");
            Interface_ScreenOrientation_Choices =
                new LocalizedEnumDropdown<ScreenOrientationLock>(Interface_ScreenOrientation, text);
            Interface_ShowGameProgress = root.Q<Toggle>("interface-show-game-progress");
            Interface_ShowGamePause = root.Q<Toggle>("interface-show-game-pause");
            Interface_ShowGameInterface = root.Q<Toggle>("interface-show-game-interface");
            Interface_HitboxRingOpacity = root.Q<Slider>("interface-hitbox-ring-opacity");
            Interface_AlertOnException = root.Q<Toggle>("interface-alert-on-exception");
            Interface_StatsActive = root.Q<Toggle>("interface-stats-active");
            Interface_StatsFrameObjects = root.Q<Toggle>("interface-stats-frame-objects");
            Interface_StatsLevelObjects = root.Q<Toggle>("interface-stats-level-objects");
            Interface_StatsMemory = root.Q<Toggle>("interface-stats-memory");
            Interface_StatsProfiling = root.Q<Toggle>("interface-stats-profiling");
            Interface_StatsAlignmentX = root.Q<FloatField>("interface-stats-alignment-x");
            Interface_StatsAlignmentY = root.Q<FloatField>("interface-stats-alignment-y");
            _statsAlignmentPresets = new AlignmentPresetGridWrapper(root, "interface-stats-preset");
            _statsAlignmentPresetsRoot = root.Q<VisualElement>("interface-stats-presets");

            GameEditor_Autosave = root.Q<Toggle>("game-editor-autosave");
            GameEditor_AutosaveRate = root.Q<FloatField>("game-editor-autosave-rate");
            GameEditor_MaxAutosaveFiles = root.Q<IntegerField>("game-editor-max-autosave-files");
            GameEditor_CameraMinSize = root.Q<FloatField>("game-editor-camera-min-size");
            GameEditor_CameraMaxSize = root.Q<FloatField>("game-editor-camera-max-size");
            GameEditor_MultiSelectRequiresHold = root.Q<Toggle>("game-editor-multi-select-requires-hold");
            GameEditor_RenderInframes = root.Q<Toggle>("game-editor-render-inframes");
            GameEditor_SyncTimelineExpansion =
                root.Q<Toggle>("game-editor-interface-sync-timeline-expansion");
            GameEditor_HierarchyExpansion =
                root.Q<DropdownField>("game-editor-interface-hierarchy-expansion");
            GameEditor_HierarchyExpansion_Choices =
                new LocalizedEnumDropdown<ExpansionMode>(GameEditor_HierarchyExpansion, text);
            GameEditor_TimelineExpansion =
                root.Q<DropdownField>("game-editor-interface-timeline-expansion");
            GameEditor_TimelineExpansion_Choices =
                new LocalizedEnumDropdown<ExpansionMode>(GameEditor_TimelineExpansion, text);
            GameEditor_ToolResetOnTabChange =
                root.Q<Toggle>("game-editor-timeline-tool-reset");
            GameEditor_ExpansionMask = new EnumMaskEditor<ObjectTypeMask>(
                root.Q<VisualElement>("game-editor-interface-expansion-mask"),
                () => _gameData.Settings.GameEditor.Interface.ExpansionMask,
                GameEditor_ExpansionMask_Changed, ExpansionMaskLabel, binaryReadout: true);
            GameEditor_PreviewColliderOnSelect = root.Q<Toggle>("game-editor-preview-collider-on-select");
            GameEditor_PickInvisibleAABB = root.Q<Toggle>("game-editor-pick-invisible-aabb");
            GameEditor_GridActiveDefault = root.Q<Toggle>("game-editor-grid-active-default");
            GameEditor_EffectsActiveDefault = root.Q<Toggle>("game-editor-effects-active-default");
            GameEditor_GridSize = root.Q<FloatField>("game-editor-grid-size");
            GameEditor_GridOpacity = root.Q<Slider>("game-editor-grid-opacity");
            GameEditor_TimeFormat = root.Q<DropdownField>("game-editor-timeline-time-format");
            GameEditor_TimeFormat_Choices =
                new LocalizedEnumDropdown<TimelineTimeFormat>(GameEditor_TimeFormat, text);
            GameEditor_LevelSerializeMode = root.Q<DropdownField>("game-editor-level-serialize-mode");
            GameEditor_ResourcesSerializeMode = root.Q<DropdownField>("game-editor-resources-serialize-mode");
            GameEditor_PublishLanguage = root.Q<DropdownField>("game-editor-publish-language");
            GameEditor_PublishLanguage_Choices =
                new LocalizedEnumDropdown<PublishLanguage>(GameEditor_PublishLanguage, text);

            GameEditor_Savings_HistoryLength = root.Q<IntegerField>("game-editor-history-length");
            GameEditor_Savings_HistoryObjects = root.Q<IntegerField>("game-editor-history-objects");
            GameEditor_Camera_Invert = root.Q<Toggle>("game-editor-camera-invert");
            GameEditor_Camera_SensitivityX = root.Q<FloatField>("game-editor-camera-sensitivity-x");
            GameEditor_Camera_SensitivityY = root.Q<FloatField>("game-editor-camera-sensitivity-y");
            GameEditor_Camera_WheelMultiplier = root.Q<FloatField>("game-editor-camera-wheel-multiplier");
            GameEditor_Camera_ZoomToMouse = root.Q<Toggle>("game-editor-camera-zoom-to-mouse");
            GameEditor_Player_ActiveDefault = root.Q<Toggle>("game-editor-player-active-default");
            GameEditor_Player_ResetGizmos = root.Q<Toggle>("game-editor-player-reset-gizmos");
            GameEditor_Player_BotControl = root.Q<Toggle>("game-editor-player-bot");
            GameEditor_Player_BotDebug = root.Q<Toggle>("game-editor-player-bot-debug");
            GameEditor_Player_BotDebugGrid = root.Q<Toggle>("game-editor-player-bot-debug-grid");
            GameEditor_Player_BotDebugTarget = root.Q<Toggle>("game-editor-player-bot-debug-target");
            GameEditor_Player_BotDebugReach = root.Q<Toggle>("game-editor-player-bot-debug-reach");
            GameEditor_Selection_LongPressDelay = root.Q<FloatField>("game-editor-selection-long-press-delay");
            GameEditor_Selection_LongPressThreshold = root.Q<FloatField>("game-editor-selection-long-press-threshold");
            GameEditor_Selection_ColliderOpacity = root.Q<Slider>("game-editor-selection-collider-opacity");
            GameEditor_Selection_ColliderOpacityView = root.Q<Slider>("game-editor-selection-collider-opacity-view");
            GameEditor_Gizmos_Scale = root.Q<FloatField>("game-editor-gizmos-scale");
            GameEditor_Creation_ShapeSizeX = root.Q<FloatField>("game-editor-create-shape-size-x");
            GameEditor_Creation_ShapeSizeY = root.Q<FloatField>("game-editor-create-shape-size-y");
            GameEditor_Creation_TextSizeX = root.Q<FloatField>("game-editor-create-text-size-x");
            GameEditor_Creation_TextSizeY = root.Q<FloatField>("game-editor-create-text-size-y");
            GameEditor_Timeline_SnapThreshold = root.Q<FloatField>("game-editor-timeline-snap-threshold");
            GameEditor_Timeline_EdgeHandle = root.Q<FloatField>("game-editor-timeline-edge-handle");
            GameEditor_Timeline_LoopGlobal = root.Q<Toggle>("game-editor-timeline-loop-global");
            GameEditor_Timeline_LoopLocal = root.Q<Toggle>("game-editor-timeline-loop-local");
            GameEditor_Interface_DirtyFieldDelay = root.Q<FloatField>("game-editor-interface-dirty-field-delay");
            GameEditor_Interface_LogClamps = root.Q<Toggle>("game-editor-interface-log-clamps");
            GameEditor_Interface_LogRules = root.Q<Toggle>("game-editor-interface-log-rules");
            GameEditor_Interface_LinkCollider = root.Q<Toggle>("game-editor-interface-link-collider");
            GameEditor_Interface_AutoOpenPanel = root.Q<Toggle>("game-editor-interface-auto-open-panel");

            GameEditor_Interface_RotationUnit = root.Q<DropdownField>("game-editor-interface-rotation-unit");
            GameEditor_Interface_RotationUnit_Choices =
                new LocalizedEnumDropdown<AngleDisplayUnit>(GameEditor_Interface_RotationUnit, text);
            GameEditor_Interface_LevelsLayout = root.Q<DropdownField>("game-editor-interface-levels-layout");
            GameEditor_Interface_LevelsLayout_Choices =
                new LocalizedEnumDropdown<LevelBrowserLayout>(GameEditor_Interface_LevelsLayout, text);
        }

        public void Register()
        {
            General_ShowAllFoundContent.SubscribeCallbackValue(General_ShowAllFoundContent_Changed)
                .AddTo(_disposables);
            General_ResourceParallelLoadCount.SubscribeCallbackValue(General_ResourceParallelLoadCount_Changed)
                .AddTo(_disposables);
            General_ResourceWebTimeout.SubscribeCallbackValue(General_ResourceWebTimeout_Changed).AddTo(_disposables);
            General_Language.SubscribeCallbackValue(General_Language_Changed).AddTo(_disposables);
            if (_text != null)
                _text.LanguageChanged.Subscribe(_ => RefreshLocalizedChoices()).AddTo(_disposables);

            Audio_Volume.SubscribeCallbackValue(Audio_Volume_Changed).AddTo(_disposables);
            Audio_Game.SubscribeCallbackValue(Audio_Game_Changed).AddTo(_disposables);
            Audio_UI.SubscribeCallbackValue(Audio_UI_Changed).AddTo(_disposables);
            Audio_EditorUI.SubscribeCallbackValue(Audio_EditorUI_Changed).AddTo(_disposables);
            Audio_EditorGame.SubscribeCallbackValue(Audio_EditorGame_Changed).AddTo(_disposables);

            Graphics_FramerateTarget_Choices.Register().AddTo(_disposables);
            Graphics_AntiAliasing_Type_Choices.Register().AddTo(_disposables);

            Graphics_FramerateTarget.SubscribeCallbackValue(Graphics_FramerateTarget_Changed, Graphics_FramerateTarget)
                .AddTo(_disposables);
            Graphics_FixedFramerate.SubscribeCallbackValue(Graphics_FixedFramerate_Changed).AddTo(_disposables);
            Graphics_WindowMode_Choices.Register().AddTo(_disposables);
            Graphics_WindowMode_Choices.Value
                .Subscribe(Graphics_WindowMode_Changed).AddTo(_disposables);
            Graphics_Resolution.SubscribeCallbackValue(Graphics_Resolution_Changed).AddTo(_disposables);
            Graphics_RenderScale.SubscribeCallbackValue(Graphics_RenderScale_Changed).AddTo(_disposables);
            Graphics_VSync_Choices.Register().AddTo(_disposables);
            Graphics_VSync_Choices.Value.Subscribe(Graphics_VSync_Changed).AddTo(_disposables);

            Graphics_AntiAliasing_Type
                .SubscribeCallbackValue(Graphics_AntiAliasing_Type_Changed, Graphics_AntiAliasing_Type)
                .AddTo(_disposables);
            Graphics_AntiAliasing_Msaa
                .SubscribeCallbackValue(Graphics_AntiAliasing_Msaa_Changed, Graphics_AntiAliasing_Msaa)
                .AddTo(_disposables);
            Graphics_AntiAliasing_Hdr.SubscribeCallbackValue(Graphics_AntiAliasing_Hdr_Changed).AddTo(_disposables);

            Graphics_CollidersMode_Active
                .SubscribeCallbackValue(Graphics_CollidersMode_Active_Changed).AddTo(_disposables);
            Graphics_CollidersMode_UseAlpha
                .SubscribeCallbackValue(Graphics_CollidersMode_UseAlpha_Changed).AddTo(_disposables);
            // Committed, not ColorChanged: a drag across a wheel is one write, not sixty.
            Graphics_CollidersMode_Color.ColorCommitted
                .Subscribe(Graphics_CollidersMode_Color_Committed).AddTo(_disposables);
            Graphics_CollidersMode_Background.ColorCommitted
                .Subscribe(Graphics_CollidersMode_Background_Committed).AddTo(_disposables);
            Graphics_Textures_Compression_Choices.Register().AddTo(_disposables);
            Graphics_Textures_SizeLimit_Choices.Register().AddTo(_disposables);
            Graphics_Textures_Mipmaps_Choices.Register().AddTo(_disposables);
            Graphics_Textures_Filtering_Choices.Register().AddTo(_disposables);
            Graphics_Textures_CompressionQuality_Choices.Register().AddTo(_disposables);

            Graphics_Textures_Compression_Choices.Value
                .Subscribe(Graphics_Textures_Compression_Changed).AddTo(_disposables);
            Graphics_Textures_SizeLimit_Choices.Value
                .Subscribe(Graphics_Textures_SizeLimit_Changed).AddTo(_disposables);
            Graphics_Textures_Mipmaps_Choices.Value
                .Subscribe(Graphics_Textures_Mipmaps_Changed).AddTo(_disposables);
            Graphics_Textures_Filtering_Choices.Value
                .Subscribe(Graphics_Textures_Filtering_Changed).AddTo(_disposables);
            Graphics_Textures_CompressionQuality_Choices.Value
                .Subscribe(Graphics_Textures_CompressionQuality_Changed).AddTo(_disposables);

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
            Graphics_Avatar_Render.SubscribeCallbackValue(Graphics_Avatar_Render_Changed).AddTo(_disposables);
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

            Interface_OpenMenuOnLose.SubscribeCallbackValue(Interface_OpenMenuOnLose_Changed).AddTo(_disposables);
            Interface_MenuBackground_Choices.Register().AddTo(_disposables);
            Interface_MenuBackground_Choices.Value
                .Subscribe(Interface_MenuBackground_Changed).AddTo(_disposables);
            Interface_LevelsLayout_Choices.Register().AddTo(_disposables);
            Interface_LevelsLayout_Choices.Value
                .Subscribe(Interface_LevelsLayout_Changed).AddTo(_disposables);
            Interface_ScreenOrientation_Choices.Register().AddTo(_disposables);
            Interface_ScreenOrientation_Choices.Value
                .Subscribe(Interface_ScreenOrientation_Changed).AddTo(_disposables);
            Interface_ShowGameProgress
                .SubscribeCallbackValue(Interface_ShowGameProgress_Changed).AddTo(_disposables);
            Interface_ShowGamePause
                .SubscribeCallbackValue(Interface_ShowGamePause_Changed).AddTo(_disposables);
            Interface_HitboxRingOpacity
                .SubscribeCallbackValue(Interface_HitboxRingOpacity_Changed).AddTo(_disposables);
            Interface_ShowGameInterface
                .SubscribeCallbackValue(Interface_ShowGameInterface_Changed).AddTo(_disposables);
            Interface_AlertOnException
                .SubscribeCallbackValue(Interface_AlertOnException_Changed).AddTo(_disposables);
            Interface_StatsActive.SubscribeCallbackValue(Interface_StatsActive_Changed).AddTo(_disposables);
            Interface_StatsFrameObjects
                .SubscribeCallbackValue(Interface_StatsFrameObjects_Changed).AddTo(_disposables);
            Interface_StatsLevelObjects
                .SubscribeCallbackValue(Interface_StatsLevelObjects_Changed).AddTo(_disposables);
            Interface_StatsMemory
                .SubscribeCallbackValue(Interface_StatsMemory_Changed).AddTo(_disposables);
            Interface_StatsProfiling
                .SubscribeCallbackValue(Interface_StatsProfiling_Changed).AddTo(_disposables);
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
            GameEditor_SyncTimelineExpansion
                .SubscribeCallbackValue(GameEditor_SyncTimelineExpansion_Changed).AddTo(_disposables);
            GameEditor_HierarchyExpansion_Choices.Register().AddTo(_disposables);
            GameEditor_HierarchyExpansion_Choices.Value
                .Subscribe(GameEditor_HierarchyExpansion_Changed).AddTo(_disposables);
            GameEditor_TimelineExpansion_Choices.Register().AddTo(_disposables);
            GameEditor_TimelineExpansion_Choices.Value
                .Subscribe(GameEditor_TimelineExpansion_Changed).AddTo(_disposables);
            GameEditor_ToolResetOnTabChange
                .SubscribeCallbackValue(GameEditor_ToolResetOnTabChange_Changed).AddTo(_disposables);
            GameEditor_PreviewColliderOnSelect.SubscribeCallbackValue(GameEditor_PreviewColliderOnSelect_Changed)
                .AddTo(_disposables);
            GameEditor_PickInvisibleAABB.SubscribeCallbackValue(GameEditor_PickInvisibleAABB_Changed)
                .AddTo(_disposables);
            GameEditor_GridActiveDefault.SubscribeCallbackValue(GameEditor_GridActiveDefault_Changed)
                .AddTo(_disposables);
            GameEditor_EffectsActiveDefault.SubscribeCallbackValue(GameEditor_EffectsActiveDefault_Changed)
                .AddTo(_disposables);
            GameEditor_GridSize.SubscribeCallbackValue(GameEditor_GridSize_Changed).AddTo(_disposables);
            GameEditor_GridOpacity.SubscribeCallbackValue(GameEditor_GridOpacity_Changed).AddTo(_disposables);
            GameEditor_TimeFormat_Choices.Register().AddTo(_disposables);
            GameEditor_TimeFormat_Choices.Value
                .Subscribe(GameEditor_TimeFormat_Changed).AddTo(_disposables);
            GameEditor_LevelSerializeMode
                .SubscribeCallbackValue(GameEditor_LevelSerializeMode_Changed, GameEditor_LevelSerializeMode)
                .AddTo(_disposables);
            GameEditor_ResourcesSerializeMode
                .SubscribeCallbackValue(GameEditor_ResourcesSerializeMode_Changed, GameEditor_ResourcesSerializeMode)
                .AddTo(_disposables);
            GameEditor_PublishLanguage_Choices.Register().AddTo(_disposables);
            GameEditor_PublishLanguage_Choices.Value
                .Subscribe(GameEditor_PublishLanguage_Changed).AddTo(_disposables);

            GameEditor_Savings_HistoryLength.SubscribeCallbackValue(GameEditor_Savings_HistoryLength_Changed)
                .AddTo(_disposables);
            GameEditor_Savings_HistoryObjects.SubscribeCallbackValue(GameEditor_Savings_HistoryObjects_Changed)
                .AddTo(_disposables);
            GameEditor_Camera_Invert.SubscribeCallbackValue(GameEditor_Camera_Invert_Changed).AddTo(_disposables);
            GameEditor_Camera_SensitivityX.SubscribeCallbackValue(GameEditor_Camera_SensitivityX_Changed)
                .AddTo(_disposables);
            GameEditor_Camera_SensitivityY.SubscribeCallbackValue(GameEditor_Camera_SensitivityY_Changed)
                .AddTo(_disposables);
            GameEditor_Camera_WheelMultiplier.SubscribeCallbackValue(GameEditor_Camera_WheelMultiplier_Changed)
                .AddTo(_disposables);
            GameEditor_Camera_ZoomToMouse.SubscribeCallbackValue(GameEditor_Camera_ZoomToMouse_Changed)
                .AddTo(_disposables);
            GameEditor_Player_ActiveDefault.SubscribeCallbackValue(GameEditor_Player_ActiveDefault_Changed)
                .AddTo(_disposables);
            GameEditor_Player_ResetGizmos.SubscribeCallbackValue(GameEditor_Player_ResetGizmos_Changed)
                .AddTo(_disposables);
            GameEditor_Player_BotControl.SubscribeCallbackValue(GameEditor_Player_BotControl_Changed)
                .AddTo(_disposables);
            GameEditor_Player_BotDebug.SubscribeCallbackValue(GameEditor_Player_BotDebug_Changed).AddTo(_disposables);
            GameEditor_Player_BotDebugGrid.SubscribeCallbackValue(GameEditor_Player_BotDebugGrid_Changed)
                .AddTo(_disposables);
            GameEditor_Player_BotDebugTarget.SubscribeCallbackValue(GameEditor_Player_BotDebugTarget_Changed)
                .AddTo(_disposables);
            GameEditor_Player_BotDebugReach.SubscribeCallbackValue(GameEditor_Player_BotDebugReach_Changed)
                .AddTo(_disposables);
            GameEditor_Selection_LongPressDelay.SubscribeCallbackValue(GameEditor_Selection_LongPressDelay_Changed)
                .AddTo(_disposables);
            GameEditor_Selection_LongPressThreshold
                .SubscribeCallbackValue(GameEditor_Selection_LongPressThreshold_Changed).AddTo(_disposables);
            GameEditor_Selection_ColliderOpacity.SubscribeCallbackValue(GameEditor_Selection_ColliderOpacity_Changed)
                .AddTo(_disposables);
            GameEditor_Selection_ColliderOpacityView
                .SubscribeCallbackValue(GameEditor_Selection_ColliderOpacityView_Changed).AddTo(_disposables);
            GameEditor_Gizmos_Scale.SubscribeCallbackValue(GameEditor_Gizmos_Scale_Changed).AddTo(_disposables);
            GameEditor_Creation_ShapeSizeX.SubscribeCallbackValue(GameEditor_Creation_ShapeSizeX_Changed)
                .AddTo(_disposables);
            GameEditor_Creation_ShapeSizeY.SubscribeCallbackValue(GameEditor_Creation_ShapeSizeY_Changed)
                .AddTo(_disposables);
            GameEditor_Creation_TextSizeX.SubscribeCallbackValue(GameEditor_Creation_TextSizeX_Changed)
                .AddTo(_disposables);
            GameEditor_Creation_TextSizeY.SubscribeCallbackValue(GameEditor_Creation_TextSizeY_Changed)
                .AddTo(_disposables);
            GameEditor_Timeline_SnapThreshold.SubscribeCallbackValue(GameEditor_Timeline_SnapThreshold_Changed)
                .AddTo(_disposables);
            GameEditor_Timeline_EdgeHandle.SubscribeCallbackValue(GameEditor_Timeline_EdgeHandle_Changed)
                .AddTo(_disposables);
            GameEditor_Timeline_LoopGlobal.SubscribeCallbackValue(GameEditor_Timeline_LoopGlobal_Changed)
                .AddTo(_disposables);
            GameEditor_Timeline_LoopLocal.SubscribeCallbackValue(GameEditor_Timeline_LoopLocal_Changed)
                .AddTo(_disposables);
            GameEditor_Interface_DirtyFieldDelay.SubscribeCallbackValue(GameEditor_Interface_DirtyFieldDelay_Changed)
                .AddTo(_disposables);
            GameEditor_Interface_LogClamps.SubscribeCallbackValue(GameEditor_Interface_LogClamps_Changed)
                .AddTo(_disposables);
            GameEditor_Interface_LogRules.SubscribeCallbackValue(GameEditor_Interface_LogRules_Changed)
                .AddTo(_disposables);
            GameEditor_Interface_LinkCollider.SubscribeCallbackValue(GameEditor_Interface_LinkCollider_Changed)
                .AddTo(_disposables);

            GameEditor_Interface_RotationUnit_Choices.Register().AddTo(_disposables);
            GameEditor_Interface_RotationUnit_Choices.Value
                .Subscribe(GameEditor_Interface_RotationUnit_Changed).AddTo(_disposables);
            GameEditor_Interface_LevelsLayout_Choices.Register().AddTo(_disposables);
            GameEditor_Interface_LevelsLayout_Choices.Value
                .Subscribe(GameEditor_Interface_LevelsLayout_Changed).AddTo(_disposables);
        }

        public void Unregister()
        {
            _disposables.Clear();
        }

        // Empty code <-> "System": stored empty means "follow the device", and showing a blank
        // dropdown row for it would read as a broken setting rather than as a choice.
        // A row is a CAPTION ("Русский (ru)", see LanguageLabels) and the code behind it lives in
        // _languageCodes at the same index - a caption is prose, and parsing it back is what would
        // break the day a runtime names a culture differently.
        private List<string> BuildLanguageChoices()
        {
            _languageCodes.Clear();
            _languageCodes.Add(string.Empty);

            var languages = _text?.AvailableLanguages;
            if (languages != null)
                foreach (var code in languages)
                    if (!string.IsNullOrEmpty(code))
                        _languageCodes.Add(code);

            var choices = new List<string>(_languageCodes.Count);
            foreach (var code in _languageCodes)
                choices.Add(string.IsNullOrEmpty(code) ? _systemLanguageChoice : LanguageLabels.Of(code));
            return choices;
        }

        // A stored code the build does not ship still shows as itself rather than as a blank row.
        private string ChoiceOfCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return _systemLanguageChoice;

            var index = _languageCodes.IndexOf(code);
            return index >= 0 && index < General_Language.choices.Count
                ? General_Language.choices[index]
                : code;
        }

        // Matched against BOTH spellings of "System" on purpose: the row carries the localized one,
        // while a settings file or a test written before this was translated carries the literal.
        private string CodeOfChoice(string choice)
        {
            if (choice == _systemLanguageChoice || choice == SystemLanguageChoice) return string.Empty;

            var index = General_Language.choices.IndexOf(choice);
            return index >= 0 && index < _languageCodes.Count ? _languageCodes[index] : choice;
        }

        private string ResolveSystemChoice()
            => _text == null
                ? SystemLanguageChoice
                : LanguageLabels.System(_text.GetOr(SystemLanguageKey, SystemLanguageChoice), _text.CurrentLanguage);

        // The language dropdown is the one control that re-labels ITSELF: picking Russian in it is
        // what makes its own first row read «Системный». The list is rebuilt rather than repainted
        // because a DropdownField's value IS one of its choices - writing the row without rewriting
        // the list would leave a value the list does not contain.
        private void RefreshLocalizedChoices()
        {
            if (_text == null) return;

            _systemLanguageChoice = ResolveSystemChoice();

            var code = _gameData.Settings.General.Language;
            General_Language.choices = BuildLanguageChoices();
            General_Language.SetValueWithoutNotify(ChoiceOfCode(code));

            Graphics_Resolution_Choices.SetNativeChoice(
                _text.GetOr(NativeResolutionKey, ResolutionDropdown.NativeChoice));
        }

        public void Dispose()
        {
            Unregister();
            GameEditor_ExpansionMask.Dispose();
            _statsAlignmentPresets.Dispose();
            Interface_MenuBackground_Choices.Dispose();
            Interface_LevelsLayout_Choices.Dispose();
            GameEditor_Interface_LevelsLayout_Choices.Dispose();
            Interface_ScreenOrientation_Choices.Dispose();
            Graphics_WindowMode_Choices.Dispose();
            Graphics_VSync_Choices.Dispose();
            GameEditor_TimeFormat_Choices.Dispose();
            GameEditor_PublishLanguage_Choices.Dispose();
            GameEditor_HierarchyExpansion_Choices.Dispose();
            GameEditor_TimelineExpansion_Choices.Dispose();
            Graphics_CollidersMode_Color.Dispose();
            Graphics_CollidersMode_Background.Dispose();
            Graphics_Textures_Compression_Choices.Dispose();
            Graphics_Textures_SizeLimit_Choices.Dispose();
            Graphics_Textures_Mipmaps_Choices.Dispose();
            Graphics_Textures_Filtering_Choices.Dispose();
            Graphics_Textures_CompressionQuality_Choices.Dispose();
        }

        private void General_ShowAllFoundContent_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.General.ShowAllFoundContent = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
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
        // THE "IT CHANGES ON LOADING" BUG IS FIXED, and this note is what is left of it. Filling a
        // control writes its value, a registered callback reads that as the player having chosen it,
        // and the model got the widget's own default written over it. Two things closed it and both
        // have to stay: SettingsView calls Push() BEFORE Register(), so the first fill notifies
        // nobody, and every enum row goes through LocalizedEnumDropdown, whose push writes the text
        // with SetValueWithoutNotify and whose value is read back by INDEX rather than by text.
        //
        // Re-opening the screen pushes again, this time with callbacks live - which is harmless
        // rather than fixed by luck: UI Toolkit skips the event when the value did not move, and on
        // the one path where it did move (something changed the model behind the screen) the
        // callback writes back exactly what it just read.

        private void Interface_OpenMenuOnLose_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.OpenMenuOnLose = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_ShowGameProgress_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.ShowGameProgress = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_HitboxRingOpacity_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Interface.HitboxRingOpacity = math.saturate(e.newValue);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_ShowGamePause_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.ShowGamePause = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_ShowGameInterface_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.ShowGameInterface = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_AlertOnException_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.AlertOnException = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_MenuBackground_Changed(MenuBackgroundKind value)
        {
            _gameData.Settings.Interface.MenuBackground = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_LevelsLayout_Changed(LevelBrowserLayout value)
        {
            _gameData.Settings.Interface.LevelsLayout = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // Written even on a platform that ignores it: the control is DISABLED there rather than
        // hidden, so this handler cannot fire, and the stored value stays whatever the same
        // settings file was given on a phone.
        // Shows a value the MODEL DOES NOT HOLD, which is why it is a method of its own rather than
        // part of Push: on a platform that cannot be told which way to be held, the row reports the
        // window's measured shape instead of the stored setting, and the stored setting must survive
        // being displaced - it is what the same settings file will mean on a phone.
        /// <summary> Displays an orientation without writing it. </summary>
        public void ShowScreenOrientation(ScreenOrientationLock value)
            => Interface_ScreenOrientation_Choices.SetValueWithoutNotify(value);

        private void Interface_ScreenOrientation_Changed(ScreenOrientationLock value)
        {
            _gameData.Settings.Interface.ScreenOrientation = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_WindowMode_Changed(WindowMode value)
        {
            _gameData.Settings.Graphics.Display.WindowMode = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Resolution_Changed(ChangeEvent<string> e)
        {
            var display = _gameData.Settings.Graphics.Display;
            if (!Graphics_Resolution_Choices.TryResolve(e.newValue, out var width, out var height))
            {
                width = DisplayGraphicsSettings.NativeResolution;
                height = DisplayGraphicsSettings.NativeResolution;
            }

            display.ResolutionWidth = width;
            display.ResolutionHeight = height;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_RenderScale_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Graphics.Display.RenderScale = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // VSync outranks the framerate policy above it - Unity ignores targetFrameRate whenever
        // vSyncCount is non-zero - so SettingsView greys those two rows out while this is not Off.
        private void Graphics_VSync_Changed(VSyncMode value)
        {
            _gameData.Settings.Graphics.Display.VSync = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_StatsActive_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.StatsActive = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_StatsFrameObjects_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.StatsFrameObjects = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_StatsLevelObjects_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.StatsLevelObjects = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_StatsMemory_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.StatsMemory = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Interface_StatsProfiling_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Interface.StatsProfiling = e.newValue;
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
            PushAudioReadouts();
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Audio_Game_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Audio.Game = e.newValue;
            PushAudioReadouts();
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Audio_UI_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Audio.UI = e.newValue;
            PushAudioReadouts();
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Audio_EditorUI_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Audio.EditorUI = e.newValue;
            PushAudioReadouts();
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Audio_EditorGame_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.Audio.EditorGame = e.newValue;
            PushAudioReadouts();
            _onAnyChanged.OnNext(Unit.Default);
        }

        // A ROW THAT CANNOT DO ANYTHING GOES DEAD, and the indent under its parent (SettingsStyle.uss'
        // `.settings-child`) is the same statement made in layout: `Fixed Framerate` is a number the
        // engine never reads unless the target above it says Fixed, the twelve post-processing
        // effects are not consulted while post-processing is off, and a bot's debug draws describe a
        // bot that is not steering. Offering them anyway is how a player concludes a setting is
        // broken.
        //
        // READ FROM THE MODEL, not from the controls, and re-evaluated WHOLE on every change rather
        // than per row: a reset writes the whole model at once and half of these controls are pushed
        // with SetValueWithoutNotify, so a gate hanging off its parent's own callback would miss
        // exactly the paths that move several of them. It is called from Push() and from every
        // change (SettingsView), which is the same discipline PushFramerateEnabled already keeps.
        //
        // What is NOT here: the framerate rows under vsync, and the orientation/display rows on the
        // wrong platform. Both are gated on something outside UserSettings - an engine rule and the
        // device - and both live in SettingsView with the reasoning that goes with them.
        public void PushEnabled()
        {
            var graphics = _gameData.Settings.Graphics;

            Graphics_AntiAliasing_Msaa.SetEnabled(graphics.AntiAliasing.Type == AntiAliasingType.Msaa);

            // Auto is left LIVE: it resolves per platform, and a desktop resolving it to "no
            // compression" is not the player having chosen that here.
            Graphics_Textures_CompressionQuality.SetEnabled(
                graphics.Textures.Compression != TextureCompressionMode.Off);

            var audio = graphics.Audio.Render;
            Graphics_Audio_RenderEffects.SetEnabled(audio);
            Graphics_Audio_ResyncJumpTime.SetEnabled(audio);
            Graphics_Audio_SyncDeadZone.SetEnabled(audio);
            Graphics_Audio_PitchCorrection.SetEnabled(audio);
            Graphics_Audio_UseScrub.SetEnabled(audio);
            Graphics_Audio_ScrubTime.SetEnabled(audio && graphics.Audio.UseScrub);

            var effects = graphics.Effects.Render;
            Graphics_Effects_FramerateTarget.SetEnabled(effects);
            Graphics_Effects_FixedFramerate.SetEnabled(
                effects && graphics.Effects.FpsTarget == FramerateTarget.Fixed);
            Graphics_Effects_MaxScrubTime.SetEnabled(effects);
            Graphics_Effects_ReplayStepBudget.SetEnabled(effects);
            Graphics_Effects_FrameStepBudget.SetEnabled(effects);

            var post = graphics.PostProcessing.Render;
            Graphics_PostProcessing_RenderBloom.SetEnabled(post);
            Graphics_PostProcessing_RenderChroma.SetEnabled(post);
            Graphics_PostProcessing_RenderVignette.SetEnabled(post);
            Graphics_PostProcessing_RenderLens.SetEnabled(post);
            Graphics_PostProcessing_RenderGrain.SetEnabled(post);
            Graphics_PostProcessing_RenderMotionBlur.SetEnabled(post);
            Graphics_PostProcessing_RenderColorCurves.SetEnabled(post);
            Graphics_PostProcessing_RenderLiftGammaGain.SetEnabled(post);
            Graphics_PostProcessing_RenderShadowsMidtonesHighlights.SetEnabled(post);
            Graphics_PostProcessing_RenderWhiteBalance.SetEnabled(post);
            Graphics_PostProcessing_RenderAnalogGlitch.SetEnabled(post);
            Graphics_PostProcessing_RenderDigitalGlitch.SetEnabled(post);

            var stats = _gameData.Settings.Interface.StatsActive;
            Interface_StatsFrameObjects.SetEnabled(stats);
            Interface_StatsLevelObjects.SetEnabled(stats);
            Interface_StatsMemory.SetEnabled(stats);

            // Disabled outright where nothing could fill it: `Profile.Available` is a const, so in a
            // release build this row is visible but dead rather than lying about a block that cannot
            // appear. Everywhere else it follows the overlay's own switch like its neighbours.
            Interface_StatsProfiling.SetEnabled(stats && Profile.Available);
            Interface_StatsAlignmentX.SetEnabled(stats);
            Interface_StatsAlignmentY.SetEnabled(stats);
            _statsAlignmentPresetsRoot?.SetEnabled(stats);

            var editor = _gameData.Settings.GameEditor;

            GameEditor_AutosaveRate.SetEnabled(editor.Savings.Autosave);
            GameEditor_MaxAutosaveFiles.SetEnabled(editor.Savings.Autosave);

            var bot = editor.Player.BotControl;
            GameEditor_Player_BotDebug.SetEnabled(bot);
            GameEditor_Player_BotDebugGrid.SetEnabled(bot && editor.Player.BotDebug);
            GameEditor_Player_BotDebugTarget.SetEnabled(bot && editor.Player.BotDebug);
            GameEditor_Player_BotDebugReach.SetEnabled(bot && editor.Player.BotDebug);

            GameEditor_GridSize.SetEnabled(editor.Grid.ActiveDefault);
            GameEditor_GridOpacity.SetEnabled(editor.Grid.ActiveDefault);

            // Only the SELECTION fill follows this toggle. The other opacity is the viewport's own
            // collider-view button, which is a different switch and not on this screen at all.
            GameEditor_Selection_ColliderOpacity.SetEnabled(editor.Selection.PreviewColliderOnSelect);
        }

        // All three at once from the SLIDERS rather than one from the event that fired: a reset or a
        // settings file loaded under the open screen moves every one of them and raises no event at
        // all, so a readout following its own callback would go stale exactly there. Reading the
        // slider rather than the model is what keeps it honest while a drag is in flight.
        private void PushAudioReadouts()
        {
            Audio_Volume_Value.text = Audio_Volume.value.ToString("0.00", CultureInfo.InvariantCulture);
            Audio_Game_Value.text = Audio_Game.value.ToString("0.00", CultureInfo.InvariantCulture);
            Audio_UI_Value.text = Audio_UI.value.ToString("0.00", CultureInfo.InvariantCulture);
            Audio_EditorUI_Value.text =
                Audio_EditorUI.value.ToString("0.00", CultureInfo.InvariantCulture);
            Audio_EditorGame_Value.text =
                Audio_EditorGame.value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private void Graphics_FramerateTarget_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.Graphics.FpsTarget = (FramerateTarget)field.index;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_FixedFramerate_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.Graphics.FpsFixed = e.newValue;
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
            _gameData.Settings.Graphics.AntiAliasing.MSAA = AntiAliasingModeUtils.MsaaFromIndex(field.index);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_AntiAliasing_Hdr_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.AntiAliasing.HDR = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // These five are read when a level's resources LOAD, so nothing applies them here the way
        // AntiAliasingApplier applies its own - the next level (or the next Reimport in the editor)
        // is when they take effect. That is stated in each field's tooltip rather than enforced by
        // reloading every open texture behind the player's back.

        private void Graphics_CollidersMode_Active_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.CollidersMode.Active = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_CollidersMode_UseAlpha_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.CollidersMode.UseAlpha = e.newValue;
            Graphics_CollidersMode_Color.SetAlphaLocked(!e.newValue);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_CollidersMode_Color_Committed(UnityEngine.Color c)
        {
            WriteCollidersModeColor(c);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_CollidersMode_Background_Committed(UnityEngine.Color c)
        {
            WriteCollidersModeBackground(c);
            _onAnyChanged.OnNext(Unit.Default);
        }

        /// <summary> Into the EXISTING instance, and the alpha only while it is used: locked, the wheel
        /// reads alpha 1, and writing that back would lose the alpha the player turns back on. </summary>
        private void WriteCollidersModeColor(UnityEngine.Color c)
        {
            var mode = _gameData.Settings.Graphics.CollidersMode;
            mode.Color.R = c.r;
            mode.Color.G = c.g;
            mode.Color.B = c.b;
            if (mode.UseAlpha) mode.Color.A = c.a;
        }

        private void WriteCollidersModeBackground(UnityEngine.Color c)
        {
            var background = _gameData.Settings.Graphics.CollidersMode.Background;
            background.R = c.r;
            background.G = c.g;
            background.B = c.b;
        }

        private void Graphics_Textures_Compression_Changed(TextureCompressionMode value)
        {
            _gameData.Settings.Graphics.Textures.Compression = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Textures_SizeLimit_Changed(TextureSizeLimit value)
        {
            _gameData.Settings.Graphics.Textures.SizeLimit = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Textures_Mipmaps_Changed(TextureMipmapMode value)
        {
            _gameData.Settings.Graphics.Textures.Mipmaps = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Textures_Filtering_Changed(TextureFilterMode value)
        {
            _gameData.Settings.Graphics.Textures.Filtering = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Textures_CompressionQuality_Changed(TextureCompressionQuality value)
        {
            _gameData.Settings.Graphics.Textures.CompressionQuality = value;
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

        private void Graphics_Avatar_Render_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.Graphics.Avatar.Render = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Effects_FramerateTarget_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.Graphics.Effects.FpsTarget = (FramerateTarget)field.index;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void Graphics_Effects_FixedFramerate_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.Graphics.Effects.FpsFixed = e.newValue;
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
            _gameData.Settings.GameEditor.Savings.Autosave = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_AutosaveRate_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Savings.AutosaveRate = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_MaxAutosaveFiles_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.GameEditor.Savings.MaxAutosaveFiles = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_CameraMinSize_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Camera.MinSize = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_CameraMaxSize_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Camera.MaxSize = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_MultiSelectRequiresHold_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Selection.MultiRequiresHold = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_RenderInframes_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Interface.RenderInframes = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_SyncTimelineExpansion_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Interface.SyncTimelineExpansion = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_ExpansionMask_Changed(ObjectTypeMask value)
        {
            _gameData.Settings.GameEditor.Interface.ExpansionMask = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_HierarchyExpansion_Changed(ExpansionMode value)
        {
            _gameData.Settings.GameEditor.Interface.HierarchyExpansion = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_TimelineExpansion_Changed(ExpansionMode value)
        {
            _gameData.Settings.GameEditor.Interface.TimelineExpansion = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_ToolResetOnTabChange_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Timeline.ToolResetOnTabChange = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // enum_object-type-mask_<member>, the derived key every localized dropdown here reads its
        // choices through. The fallback is the member spelled out, which is what a key with no entry
        // yet shows rather than an empty toggle.
        private string ExpansionMaskLabel(ObjectTypeMask value)
            => _text == null
                ? MaskBits.Humanize(value.ToString())
                : _text.GetOr(EnumKeys.Key(value), MaskBits.Humanize(value.ToString()));

        private void GameEditor_PreviewColliderOnSelect_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Selection.PreviewColliderOnSelect = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_PickInvisibleAABB_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Selection.PickInvisibleAABB = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // Where a SESSION starts, not whether the grid is up right now - GridModeService reads this
        // once when the editor is built and nothing pushes it afterwards, so this toggle never
        // reaches over and changes what the author is currently looking at.
        private void GameEditor_GridActiveDefault_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Grid.ActiveDefault = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // The same split again, and the same reason it is not polled: EditorPostProcessingService
        // reads this once when the editor is built. A fresh settings file is seeded per platform on
        // top of the model's own default - off on a phone, on everywhere else (RootEntryPoint).
        private void GameEditor_EffectsActiveDefault_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Effects.ActiveDefault = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // A cell of zero or less is not a grid at all - it would divide the whole viewport by nothing
        // and ask the overlay for an unbounded line count, so the model never holds one (the SDK's
        // own RuleMinValue says the same thing about the stored value).
        private void GameEditor_GridSize_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Grid.Size = math.max(e.newValue, ValueRules.MinGridSize);
            _onAnyChanged.OnNext(Unit.Default);
        }

        // Only the grid's ALPHA is authored - its hue is the inverse of whatever the camera is
        // showing on the current frame, and the camera's own alpha never takes part (see
        // GridOverlayService.ResolveColor).
        private void GameEditor_TimeFormat_Changed(TimelineTimeFormat value)
        {
            _gameData.Settings.GameEditor.Timeline.TimeFormat = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_GridOpacity_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Grid.Opacity = math.saturate(e.newValue);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_LevelSerializeMode_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.GameEditor.Serialization.LevelMode = SerializationModeUtils.FromIndex(field.index);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_ResourcesSerializeMode_Changed(ChangeEvent<string> e, DropdownField field)
        {
            _gameData.Settings.GameEditor.Serialization.ResourcesMode = SerializationModeUtils.FromIndex(field.index);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_PublishLanguage_Changed(PublishLanguage value)
        {
            _gameData.Settings.GameEditor.Publishing.Language = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Savings_HistoryLength_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.GameEditor.Savings.HistoryLength = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // Written through unchanged, negative included: this is the one field here whose sign is a
        // MEANING rather than a range error, and clamping it to zero the way an ordinary capacity
        // would be clamped is exactly how "let the device decide" turns into "no limit anywhere".
        // Core's HistoryBudgetPlanner is what reads it, once, when an editor session opens.
        private void GameEditor_Savings_HistoryObjects_Changed(ChangeEvent<int> e)
        {
            _gameData.Settings.GameEditor.Savings.HistoryObjects = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Camera_Invert_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Camera.Invert = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Camera_SensitivityX_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Camera.MoveSensitivityX = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Camera_SensitivityY_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Camera.MoveSensitivityY = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Camera_WheelMultiplier_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Camera.WheelMultiplier = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Camera_ZoomToMouse_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Camera.ZoomToMouse = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Player_ActiveDefault_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Player.ActiveDefault = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Player_ResetGizmos_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Player.ResetGizmos = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // A TOGGLE RATHER THAN A BOT PICKER, and deliberately - only the reflex bot fits this screen
        // (EditorPlayerSettings' own header says why), so the author answers whether there is a bot
        // and EditorAvatarService answers which. A run is where the choice lives.
        private void GameEditor_Player_BotControl_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Player.BotControl = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Player_BotDebug_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Player.BotDebug = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Player_BotDebugGrid_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Player.BotDebugGrid = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Player_BotDebugTarget_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Player.BotDebugTarget = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Player_BotDebugReach_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Player.BotDebugReach = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Selection_LongPressDelay_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Selection.LongPressDelay = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Selection_LongPressThreshold_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Selection.LongPressMoveThreshold = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Selection_ColliderOpacity_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Selection.ColliderOpacitySelection = math.saturate(e.newValue);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Selection_ColliderOpacityView_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Selection.ColliderOpacityView = math.saturate(e.newValue);
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Gizmos_Scale_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Gizmos.Scale = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // The four sizes a new object starts at. Nothing applies them anywhere - the number is read
        // at the moment an object is created (GameEditor's SizeSeed) and written into the level as an
        // ordinary keyframe, so an edit here changes the NEXT object and never one already made.
        private void GameEditor_Creation_ShapeSizeX_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Creation.ShapeSizeX = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Creation_ShapeSizeY_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Creation.ShapeSizeY = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Creation_TextSizeX_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Creation.TextSizeX = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Creation_TextSizeY_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Creation.TextSizeY = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Timeline_SnapThreshold_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Timeline.SnapThresholdPx = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Timeline_EdgeHandle_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Timeline.EdgeHandlePx = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Timeline_LoopGlobal_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Timeline.GlobalLoop = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Timeline_LoopLocal_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Timeline.LocalLoop = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Interface_DirtyFieldDelay_Changed(ChangeEvent<float> e)
        {
            _gameData.Settings.GameEditor.Interface.DirtyFieldDelay = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Interface_LogClamps_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Interface.LogValueClamps = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Interface_LogRules_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Interface.LogRuleFindings = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // The inspector carries the same preference as a toggle button beside the shape row,
        // and both write here - which is why the editor pushes SettingsChanged after saving.
        private void GameEditor_Interface_LinkCollider_Changed(ChangeEvent<bool> e)
        {
            _gameData.Settings.GameEditor.Interface.LinkColliderToShape = e.newValue;
            _onAnyChanged.OnNext(Unit.Default);
        }

        // Read by INDEX through the wrapper, never by text - a translated "Degrees" would
        // otherwise fail to parse back into the enum.
        private void GameEditor_Interface_RotationUnit_Changed(AngleDisplayUnit value)
        {
            _gameData.Settings.GameEditor.Interface.RotationDisplayUnit = value;
            _onAnyChanged.OnNext(Unit.Default);
        }

        private void GameEditor_Interface_LevelsLayout_Changed(LevelBrowserLayout value)
        {
            _gameData.Settings.GameEditor.Interface.LevelsLayout = value;
            _onAnyChanged.OnNext(Unit.Default);
        }


        // ONE ROW, for the one thing that changes this model from OUTSIDE this screen: F11
        // (FullscreenToggleService). A full Push() would be wrong here rather than merely
        // wasteful - it walks every control on the screen, including a text field the player may
        // be typing into at that moment - and the dropdown is written with SetValueWithoutNotify,
        // so this cannot be read back as the player having chosen anything.
        public void PushWindowMode()
        {
            Graphics_WindowMode_Choices.SetValueWithoutNotify(
                _gameData.Settings.Graphics.Display.WindowMode);
        }

        public void Push()
        {
            General_ShowAllFoundContent.value = _gameData.Settings.General.ShowAllFoundContent;
            General_ResourceParallelLoadCount.value = _gameData.Settings.General.ResourceParallelLoadCount;
            General_ResourceWebTimeout.value = _gameData.Settings.General.ResourceWebTimeout;
            General_Language.value = ChoiceOfCode(_gameData.Settings.General.Language);

            Audio_Volume.value = _gameData.Settings.Audio.Volume;
            Audio_Game.value = _gameData.Settings.Audio.Game;
            Audio_UI.value = _gameData.Settings.Audio.UI;
            Audio_EditorUI.value = _gameData.Settings.Audio.EditorUI;
            Audio_EditorGame.value = _gameData.Settings.Audio.EditorGame;
            PushAudioReadouts();
            PushEnabled();

            Graphics_FramerateTarget.index = (int)_gameData.Settings.Graphics.FpsTarget;
            Graphics_FixedFramerate.value = _gameData.Settings.Graphics.FpsFixed;
            Graphics_WindowMode_Choices.SetValueWithoutNotify(_gameData.Settings.Graphics.Display.WindowMode);
            Graphics_Resolution_Choices.SetValueWithoutNotify(
                _gameData.Settings.Graphics.Display.ResolutionWidth,
                _gameData.Settings.Graphics.Display.ResolutionHeight);
            Graphics_RenderScale.value = _gameData.Settings.Graphics.Display.RenderScale;
            Graphics_VSync_Choices.SetValueWithoutNotify(_gameData.Settings.Graphics.Display.VSync);

            Graphics_AntiAliasing_Type.index =
                AntiAliasingModeUtils.TypeToIndex(_gameData.Settings.Graphics.AntiAliasing.Type);
            Graphics_AntiAliasing_Msaa.index =
                AntiAliasingModeUtils.MsaaToIndex(_gameData.Settings.Graphics.AntiAliasing.MSAA);
            Graphics_AntiAliasing_Hdr.value = _gameData.Settings.Graphics.AntiAliasing.HDR;

            var collidersMode = _gameData.Settings.Graphics.CollidersMode;
            Graphics_CollidersMode_Active.value = collidersMode.Active;
            Graphics_CollidersMode_UseAlpha.value = collidersMode.UseAlpha;
            Graphics_CollidersMode_Color.SetColor(new UnityEngine.Color(collidersMode.Color.R,
                collidersMode.Color.G, collidersMode.Color.B, collidersMode.Color.A));
            Graphics_CollidersMode_Color.SetAlphaLocked(!collidersMode.UseAlpha);
            Graphics_CollidersMode_Background.SetColor(new UnityEngine.Color(collidersMode.Background.R,
                collidersMode.Background.G, collidersMode.Background.B));

            Graphics_Textures_Compression_Choices
                .SetValueWithoutNotify(_gameData.Settings.Graphics.Textures.Compression);
            Graphics_Textures_SizeLimit_Choices
                .SetValueWithoutNotify(_gameData.Settings.Graphics.Textures.SizeLimit);
            Graphics_Textures_Mipmaps_Choices
                .SetValueWithoutNotify(_gameData.Settings.Graphics.Textures.Mipmaps);
            Graphics_Textures_Filtering_Choices
                .SetValueWithoutNotify(_gameData.Settings.Graphics.Textures.Filtering);
            Graphics_Textures_CompressionQuality_Choices
                .SetValueWithoutNotify(_gameData.Settings.Graphics.Textures.CompressionQuality);

            Graphics_Audio_Render.value = _gameData.Settings.Graphics.Audio.Render;
            Graphics_Audio_RenderEffects.value = _gameData.Settings.Graphics.Audio.RenderEffects;
            Graphics_Audio_ResyncJumpTime.value = _gameData.Settings.Graphics.Audio.ResyncJumpTime;
            Graphics_Audio_SyncDeadZone.value = _gameData.Settings.Graphics.Audio.SyncDeadZone;
            Graphics_Audio_PitchCorrection.value = _gameData.Settings.Graphics.Audio.PitchCorrection;
            Graphics_Audio_UseScrub.value = _gameData.Settings.Graphics.Audio.UseScrub;
            Graphics_Audio_ScrubTime.value = _gameData.Settings.Graphics.Audio.ScrubTime;

            Graphics_Effects_Render.value = _gameData.Settings.Graphics.Effects.Render;
            Graphics_Avatar_Render.value = _gameData.Settings.Graphics.Avatar.Render;
            Graphics_Effects_FramerateTarget.index = (int)_gameData.Settings.Graphics.Effects.FpsTarget;
            Graphics_Effects_FixedFramerate.value = _gameData.Settings.Graphics.Effects.FpsFixed;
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

            Interface_OpenMenuOnLose.value = _gameData.Settings.Interface.OpenMenuOnLose;
            Interface_MenuBackground_Choices.SetValueWithoutNotify(_gameData.Settings.Interface.MenuBackground);
            Interface_LevelsLayout_Choices.SetValueWithoutNotify(_gameData.Settings.Interface.LevelsLayout);
            Interface_ScreenOrientation_Choices.SetValueWithoutNotify(
                _gameData.Settings.Interface.ScreenOrientation);
            Interface_ShowGameProgress.value = _gameData.Settings.Interface.ShowGameProgress;
            Interface_ShowGamePause.value = _gameData.Settings.Interface.ShowGamePause;
            Interface_ShowGameInterface.value = _gameData.Settings.Interface.ShowGameInterface;
            Interface_HitboxRingOpacity.value = _gameData.Settings.Interface.HitboxRingOpacity;
            Interface_AlertOnException.value = _gameData.Settings.Interface.AlertOnException;
            Interface_StatsActive.value = _gameData.Settings.Interface.StatsActive;
            Interface_StatsFrameObjects.value = _gameData.Settings.Interface.StatsFrameObjects;
            Interface_StatsLevelObjects.value = _gameData.Settings.Interface.StatsLevelObjects;
            Interface_StatsMemory.value = _gameData.Settings.Interface.StatsMemory;
            Interface_StatsProfiling.value = _gameData.Settings.Interface.StatsProfiling;
            Interface_StatsAlignmentX.value = _gameData.Settings.Interface.StatsAlignmentX;
            Interface_StatsAlignmentY.value = _gameData.Settings.Interface.StatsAlignmentY;
            RefreshStatsAlignmentPresets();

            GameEditor_Autosave.value = _gameData.Settings.GameEditor.Savings.Autosave;
            if (AutosaveOverride.HasValue) GameEditor_Autosave.SetValueWithoutNotify(AutosaveOverride.Value);
            GameEditor_AutosaveRate.value = _gameData.Settings.GameEditor.Savings.AutosaveRate;
            GameEditor_MaxAutosaveFiles.value = _gameData.Settings.GameEditor.Savings.MaxAutosaveFiles;
            GameEditor_CameraMinSize.value = _gameData.Settings.GameEditor.Camera.MinSize;
            GameEditor_CameraMaxSize.value = _gameData.Settings.GameEditor.Camera.MaxSize;
            GameEditor_MultiSelectRequiresHold.value = _gameData.Settings.GameEditor.Selection.MultiRequiresHold;
            GameEditor_RenderInframes.value = _gameData.Settings.GameEditor.Interface.RenderInframes;
            GameEditor_SyncTimelineExpansion.value =
                _gameData.Settings.GameEditor.Interface.SyncTimelineExpansion;
            GameEditor_HierarchyExpansion_Choices.SetValueWithoutNotify(
                _gameData.Settings.GameEditor.Interface.HierarchyExpansion);
            GameEditor_TimelineExpansion_Choices.SetValueWithoutNotify(
                _gameData.Settings.GameEditor.Interface.TimelineExpansion);
            GameEditor_ToolResetOnTabChange.value =
                _gameData.Settings.GameEditor.Timeline.ToolResetOnTabChange;
            GameEditor_ExpansionMask.Refresh();
            GameEditor_PreviewColliderOnSelect.value = _gameData.Settings.GameEditor.Selection.PreviewColliderOnSelect;
            GameEditor_PickInvisibleAABB.value = _gameData.Settings.GameEditor.Selection.PickInvisibleAABB;
            GameEditor_GridActiveDefault.value = _gameData.Settings.GameEditor.Grid.ActiveDefault;
            GameEditor_EffectsActiveDefault.value = _gameData.Settings.GameEditor.Effects.ActiveDefault;
            GameEditor_GridSize.value = _gameData.Settings.GameEditor.Grid.Size;
            GameEditor_GridOpacity.value = _gameData.Settings.GameEditor.Grid.Opacity;
            GameEditor_TimeFormat_Choices.SetValueWithoutNotify(
                _gameData.Settings.GameEditor.Timeline.TimeFormat);
            GameEditor_LevelSerializeMode.index =
                SerializationModeUtils.ToIndex(_gameData.Settings.GameEditor.Serialization.LevelMode);
            GameEditor_ResourcesSerializeMode.index =
                SerializationModeUtils.ToIndex(_gameData.Settings.GameEditor.Serialization.ResourcesMode);
            GameEditor_PublishLanguage_Choices.SetValueWithoutNotify(
                _gameData.Settings.GameEditor.Publishing.Language);

            GameEditor_Savings_HistoryLength.value = _gameData.Settings.GameEditor.Savings.HistoryLength;
            GameEditor_Savings_HistoryObjects.value = _gameData.Settings.GameEditor.Savings.HistoryObjects;
            GameEditor_Camera_Invert.value = _gameData.Settings.GameEditor.Camera.Invert;
            GameEditor_Camera_SensitivityX.value = _gameData.Settings.GameEditor.Camera.MoveSensitivityX;
            GameEditor_Camera_SensitivityY.value = _gameData.Settings.GameEditor.Camera.MoveSensitivityY;
            GameEditor_Camera_WheelMultiplier.value = _gameData.Settings.GameEditor.Camera.WheelMultiplier;
            GameEditor_Camera_ZoomToMouse.value = _gameData.Settings.GameEditor.Camera.ZoomToMouse;
            GameEditor_Player_ActiveDefault.value = _gameData.Settings.GameEditor.Player.ActiveDefault;
            GameEditor_Player_ResetGizmos.value = _gameData.Settings.GameEditor.Player.ResetGizmos;
            GameEditor_Player_BotControl.value = _gameData.Settings.GameEditor.Player.BotControl;
            GameEditor_Player_BotDebug.value = _gameData.Settings.GameEditor.Player.BotDebug;
            GameEditor_Player_BotDebugGrid.value = _gameData.Settings.GameEditor.Player.BotDebugGrid;
            GameEditor_Player_BotDebugTarget.value = _gameData.Settings.GameEditor.Player.BotDebugTarget;
            GameEditor_Player_BotDebugReach.value = _gameData.Settings.GameEditor.Player.BotDebugReach;
            GameEditor_Selection_LongPressDelay.value = _gameData.Settings.GameEditor.Selection.LongPressDelay;
            GameEditor_Selection_LongPressThreshold.value =
                _gameData.Settings.GameEditor.Selection.LongPressMoveThreshold;
            GameEditor_Selection_ColliderOpacity.value =
                _gameData.Settings.GameEditor.Selection.ColliderOpacitySelection;
            GameEditor_Selection_ColliderOpacityView.value =
                _gameData.Settings.GameEditor.Selection.ColliderOpacityView;
            GameEditor_Gizmos_Scale.value = _gameData.Settings.GameEditor.Gizmos.Scale;
            GameEditor_Creation_ShapeSizeX.value = _gameData.Settings.GameEditor.Creation.ShapeSizeX;
            GameEditor_Creation_ShapeSizeY.value = _gameData.Settings.GameEditor.Creation.ShapeSizeY;
            GameEditor_Creation_TextSizeX.value = _gameData.Settings.GameEditor.Creation.TextSizeX;
            GameEditor_Creation_TextSizeY.value = _gameData.Settings.GameEditor.Creation.TextSizeY;
            GameEditor_Timeline_SnapThreshold.value = _gameData.Settings.GameEditor.Timeline.SnapThresholdPx;
            GameEditor_Timeline_EdgeHandle.value = _gameData.Settings.GameEditor.Timeline.EdgeHandlePx;
            GameEditor_Timeline_LoopGlobal.value = _gameData.Settings.GameEditor.Timeline.GlobalLoop;
            GameEditor_Timeline_LoopLocal.value = _gameData.Settings.GameEditor.Timeline.LocalLoop;
            GameEditor_Interface_DirtyFieldDelay.value = _gameData.Settings.GameEditor.Interface.DirtyFieldDelay;
            GameEditor_Interface_LogClamps.value = _gameData.Settings.GameEditor.Interface.LogValueClamps;
            GameEditor_Interface_LogRules.value = _gameData.Settings.GameEditor.Interface.LogRuleFindings;
            GameEditor_Interface_LinkCollider.value = _gameData.Settings.GameEditor.Interface.LinkColliderToShape;
            GameEditor_Interface_AutoOpenPanel.value =
                _gameData.Settings.GameEditor.Interface.SelectionAutoOpenActive;
            GameEditor_Interface_RotationUnit_Choices.SetValueWithoutNotify(
                _gameData.Settings.GameEditor.Interface.RotationDisplayUnit);
            GameEditor_Interface_LevelsLayout_Choices.SetValueWithoutNotify(
                _gameData.Settings.GameEditor.Interface.LevelsLayout);
        }

        public void Pull()
        {
            _gameData.Settings.General.ShowAllFoundContent = General_ShowAllFoundContent.value;
            _gameData.Settings.General.ResourceParallelLoadCount = General_ResourceParallelLoadCount.value;
            _gameData.Settings.General.ResourceWebTimeout = General_ResourceWebTimeout.value;
            _gameData.Settings.General.Language = CodeOfChoice(General_Language.value);

            _gameData.Settings.Audio.Volume = Audio_Volume.value;
            _gameData.Settings.Audio.Game = Audio_Game.value;
            _gameData.Settings.Audio.UI = Audio_UI.value;
            _gameData.Settings.Audio.EditorUI = Audio_EditorUI.value;
            _gameData.Settings.Audio.EditorGame = Audio_EditorGame.value;

            _gameData.Settings.Graphics.FpsTarget = (FramerateTarget)Graphics_FramerateTarget.index;
            _gameData.Settings.Graphics.FpsFixed = Graphics_FixedFramerate.value;
            _gameData.Settings.Graphics.Display.RenderScale = Graphics_RenderScale.value;

            _gameData.Settings.Graphics.AntiAliasing.Type =
                AntiAliasingModeUtils.TypeFromIndex(Graphics_AntiAliasing_Type.index);
            _gameData.Settings.Graphics.AntiAliasing.MSAA =
                AntiAliasingModeUtils.MsaaFromIndex(Graphics_AntiAliasing_Msaa.index);
            _gameData.Settings.Graphics.AntiAliasing.HDR = Graphics_AntiAliasing_Hdr.value;

            _gameData.Settings.Graphics.CollidersMode.Active = Graphics_CollidersMode_Active.value;
            _gameData.Settings.Graphics.CollidersMode.UseAlpha = Graphics_CollidersMode_UseAlpha.value;
            WriteCollidersModeColor(Graphics_CollidersMode_Color.CurrentColor);
            WriteCollidersModeBackground(Graphics_CollidersMode_Background.CurrentColor);

            _gameData.Settings.Graphics.Textures.Compression =
                Graphics_Textures_Compression_Choices.Value.Value;
            _gameData.Settings.Graphics.Textures.SizeLimit =
                Graphics_Textures_SizeLimit_Choices.Value.Value;
            _gameData.Settings.Graphics.Textures.Mipmaps =
                Graphics_Textures_Mipmaps_Choices.Value.Value;
            _gameData.Settings.Graphics.Textures.Filtering =
                Graphics_Textures_Filtering_Choices.Value.Value;
            _gameData.Settings.Graphics.Textures.CompressionQuality =
                Graphics_Textures_CompressionQuality_Choices.Value.Value;

            _gameData.Settings.Graphics.Audio.Render = Graphics_Audio_Render.value;
            _gameData.Settings.Graphics.Audio.RenderEffects = Graphics_Audio_RenderEffects.value;
            _gameData.Settings.Graphics.Audio.ResyncJumpTime = Graphics_Audio_ResyncJumpTime.value;
            _gameData.Settings.Graphics.Audio.SyncDeadZone = Graphics_Audio_SyncDeadZone.value;
            _gameData.Settings.Graphics.Audio.PitchCorrection = Graphics_Audio_PitchCorrection.value;
            _gameData.Settings.Graphics.Audio.UseScrub = Graphics_Audio_UseScrub.value;
            _gameData.Settings.Graphics.Audio.ScrubTime = Graphics_Audio_ScrubTime.value;

            _gameData.Settings.Graphics.Effects.Render = Graphics_Effects_Render.value;
            _gameData.Settings.Graphics.Avatar.Render = Graphics_Avatar_Render.value;
            _gameData.Settings.Graphics.Effects.FpsTarget =
                (FramerateTarget)Graphics_Effects_FramerateTarget.index;
            _gameData.Settings.Graphics.Effects.FpsFixed = Graphics_Effects_FixedFramerate.value;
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

            _gameData.Settings.Interface.ShowGameProgress = Interface_ShowGameProgress.value;
            _gameData.Settings.Interface.ShowGamePause = Interface_ShowGamePause.value;
            _gameData.Settings.Interface.ShowGameInterface = Interface_ShowGameInterface.value;
            _gameData.Settings.Interface.HitboxRingOpacity = Interface_HitboxRingOpacity.value;
            _gameData.Settings.Interface.AlertOnException = Interface_AlertOnException.value;
            _gameData.Settings.Interface.LevelsLayout = Interface_LevelsLayout_Choices.Value.Value;
            _gameData.Settings.Interface.StatsActive = Interface_StatsActive.value;
            _gameData.Settings.Interface.StatsFrameObjects = Interface_StatsFrameObjects.value;
            _gameData.Settings.Interface.StatsLevelObjects = Interface_StatsLevelObjects.value;
            _gameData.Settings.Interface.StatsMemory = Interface_StatsMemory.value;
            _gameData.Settings.Interface.StatsProfiling = Interface_StatsProfiling.value;
            _gameData.Settings.Interface.StatsAlignmentX = Interface_StatsAlignmentX.value;
            _gameData.Settings.Interface.StatsAlignmentY = Interface_StatsAlignmentY.value;

            if (!AutosaveOverride.HasValue)
                _gameData.Settings.GameEditor.Savings.Autosave = GameEditor_Autosave.value;
            _gameData.Settings.GameEditor.Savings.AutosaveRate = GameEditor_AutosaveRate.value;
            _gameData.Settings.GameEditor.Savings.MaxAutosaveFiles = GameEditor_MaxAutosaveFiles.value;
            _gameData.Settings.GameEditor.Camera.MinSize = GameEditor_CameraMinSize.value;
            _gameData.Settings.GameEditor.Camera.MaxSize = GameEditor_CameraMaxSize.value;
            _gameData.Settings.GameEditor.Selection.MultiRequiresHold = GameEditor_MultiSelectRequiresHold.value;
            _gameData.Settings.GameEditor.Interface.RenderInframes = GameEditor_RenderInframes.value;
            _gameData.Settings.GameEditor.Interface.SyncTimelineExpansion =
                GameEditor_SyncTimelineExpansion.value;
            _gameData.Settings.GameEditor.Interface.HierarchyExpansion =
                GameEditor_HierarchyExpansion_Choices.Value.Value;
            _gameData.Settings.GameEditor.Interface.TimelineExpansion =
                GameEditor_TimelineExpansion_Choices.Value.Value;
            _gameData.Settings.GameEditor.Timeline.ToolResetOnTabChange =
                GameEditor_ToolResetOnTabChange.value;
            // No line for GameEditor_ExpansionMask, and none is missing: its write callback has
            // already put every tick into the model.
            _gameData.Settings.GameEditor.Selection.PreviewColliderOnSelect = GameEditor_PreviewColliderOnSelect.value;
            _gameData.Settings.GameEditor.Selection.PickInvisibleAABB = GameEditor_PickInvisibleAABB.value;
            _gameData.Settings.GameEditor.Serialization.LevelMode =
                SerializationModeUtils.FromIndex(GameEditor_LevelSerializeMode.index);
            _gameData.Settings.GameEditor.Serialization.ResourcesMode =
                SerializationModeUtils.FromIndex(GameEditor_ResourcesSerializeMode.index);
            _gameData.Settings.GameEditor.Publishing.Language = GameEditor_PublishLanguage_Choices.Value.Value;

            _gameData.Settings.GameEditor.Savings.HistoryLength = GameEditor_Savings_HistoryLength.value;
            _gameData.Settings.GameEditor.Savings.HistoryObjects = GameEditor_Savings_HistoryObjects.value;
            _gameData.Settings.GameEditor.Camera.Invert = GameEditor_Camera_Invert.value;
            _gameData.Settings.GameEditor.Camera.MoveSensitivityX = GameEditor_Camera_SensitivityX.value;
            _gameData.Settings.GameEditor.Camera.MoveSensitivityY = GameEditor_Camera_SensitivityY.value;
            _gameData.Settings.GameEditor.Camera.WheelMultiplier = GameEditor_Camera_WheelMultiplier.value;
            _gameData.Settings.GameEditor.Camera.ZoomToMouse = GameEditor_Camera_ZoomToMouse.value;
            _gameData.Settings.GameEditor.Player.ActiveDefault = GameEditor_Player_ActiveDefault.value;
            _gameData.Settings.GameEditor.Player.ResetGizmos = GameEditor_Player_ResetGizmos.value;
            _gameData.Settings.GameEditor.Player.BotControl = GameEditor_Player_BotControl.value;
            _gameData.Settings.GameEditor.Player.BotDebug = GameEditor_Player_BotDebug.value;
            _gameData.Settings.GameEditor.Player.BotDebugGrid = GameEditor_Player_BotDebugGrid.value;
            _gameData.Settings.GameEditor.Player.BotDebugTarget = GameEditor_Player_BotDebugTarget.value;
            _gameData.Settings.GameEditor.Player.BotDebugReach = GameEditor_Player_BotDebugReach.value;
            _gameData.Settings.GameEditor.Selection.LongPressDelay = GameEditor_Selection_LongPressDelay.value;
            _gameData.Settings.GameEditor.Selection.LongPressMoveThreshold =
                GameEditor_Selection_LongPressThreshold.value;
            _gameData.Settings.GameEditor.Selection.ColliderOpacitySelection =
                GameEditor_Selection_ColliderOpacity.value;
            _gameData.Settings.GameEditor.Selection.ColliderOpacityView =
                GameEditor_Selection_ColliderOpacityView.value;
            _gameData.Settings.GameEditor.Gizmos.Scale = GameEditor_Gizmos_Scale.value;
            _gameData.Settings.GameEditor.Creation.ShapeSizeX = GameEditor_Creation_ShapeSizeX.value;
            _gameData.Settings.GameEditor.Creation.ShapeSizeY = GameEditor_Creation_ShapeSizeY.value;
            _gameData.Settings.GameEditor.Creation.TextSizeX = GameEditor_Creation_TextSizeX.value;
            _gameData.Settings.GameEditor.Creation.TextSizeY = GameEditor_Creation_TextSizeY.value;
            _gameData.Settings.GameEditor.Timeline.SnapThresholdPx = GameEditor_Timeline_SnapThreshold.value;
            _gameData.Settings.GameEditor.Timeline.EdgeHandlePx = GameEditor_Timeline_EdgeHandle.value;
            _gameData.Settings.GameEditor.Timeline.GlobalLoop = GameEditor_Timeline_LoopGlobal.value;
            _gameData.Settings.GameEditor.Timeline.LocalLoop = GameEditor_Timeline_LoopLocal.value;
            _gameData.Settings.GameEditor.Interface.DirtyFieldDelay = GameEditor_Interface_DirtyFieldDelay.value;
            _gameData.Settings.GameEditor.Interface.LogValueClamps = GameEditor_Interface_LogClamps.value;
            _gameData.Settings.GameEditor.Interface.LogRuleFindings = GameEditor_Interface_LogRules.value;
            _gameData.Settings.GameEditor.Interface.LinkColliderToShape = GameEditor_Interface_LinkCollider.value;
            _gameData.Settings.GameEditor.Interface.SelectionAutoOpenActive =
                GameEditor_Interface_AutoOpenPanel.value;
            _gameData.Settings.GameEditor.Interface.RotationDisplayUnit =
                GameEditor_Interface_RotationUnit_Choices.Value.Value;
            _gameData.Settings.GameEditor.Interface.LevelsLayout =
                GameEditor_Interface_LevelsLayout_Choices.Value.Value;
        }
    }
}