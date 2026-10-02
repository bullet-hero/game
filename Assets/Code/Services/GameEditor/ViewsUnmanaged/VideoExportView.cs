using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BH.Core.Services;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.Services.GameEditor.VideoExport;
using BH.Services.GameEditor.VideoExport.Ffmpeg;
using BH.Services.GameEditor.VideoExport.Models;
using BH.Services.Shared;
using BH.Services.Shared.Build;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Storage;
using BH.Services.Shared.UI;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // THE EXPORT IS REFUSED UNTIL ffmpeg IS USABLE, and the window says so in its first card, in one
    // colour: green ready, amber too old, coral not found or would not run. Every parameter below is
    // disabled until then; the author's way out is in the same card - point at an ffmpeg, go back to
    // searching, check again, or open the install page.
    //
    // EVERY TEXT IS SET FROM CODE (runtime-text), never bound by id in the markup: the keys are new,
    // and a markup binding needs the numeric id the string table assigns on import. Re-set on
    // LanguageChanged. Every row carries its own `?`, authored in the markup with a literal key.
    //
    // WHILE AN EXPORT RUNS the parameters are HIDDEN and the preview takes the window, sized to what
    // is left so nothing scrolls. The window cannot be closed: Escape and the backdrop do nothing, Stop
    // is the way out. The preview is the capture's own resolved texture while frames are being drawn;
    // before that (preparing, the warm bot's route) the preview says what is happening instead.
    //
    // TWO TIMELINES UNDER IT, frames and sound, because they advance independently: the sound is
    // recorded on GamePlayer's real-time audio clock, beside the frames or after them. The sound row
    // exists only for a run that records one.
    //
    // THE LAST FRAME IS FROZEN, not dropped. The moment rendering ends, the capture's texture is
    // copied into the window's own (_frozen) - the service reports the next stage BEFORE it releases
    // the capture, and a background pointing at a released render texture draws white. It stays,
    // shrunk under the parameters, with the result line coloured by outcome, until the next run.

    /// <summary> The Export Video window: ffmpeg status, parameters, destination, progress. </summary>
    public sealed class VideoExportView : View
    {
        #region Keys

        private const string TitleKey = "editor_video-export_title";
        private const string CheckingKey = "editor_video-export_ffmpeg_checking";
        private const string OkKey = "editor_video-export_ffmpeg_ok";
        private const string DevKey = "editor_video-export_ffmpeg_dev";
        private const string NotFoundKey = "editor_video-export_ffmpeg_not-found";
        private const string ManualMissingKey = "editor_video-export_ffmpeg_manual-missing";
        private const string FailedKey = "editor_video-export_ffmpeg_failed";
        private const string TooOldKey = "editor_video-export_ffmpeg_too-old";
        private const string UnsupportedKey = "editor_video-export_ffmpeg_unsupported";
        private const string PathKey = "editor_video-export_ffmpeg_path";
        private const string SearchedKey = "editor_video-export_ffmpeg_searched";
        private const string ChooseFfmpegKey = "editor_video-export_ffmpeg_choose";
        private const string AutoKey = "editor_video-export_ffmpeg_auto";
        private const string CheckKey = "editor_video-export_ffmpeg_check";
        private const string HelpKey = "editor_video-export_ffmpeg_help";
        private const string ContainerKey = "editor_video-export_container";
        private const string CodecKey = "editor_video-export_codec";
        private const string FormatInfoKey = "editor_video-export_format-info";
        private const string ResultFileKey = "editor_video-export_result_file";
        private const string ResultSequenceKey = "editor_video-export_result_sequence";
        private const string NoAudioKey = "editor_video-export_audio-codec_none";
        private const string RunningWarningKey = "editor_video-export_running-warning";
        private const string ResolutionKey = "editor_video-export_resolution";
        private const string CustomKey = "editor_video-export_custom";
        private const string WidthKey = "editor_video-export_width";
        private const string HeightKey = "editor_video-export_height";
        private const string FpsKey = "editor_video-export_fps";
        private const string FpsCustomKey = "editor_video-export_fps_custom";
        private const string RangeKey = "editor_video-export_range";
        private const string RangeWholeKey = "editor_video-export_range_whole";
        private const string RangeLoopKey = "editor_video-export_range_loop";
        private const string RangeCustomKey = "editor_video-export_range_custom";
        private const string StartKey = "editor_video-export_start";
        private const string EndKey = "editor_video-export_end";
        private const string QualityKey = "editor_video-export_quality";
        private const string DraftKey = "editor_video-export_quality_draft";
        private const string StandardKey = "editor_video-export_quality_standard";
        private const string HighKey = "editor_video-export_quality_high";
        private const string LosslessKey = "editor_video-export_quality_lossless";
        private const string FullChromaKey = "editor_video-export_full-chroma";
        private const string SeedKey = "editor_video-export_seed";
        private const string PrerollKey = "editor_video-export_preroll";
        private const string BotKey = "editor_video-export_bot";
        private const string PostProcessingKey = "editor_video-export_post-processing";
        private const string EffectsKey = "editor_video-export_effects";
        private const string AudioKey = "editor_video-export_audio";
        private const string EngineAudioKey = "editor_video-export_engine-audio";
        private const string DspWarningKey = "editor_video-export_dsp-warning";
        private const string OutputKey = "editor_video-export_output";
        private const string OutputChooseKey = "editor_video-export_output_choose";
        private const string OutputResetKey = "editor_video-export_output_reset";
        private const string OutputFolderKey = "editor_video-export_output_folder";
        private const string RunKey = "editor_video-export_run";
        private const string StopKey = "editor_video-export_stop";
        private const string CloseKey = "editor_video-export_close";
        private const string ProgressKey = "editor_video-export_progress";
        private const string BakingProgressKey = "editor_video-export_progress_baking";
        private const string StagePreparingKey = "editor_video-export_stage_preparing";
        private const string StageBakingKey = "editor_video-export_stage_baking";
        private const string StageSoundKey = "editor_video-export_stage_recording-sound";
        private const string SoundProgressKey = "editor_video-export_progress_recording-sound";
        private const string StagePrerollKey = "editor_video-export_stage_preroll";
        private const string StageRenderingKey = "editor_video-export_stage_rendering";
        private const string StageEncodingKey = "editor_video-export_stage_encoding";
        private const string StageMuxingKey = "editor_video-export_stage_muxing";
        private const string StageDoneKey = "editor_video-export_stage_done";
        private const string StageFailedKey = "editor_video-export_stage_failed";
        private const string StageCancelledKey = "editor_video-export_stage_cancelled";
        private const string SoundAfterFramesKey = "editor_video-export_sound-after-frames";
        private const string TrackFramesKey = "editor_video-export_track_frames";
        private const string TrackSoundKey = "editor_video-export_track_sound";

        /// <summary> Where the docs page lives on the site, as the site routes it. </summary>
        public const string DocsPath = "editor/reference/video-export";

        #endregion

        // Full literals, never a prefix plus an id: LocalizationCoverageTests reads keys out of the code.
        private static readonly Dictionary<string, string> ContainerKeys = new()
        {
            ["mp4"] = "editor_video-export_container_mp4",
            ["mkv"] = "editor_video-export_container_mkv",
            ["mov"] = "editor_video-export_container_mov",
            ["webm"] = "editor_video-export_container_webm",
            ["gif"] = "editor_video-export_container_gif",
            ["webp"] = "editor_video-export_container_webp",
            ["apng"] = "editor_video-export_container_apng",
            ["sequence"] = "editor_video-export_container_sequence",
            ["audio"] = "editor_video-export_container_audio",
        };

        private static readonly Dictionary<string, string> CodecKeys = new()
        {
            ["h264"] = "editor_video-export_codec_h264",
            ["hevc"] = "editor_video-export_codec_hevc",
            ["av1"] = "editor_video-export_codec_av1",
            ["vp9"] = "editor_video-export_codec_vp9",
            ["prores"] = "editor_video-export_codec_prores",
            ["ffv1"] = "editor_video-export_codec_ffv1",
            ["gif"] = "editor_video-export_codec_gif",
            ["webp"] = "editor_video-export_codec_webp",
            ["apng"] = "editor_video-export_codec_apng",
            ["png"] = "editor_video-export_codec_png",
            ["jpeg"] = "editor_video-export_codec_jpeg",
            ["tiff"] = "editor_video-export_codec_tiff",
            ["wav"] = "editor_video-export_codec_wav",
            ["flac"] = "editor_video-export_codec_flac",
            ["mp3"] = "editor_video-export_codec_mp3",
            ["opus"] = "editor_video-export_codec_opus",
        };

        private const string CardOkClass = "video-export-card--ok";
        private const string CardWarningClass = "video-export-card--warning";
        private const string CardErrorClass = "video-export-card--error";
        private const string CompactClass = "video-export-running--compact";
        private const string ResultOkClass = "video-export-result--ok";
        private const string ResultErrorClass = "video-export-result--error";

        private static readonly Vector2Int[] Resolutions =
        {
            new(1280, 720), new(1920, 1080), new(2560, 1440), new(3840, 2160),
        };

        private static readonly int[] FrameRates = { 24, 30, 50, 60, 120, 144, 240 };

        private const int DefaultFrameRateIndex = 3;

        private static readonly BotKind[] Bots = { BotKind.None, BotKind.Reflex, BotKind.Warm };

        private readonly VideoExportService _service;
        private readonly FfmpegProbe _probe;
        private readonly FileSystemService _fileSystem;
        private readonly GameData _gameData;
        private readonly LocalizationService _localization;
        private readonly ILocalizedText _loc;
        private readonly BusyGateService _busy;
        private readonly KeybindingsService _keybindings;
        private readonly CompositeDisposable _disposables = new();
        private readonly BusyButtonView _runBusy;
        private readonly LocalizedEnumDropdown<BotKind> _botChoices;

        private readonly Label _title;
        private readonly VisualElement _ffmpegCard;
        private readonly Label _status;
        private readonly Label _ffmpegPath;
        private readonly Label _searched;
        private readonly Button _chooseFfmpeg;
        private readonly Button _autoFfmpeg;
        private readonly Button _checkFfmpeg;
        private readonly Button _helpFfmpeg;
        private readonly VisualElement _content;
        private readonly VisualElement _parameters;
        private readonly VisualElement _outputSection;
        private readonly VisualElement _running;
        private readonly DropdownField _container;
        private readonly DropdownField _codec;
        private readonly VisualElement _codecRow;
        private readonly Label _formatInfo;
        private readonly Label _runningWarning;
        private readonly DropdownField _resolution;
        private readonly VisualElement _widthRow;
        private readonly VisualElement _heightRow;
        private readonly IntegerField _width;
        private readonly IntegerField _height;
        private readonly DropdownField _fpsPreset;
        private readonly VisualElement _fpsRow;
        private readonly IntegerField _fps;
        private readonly DropdownField _range;
        private readonly VisualElement _startRow;
        private readonly VisualElement _endRow;
        private readonly IntegerField _start;
        private readonly IntegerField _end;
        private readonly VisualElement _qualityRow;
        private readonly DropdownField _quality;
        private readonly VisualElement _fullChromaRow;
        private readonly Toggle _fullChroma;
        private readonly IntegerField _seed;
        private readonly FloatField _preroll;
        private readonly DropdownField _bot;
        private readonly Toggle _postProcessing;
        private readonly Toggle _effects;
        private readonly Toggle _audio;
        private readonly Toggle _engineAudio;
        private readonly Toggle _soundAfterFrames;
        private readonly Label _dspWarning;
        private readonly Label _outputPath;
        private readonly Button _outputChoose;
        private readonly Button _outputReset;
        private readonly Button _outputFolder;
        private readonly VisualElement _preview;
        private readonly Label _previewNote;
        private readonly Slider _progress;
        private readonly Label _framesTrackLabel;
        private readonly Label _framesValue;
        private readonly VisualElement _soundTrack;
        private readonly Label _soundTrackLabel;
        private readonly Slider _soundProgress;
        private readonly Label _soundValue;
        private readonly Label _progressText;
        private readonly Button _run;
        private readonly Button _stop;
        private readonly Button _cancel;
        private readonly Button _close;

        private IDisposable _cancelDisposable;
        private List<VideoPreset> _presets = new();
        private readonly List<string> _containers = new();
        private readonly List<VideoPreset> _codecs = new();
        private string _customOutput;
        private string _pendingPresetId;
        private VideoExportProgress _lastProgress;
        private Texture _shownFrames;
        private RenderTexture _frozen;

        public VideoExportView(VideoExportService service, FfmpegProbe probe, FileSystemService fileSystem,
            GameData gameData, LocalizationService localization, ILocalizedText loc, BusyGateService busy,
            KeybindingsService keybindings, VisualElement root) : base(root)
        {
            _service = service;
            _probe = probe;
            _fileSystem = fileSystem;
            _gameData = gameData;
            _localization = localization;
            _loc = loc;
            _busy = busy;
            _keybindings = keybindings;

            _title = Root.Q<Label>("video-export-title");
            _ffmpegCard = Root.Q<VisualElement>("video-export-ffmpeg");
            _status = Root.Q<Label>("video-export-ffmpeg-status");
            _ffmpegPath = Root.Q<Label>("video-export-ffmpeg-path");
            _searched = Root.Q<Label>("video-export-ffmpeg-searched");
            _chooseFfmpeg = Root.Q<Button>("video-export-ffmpeg-choose");
            _autoFfmpeg = Root.Q<Button>("video-export-ffmpeg-auto");
            _checkFfmpeg = Root.Q<Button>("video-export-ffmpeg-check");
            _helpFfmpeg = Root.Q<Button>("video-export-ffmpeg-help");
            _content = Root.Q<VisualElement>("video-export-content");
            _parameters = Root.Q<VisualElement>("video-export-parameters");
            _outputSection = Root.Q<VisualElement>("video-export-output");
            _running = Root.Q<VisualElement>("video-export-running");
            _container = Root.Q<DropdownField>("video-export-container");
            _codec = Root.Q<DropdownField>("video-export-codec");
            _codecRow = Root.Q<VisualElement>("video-export-codec-row");
            _formatInfo = Root.Q<Label>("video-export-format-info");
            _runningWarning = Root.Q<Label>("video-export-running-warning");
            _resolution = Root.Q<DropdownField>("video-export-resolution");
            _widthRow = Root.Q<VisualElement>("video-export-width-row");
            _heightRow = Root.Q<VisualElement>("video-export-height-row");
            _width = Root.Q<IntegerField>("video-export-width");
            _height = Root.Q<IntegerField>("video-export-height");
            _fpsPreset = Root.Q<DropdownField>("video-export-fps-preset");
            _fpsRow = Root.Q<VisualElement>("video-export-fps-row");
            _fps = Root.Q<IntegerField>("video-export-fps");
            _range = Root.Q<DropdownField>("video-export-range");
            _startRow = Root.Q<VisualElement>("video-export-start-row");
            _endRow = Root.Q<VisualElement>("video-export-end-row");
            _start = Root.Q<IntegerField>("video-export-start");
            _end = Root.Q<IntegerField>("video-export-end");
            _qualityRow = Root.Q<VisualElement>("video-export-quality-row");
            _quality = Root.Q<DropdownField>("video-export-quality");
            _fullChromaRow = Root.Q<VisualElement>("video-export-full-chroma-row");
            _fullChroma = Root.Q<Toggle>("video-export-full-chroma");
            _seed = Root.Q<IntegerField>("video-export-seed");
            _preroll = Root.Q<FloatField>("video-export-preroll");
            _bot = Root.Q<DropdownField>("video-export-bot");
            _postProcessing = Root.Q<Toggle>("video-export-post-processing");
            _effects = Root.Q<Toggle>("video-export-effects");
            _audio = Root.Q<Toggle>("video-export-audio");
            _engineAudio = Root.Q<Toggle>("video-export-engine-audio");
            _soundAfterFrames = Root.Q<Toggle>("video-export-sound-after-frames");
            _dspWarning = Root.Q<Label>("video-export-dsp-warning");
            _outputPath = Root.Q<Label>("video-export-output-path");
            _outputChoose = Root.Q<Button>("video-export-output-choose");
            _outputReset = Root.Q<Button>("video-export-output-reset");
            _outputFolder = Root.Q<Button>("video-export-output-folder");
            _preview = Root.Q<VisualElement>("video-export-preview");
            _previewNote = Root.Q<Label>("video-export-preview-note");
            _progress = Root.Q<Slider>("video-export-progress");
            _framesTrackLabel = Root.Q<Label>("video-export-frames-track-label");
            _framesValue = Root.Q<Label>("video-export-frames-track-value");
            _soundTrack = Root.Q<VisualElement>("video-export-sound-track");
            _soundTrackLabel = Root.Q<Label>("video-export-sound-track-label");
            _soundProgress = Root.Q<Slider>("video-export-sound-progress");
            _soundValue = Root.Q<Label>("video-export-sound-track-value");
            _progressText = Root.Q<Label>("video-export-progress-text");
            _run = Root.Q<Button>("video-export-run");
            _stop = Root.Q<Button>("video-export-stop");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _runBusy = new BusyButtonView(busy, _run, CanRun);
            _botChoices = new LocalizedEnumDropdown<BotKind>(_bot, loc, Bots);
            _dspWarning.AddToClassList("video-export-warning");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _run.SubscribeCallback<ClickEvent>(_ => Run()).AddTo(_disposables);
            _stop.SubscribeCallback<ClickEvent>(_ => _service.Cancel()).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => TryHide()).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => TryHide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(TryHide).AddTo(_disposables);

            _chooseFfmpeg.SubscribeCallback<ClickEvent>(_ => ChooseFfmpeg().Forget()).AddTo(_disposables);
            _autoFfmpeg.SubscribeCallback<ClickEvent>(_ => _probe.SetManualPathAsync(null).Forget())
                .AddTo(_disposables);
            _checkFfmpeg.SubscribeCallback<ClickEvent>(_ => _probe.RefreshAsync().Forget()).AddTo(_disposables);
            _helpFfmpeg.SubscribeCallback<ClickEvent>(_ =>
                    SiteLinks.Open(SiteLinks.Docs(_localization.Current, DocsPath)))
                .AddTo(_disposables);

            _outputChoose.SubscribeCallback<ClickEvent>(_ => ChooseOutput().Forget()).AddTo(_disposables);
            _outputReset.SubscribeCallback<ClickEvent>(_ =>
            {
                _customOutput = null;
                RefreshOutput();
            }).AddTo(_disposables);
            _outputFolder.SubscribeCallback<ClickEvent>(_ => OpenRecordingsFolder()).AddTo(_disposables);

            _container.SubscribeCallbackValue<string>(_ =>
            {
                RebuildCodecs(null);
                OnPresetChanged();
            }).AddTo(_disposables);
            _codec.SubscribeCallbackValue<string>(_ => OnPresetChanged()).AddTo(_disposables);
            _resolution.SubscribeCallbackValue<string>(_ => OnResolutionChanged()).AddTo(_disposables);
            _fpsPreset.SubscribeCallbackValue<string>(_ => OnFpsPresetChanged()).AddTo(_disposables);
            _range.SubscribeCallbackValue<string>(_ => RefreshEnabled()).AddTo(_disposables);
            _width.SubscribeCallbackValue<int>(_ => _runBusy.Refresh()).AddTo(_disposables);
            _height.SubscribeCallbackValue<int>(_ => _runBusy.Refresh()).AddTo(_disposables);
            _fps.SubscribeCallbackValue<int>(_ => _runBusy.Refresh()).AddTo(_disposables);
            _start.SubscribeCallbackValue<int>(_ => _runBusy.Refresh()).AddTo(_disposables);
            _end.SubscribeCallbackValue<int>(_ => _runBusy.Refresh()).AddTo(_disposables);
            _preroll.SubscribeCallbackValue<float>(_ => _runBusy.Refresh()).AddTo(_disposables);
            _audio.SubscribeCallbackValue<bool>(_ => RefreshEnabled()).AddTo(_disposables);
            _engineAudio.SubscribeCallbackValue<bool>(_ => RefreshEnabled()).AddTo(_disposables);
            _soundAfterFrames.SubscribeCallbackValue<bool>(_ => RefreshEnabled()).AddTo(_disposables);

            _botChoices.Register().AddTo(_disposables);
            _probe.Changed.Subscribe(_ => OnProbeChanged()).AddTo(_disposables);
            _service.Progress.Subscribe(OnProgress).AddTo(_disposables);
            _loc.LanguageChanged.Subscribe(_ => RefreshTexts()).AddTo(_disposables);
            _runBusy.Register().AddTo(_disposables);

            RefreshTexts();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _botChoices.Dispose();
            _disposables.Dispose();
            ReleaseFrozen();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(TryHide);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
        }

        /// <summary> Whether the window can open here: a level, raw file paths (desktop), no export
        /// already running. What the command and the Level Settings button are enabled by. </summary>
        public bool CanOpen => _gameData.ValidLevel && _gameData.MetaInfo.IsValid() && _fileSystem.CanUseRawPaths &&
                               !_service.IsRunning;

        /// <summary> Opens the window, seeded from the last export's parameters. </summary>
        public void Open()
        {
            if (!CanOpen) return;

            _customOutput = null;
            _lastProgress = default;
            Seed(_service.LastSettings);
            OnProbeChanged();
            _probe.EnsureAsync().Forget();
            Show();
        }

        #region State

        private void Seed(VideoExportSettings settings)
        {
            var resolution = Array.IndexOf(Resolutions, new Vector2Int(settings.Width, settings.Height));
            _resolution.index = resolution < 0 ? Resolutions.Length : resolution;
            _width.SetValueWithoutNotify(settings.Width);
            _height.SetValueWithoutNotify(settings.Height);

            var fps = Array.IndexOf(FrameRates, settings.Fps);
            _fpsPreset.index = fps < 0 ? FrameRates.Length : fps;
            _fps.SetValueWithoutNotify(settings.Fps);

            _range.index = (int)VideoExportRange.WholeLevel;
            _start.SetValueWithoutNotify(FrameRules.MinFrame);
            _end.SetValueWithoutNotify(FrameRules.EndBoundaryOf(_gameData.Level.Settings.FrameDuration));

            _quality.index = Mathf.Clamp((int)settings.Quality, 0, _quality.choices.Count - 1);
            _fullChroma.SetValueWithoutNotify(settings.FullChroma);
            _seed.SetValueWithoutNotify(settings.Seed);
            _preroll.SetValueWithoutNotify(settings.PrerollSeconds);
            _botChoices.SetValueWithoutNotify(Array.IndexOf(Bots, settings.BotKind) < 0
                ? BotKind.Reflex
                : settings.BotKind);
            _postProcessing.SetValueWithoutNotify(settings.PostProcessing);
            _effects.SetValueWithoutNotify(settings.Effects);
            _audio.SetValueWithoutNotify(settings.Audio);
            _engineAudio.SetValueWithoutNotify(settings.EngineAudio);
            _soundAfterFrames.SetValueWithoutNotify(settings.SoundAfterFrames);

            _pendingPresetId = settings.PresetId;
        }

        private VideoExportSettings Read()
        {
            var settings = VideoExportSettings.Default;
            settings.Width = _width.value;
            settings.Height = _height.value;
            settings.Fps = _fps.value;
            settings.Range = (VideoExportRange)Mathf.Max(0, _range.index);
            settings.StartFrame = _start.value;
            settings.EndBoundary = _end.value;
            settings.Quality = (VideoQuality)Mathf.Max(0, _quality.index);
            settings.FullChroma = _fullChroma.value;
            settings.Seed = _seed.value;
            settings.PrerollSeconds = _preroll.value;
            settings.BotKind = _botChoices.Value.Value;
            settings.PostProcessing = _postProcessing.value;
            settings.Effects = _effects.value;
            settings.Audio = _audio.value || SelectedPreset.IsAudioOnly;
            settings.EngineAudio = _engineAudio.value;
            settings.SoundAfterFrames = _soundAfterFrames.value;
            settings.PresetId = SelectedPreset.IsValid ? SelectedPreset.Id : _pendingPresetId;
            return settings;
        }

        private VideoPreset SelectedPreset =>
            _codec.index >= 0 && _codec.index < _codecs.Count ? _codecs[_codec.index] : default;

        private bool CanRun() => _probe.Current.IsOk && !_service.IsRunning && SelectedPreset.IsValid &&
                                 Read().TryValidate(out _);

        #endregion

        #region ffmpeg

        private void OnProbeChanged()
        {
            var result = _probe.Current;
            var previous = SelectedPreset.IsValid ? SelectedPreset.Id : _pendingPresetId;

            _presets = new List<VideoPreset>(result.Presets);
            _containers.Clear();
            foreach (var preset in _presets)
                if (!_containers.Contains(preset.Container))
                    _containers.Add(preset.Container);

            var names = new List<string>();
            foreach (var container in _containers) names.Add(_loc.Get(ContainerKeys[container]));
            _container.choices = names;

            var match = _presets.FindIndex(p => p.Id == previous);
            var chosen = match >= 0 ? _presets[match].Container : null;
            _container.SetValueWithoutNotify(_containers.Count == 0 ? null : names[Mathf.Max(0, _containers.IndexOf(chosen))]);
            RebuildCodecs(previous);

            RefreshStatus();
            RefreshEnabled();
            RefreshOutput();
        }

        private void RefreshStatus()
        {
            var result = _probe.Current;
            _status.text = result.Status switch
            {
                FfmpegStatus.Checking => _loc.Get(CheckingKey),
                FfmpegStatus.Unsupported => _loc.Get(UnsupportedKey),
                FfmpegStatus.NotFound when result.IsManual => _loc.Get(ManualMissingKey, result.Path),
                FfmpegStatus.NotFound => _loc.Get(NotFoundKey),
                FfmpegStatus.Failed => _loc.Get(FailedKey, result.ErrorText ?? string.Empty),
                FfmpegStatus.TooOld => _loc.Get(TooOldKey, result.Version.Display,
                    FfmpegRules.MinMajor + "." + FfmpegRules.MinMinor),
                FfmpegStatus.Ok when result.Version.IsDevBuild => _loc.Get(DevKey, result.Version.Display),
                _ => _loc.Get(OkKey, result.Version.Display),
            };

            _ffmpegCard.EnableInClassList(CardOkClass, result.Status == FfmpegStatus.Ok);
            _ffmpegCard.EnableInClassList(CardWarningClass, result.Status == FfmpegStatus.TooOld);
            _ffmpegCard.EnableInClassList(CardErrorClass,
                result.Status is FfmpegStatus.NotFound or FfmpegStatus.Failed or FfmpegStatus.Unsupported);

            var hasPath = !string.IsNullOrEmpty(result.Path);
            _ffmpegPath.text = hasPath ? _loc.Get(PathKey, result.Path) : string.Empty;
            _ffmpegPath.style.display = hasPath ? DisplayStyle.Flex : DisplayStyle.None;

            var showSearched = result.Status == FfmpegStatus.NotFound && !result.IsManual && result.Searched.Count > 0;
            _searched.text = showSearched ? _loc.Get(SearchedKey, string.Join("\n", result.Searched)) : string.Empty;
            _searched.style.display = showSearched ? DisplayStyle.Flex : DisplayStyle.None;

            _autoFfmpeg.style.display = string.IsNullOrEmpty(_probe.ManualPath) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private async UniTaskVoid ChooseFfmpeg()
        {
            var extension = Application.platform == RuntimePlatform.WindowsPlayer ||
                            Application.platform == RuntimePlatform.WindowsEditor
                ? "exe"
                : string.Empty;
            var path = await _fileSystem.OpenFileAsync(_loc.Get(ChooseFfmpegKey), extension);
            if (string.IsNullOrEmpty(path)) return;
            await _probe.SetManualPathAsync(path);
        }

        #endregion

        #region Parameters

        // The codecs of the chosen container, keeping the given format if it is among them.
        private void RebuildCodecs(string keepId)
        {
            _codecs.Clear();
            var index = _container.index;
            if (index >= 0 && index < _containers.Count)
                foreach (var preset in _presets)
                    if (preset.Container == _containers[index])
                        _codecs.Add(preset);

            var names = new List<string>();
            foreach (var preset in _codecs) names.Add(_loc.Get(CodecKeys[preset.Codec]));
            _codec.choices = names;
            var keep = _codecs.FindIndex(p => p.Id == keepId);
            _codec.SetValueWithoutNotify(_codecs.Count == 0 ? null : names[Mathf.Max(0, keep)]);
        }

        private void OnPresetChanged()
        {
            RefreshEnabled();
            RefreshOutput();
        }

        // What the chosen pair produces, read-only: the sound it carries and the file it ends up as.
        private void RefreshFormatInfo(in VideoPreset preset)
        {
            if (!preset.IsValid)
            {
                _formatInfo.text = string.Empty;
                return;
            }

            var sound = preset.IsAudioOnly || (_audio.value && preset.CarriesAudio) ? preset.AudioKey : NoAudioKey;
            var result = preset.IsSequence
                ? _loc.Get(ResultSequenceKey, preset.Extension)
                : _loc.Get(ResultFileKey, preset.Extension);
            _formatInfo.text = _loc.Get(FormatInfoKey, _loc.Get(sound), result);
        }

        private void OnResolutionChanged()
        {
            var index = _resolution.index;
            if (index >= 0 && index < Resolutions.Length)
            {
                _width.SetValueWithoutNotify(Resolutions[index].x);
                _height.SetValueWithoutNotify(Resolutions[index].y);
            }

            RefreshEnabled();
        }

        private void OnFpsPresetChanged()
        {
            var index = _fpsPreset.index;
            if (index >= 0 && index < FrameRates.Length) _fps.SetValueWithoutNotify(FrameRates[index]);
            RefreshEnabled();
        }

        private void RefreshEnabled()
        {
            var running = _service.IsRunning;
            var ready = _probe.Current.IsOk && !running;
            var preset = SelectedPreset;

            _parameters.SetEnabled(ready);
            _outputSection.SetEnabled(ready);
            _chooseFfmpeg.SetEnabled(!running);
            _autoFfmpeg.SetEnabled(!running);
            _checkFfmpeg.SetEnabled(!running);

            // A second line appears only for the choice that needs one.
            var customSize = _resolution.index >= Resolutions.Length;
            Display(_widthRow, customSize);
            Display(_heightRow, customSize);
            Display(_fpsRow, _fpsPreset.index >= FrameRates.Length);
            var customRange = _range.index == (int)VideoExportRange.Custom;
            Display(_startRow, customRange);
            Display(_endRow, customRange);

            Display(_qualityRow, !preset.IsValid || preset.SupportsQuality);
            Display(_fullChromaRow, preset.IsValid && preset.SupportsFullChroma);
            Display(_codecRow, _codecs.Count > 1);

            // Sound alone renders nothing, so nothing about the picture applies; an animation has no
            // sound, so nothing about the sound does.
            var pictures = !preset.IsAudioOnly;
            Display(_resolution.parent, pictures);
            Display(_fpsPreset.parent, pictures);
            if (!pictures)
            {
                Display(_widthRow, false);
                Display(_heightRow, false);
                Display(_fpsRow, false);
                Display(_fullChromaRow, false);
            }

            Display(_preroll.parent, pictures);
            Display(_bot.parent, pictures);
            Display(_postProcessing.parent, pictures);
            Display(_effects.parent, pictures);
            Display(_audio.parent, pictures && preset.CarriesAudio);

            // The engine's mix exists only while frames render, so a sound-only export always mixes
            // offline - and only an offline mix leaves the effects out.
            var engineMix = pictures && preset.CarriesAudio && _audio.value && _engineAudio.value;
            Display(_engineAudio.parent, pictures && preset.CarriesAudio && _audio.value);
            Display(_soundAfterFrames.parent, engineMix);
            RefreshFormatInfo(preset);

            var sound = preset.IsAudioOnly || (_audio.value && preset.CarriesAudio);
            Display(_dspWarning, sound && !engineMix && HasDspEffects());
            Display(_outputFolder, _fileSystem.CanRevealFolder);

            // Running: the preview takes the window. After a run: the parameters come back, with the
            // frozen last frame, both timelines and the result line under them.
            Display(_content, !running);
            Display(_running, running || _lastProgress.IsFinal);
            _running.EnableInClassList(CompactClass, !running);
            Display(_preview, running || _frozen != null);

            Display(_run, !running);
            Display(_stop, running);
            _cancel.SetEnabled(!running);
            _close.SetEnabled(!running);

            _runBusy.Refresh();
        }

        // Every row's caption is its own Label beside the control, named after it (see EditorStyle.uss,
        // the three columns), so the control itself carries no label.
        private void Caption(VisualElement control, string key) =>
            Root.Q<Label>(control.name + "-label").text = _loc.Get(key);

        private static void Display(VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        // The offline mix leaves a track's DSP effects out (OfflineAudioMixer), so the author is told
        // before rendering rather than after listening.
        private bool HasDspEffects()
        {
            var tracks = _gameData.Level?.Audio?.Tracks;
            if (tracks == null) return false;
            foreach (var track in tracks.Values)
                if (track?.Effects != null && track.Effects.Active)
                    return true;
            return false;
        }

        #endregion

        #region Output

        private string OutputPath => _customOutput ?? _service.DefaultOutput(SelectedPreset);

        private void RefreshOutput()
        {
            var path = OutputPath;
            _outputPath.text = _loc.Get(OutputKey, string.IsNullOrEmpty(path) ? "-" : path);
            Display(_outputReset, _customOutput != null);
        }

        private async UniTaskVoid ChooseOutput()
        {
            var preset = SelectedPreset;
            var fallback = _service.DefaultOutput(preset);
            if (!preset.IsValid || fallback == null) return;

            string chosen;
            if (preset.IsSequence)
            {
                var folder = await _fileSystem.PickFolderAsync(_loc.Get(OutputChooseKey));
                chosen = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, Path.GetFileName(fallback));
            }
            else
            {
                chosen = await _fileSystem.SaveFileAsync(_loc.Get(OutputChooseKey),
                    Path.GetFileNameWithoutExtension(fallback), preset.Extension);
            }

            if (string.IsNullOrEmpty(chosen)) return;
            _customOutput = chosen;
            RefreshOutput();
        }

        private void OpenRecordingsFolder()
        {
            var target = _service.LastOutput != null && _lastProgress.Stage == VideoExportStage.Done
                ? (_customOutput != null ? Path.GetDirectoryName(_service.LastOutput) : _service.LevelRecordingsFolder)
                : _service.LevelRecordingsFolder;
            if (string.IsNullOrEmpty(target)) return;

            try
            {
                Directory.CreateDirectory(target);
            }
            catch (Exception)
            {
                return;
            }

            _fileSystem.OpenFolder(target);
        }

        #endregion

        #region Run

        private void Run()
        {
            if (_busy.IsBusy || _service.IsRunning || !CanRun()) return;
            RunAsync(Read(), _customOutput).Forget();
        }

        private async UniTaskVoid RunAsync(VideoExportSettings settings, string output)
        {
            _lastProgress = default;
            ShowPreview(null);
            ReleaseFrozen();
            _previewNote.text = Capitalized(_loc.Get(StagePreparingKey));
            _progress.SetValueWithoutNotify(0f);
            _framesValue.text = string.Empty;
            Display(_soundTrack, false);
            _progressText.text = string.Empty;
            _progressText.EnableInClassList(ResultOkClass, false);
            _progressText.EnableInClassList(ResultErrorClass, false);

            var task = _service.RunAsync(settings, output);
            RefreshEnabled();

            await task;
            // The capture is gone by now; only the frozen copy may stay on screen.
            if (_shownFrames != _frozen) ShowPreview(_frozen);
            _customOutput = null;
            RefreshOutput();
            RefreshEnabled();
        }

        private void OnProgress(VideoExportProgress progress)
        {
            _lastProgress = progress;

            // Frames exist only while rendering. The first report after that freezes the last one,
            // while the capture still holds it; before any frame the note says what is happening.
            var rendering = progress.Stage == VideoExportStage.Rendering && _service.Preview is RenderTexture;
            if (rendering)
            {
                ShowPreview(_service.Preview);
            }
            else
            {
                if (_shownFrames is RenderTexture live && live != _frozen) Freeze(live);
                ShowPreview(_frozen);
                _previewNote.text = Capitalized(_loc.Get(StageKey(progress.Stage)));
            }

            _progress.highValue = Mathf.Max(1, progress.FrameCount);
            _progress.SetValueWithoutNotify(progress.Frame);
            _framesValue.text = progress.FrameCount > 0 ? progress.Frame + " / " + progress.FrameCount : string.Empty;

            Display(_soundTrack, progress.HasSound);
            if (progress.HasSound)
            {
                _soundProgress.highValue = 1f;
                _soundProgress.SetValueWithoutNotify(progress.Sound);
                _soundValue.text = Mathf.FloorToInt(progress.Sound * 100f) + "%";
            }

            string text;
            if (progress.Stage == VideoExportStage.Baking)
            {
                var percent = progress.FrameCount > 0 ? 100 * progress.Frame / progress.FrameCount : 0;
                text = _loc.Get(BakingProgressKey, percent, FormatSeconds(progress.ElapsedSeconds));
            }
            else if (progress.Stage == VideoExportStage.RecordingSound)
            {
                text = _loc.Get(SoundProgressKey, Mathf.FloorToInt(Mathf.Max(0f, progress.Sound) * 100f),
                    FormatSeconds(progress.ElapsedSeconds));
            }
            else
            {
                text = _loc.Get(ProgressKey, progress.Frame, progress.FrameCount, _loc.Get(StageKey(progress.Stage)),
                    FormatSeconds(progress.ElapsedSeconds), FormatSeconds(Remaining(progress)));
            }

            if (!string.IsNullOrEmpty(progress.ErrorText)) text += "\n" + progress.ErrorText;
            _progressText.text = text;
            _progressText.EnableInClassList(ResultOkClass, progress.Stage == VideoExportStage.Done);
            _progressText.EnableInClassList(ResultErrorClass,
                progress.Stage is VideoExportStage.Failed or VideoExportStage.Cancelled);

            if (progress.IsFinal || progress.Stage == VideoExportStage.Preparing) RefreshEnabled();
        }

        // Null shows the note instead of a frame.
        private void ShowPreview(Texture frames)
        {
            if (frames == _shownFrames) return;
            _shownFrames = frames;

            _preview.style.backgroundImage = frames is RenderTexture texture
                ? new StyleBackground(Background.FromRenderTexture(texture))
                : new StyleBackground(StyleKeyword.None);
            Display(_previewNote, frames == null);
        }

        // The capture's last frame, copied into a texture the window owns - see the header.
        private void Freeze(RenderTexture live)
        {
            if (_frozen == null || _frozen.width != live.width || _frozen.height != live.height ||
                _frozen.graphicsFormat != live.graphicsFormat)
            {
                ReleaseFrozen();
                _frozen = new RenderTexture(live.width, live.height, 0, live.graphicsFormat)
                    { name = "BH Video Export Frozen Frame" };
                _frozen.Create();
            }

            Graphics.Blit(live, _frozen);
        }

        private void ReleaseFrozen()
        {
            if (_frozen == null) return;
            if (_shownFrames == _frozen) ShowPreview(null);
            _frozen.Release();
            UnityEngine.Object.Destroy(_frozen);
            _frozen = null;
        }

        private static string Capitalized(string text) =>
            string.IsNullOrEmpty(text)
                ? text
                : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1);

        private static double Remaining(VideoExportProgress progress)
        {
            if (progress.Frame <= 0 || progress.FrameCount <= 0 || progress.IsFinal) return 0d;
            return progress.ElapsedSeconds / progress.Frame * (progress.FrameCount - progress.Frame);
        }

        private static string FormatSeconds(double seconds)
        {
            var span = TimeSpan.FromSeconds(Math.Max(0d, seconds));
            return span.TotalHours >= 1 ? span.ToString(@"h\:mm\:ss") : span.ToString(@"m\:ss");
        }

        private static string StageKey(VideoExportStage stage) => stage switch
        {
            VideoExportStage.Preparing => StagePreparingKey,
            VideoExportStage.Baking => StageBakingKey,
            VideoExportStage.RecordingSound => StageSoundKey,
            VideoExportStage.Preroll => StagePrerollKey,
            VideoExportStage.Rendering => StageRenderingKey,
            VideoExportStage.Encoding => StageEncodingKey,
            VideoExportStage.Muxing => StageMuxingKey,
            VideoExportStage.Done => StageDoneKey,
            VideoExportStage.Failed => StageFailedKey,
            _ => StageCancelledKey,
        };

        private void TryHide()
        {
            if (_service.IsRunning) return;
            Hide();
        }

        #endregion

        private void RefreshTexts()
        {
            _title.text = _loc.Get(TitleKey);
            _chooseFfmpeg.text = _loc.Get(ChooseFfmpegKey);
            _autoFfmpeg.text = _loc.Get(AutoKey);
            _checkFfmpeg.text = _loc.Get(CheckKey);
            _helpFfmpeg.text = _loc.Get(HelpKey);

            Caption(_container, ContainerKey);
            Caption(_codec, CodecKey);
            _runningWarning.text = _loc.Get(RunningWarningKey);
            Caption(_resolution, ResolutionKey);
            Caption(_width, WidthKey);
            Caption(_height, HeightKey);
            Caption(_fpsPreset, FpsKey);
            Caption(_fps, FpsCustomKey);
            Caption(_range, RangeKey);
            Caption(_start, StartKey);
            Caption(_end, EndKey);
            Caption(_quality, QualityKey);
            Caption(_fullChroma, FullChromaKey);
            Caption(_seed, SeedKey);
            Caption(_preroll, PrerollKey);
            Caption(_bot, BotKey);
            Caption(_postProcessing, PostProcessingKey);
            Caption(_effects, EffectsKey);
            Caption(_audio, AudioKey);
            Caption(_engineAudio, EngineAudioKey);
            Caption(_soundAfterFrames, SoundAfterFramesKey);
            _framesTrackLabel.text = _loc.Get(TrackFramesKey);
            _soundTrackLabel.text = _loc.Get(TrackSoundKey);
            _dspWarning.text = _loc.Get(DspWarningKey);
            _outputChoose.text = _loc.Get(OutputChooseKey);
            _outputReset.text = _loc.Get(OutputResetKey);
            _outputFolder.text = _loc.Get(OutputFolderKey);
            _run.text = _loc.Get(RunKey);
            _stop.text = _loc.Get(StopKey);
            _cancel.text = _loc.Get(CloseKey);

            var resolution = _resolution.index;
            var resolutions = new List<string>();
            foreach (var size in Resolutions) resolutions.Add(size.x + " x " + size.y);
            resolutions.Add(_loc.Get(CustomKey));
            _resolution.choices = resolutions;
            _resolution.index = resolution < 0 ? 1 : resolution;

            var fps = _fpsPreset.index;
            var rates = new List<string>();
            foreach (var rate in FrameRates) rates.Add(rate.ToString());
            rates.Add(_loc.Get(CustomKey));
            _fpsPreset.choices = rates;
            _fpsPreset.index = fps < 0 ? DefaultFrameRateIndex : fps;

            var range = _range.index;
            _range.choices = new List<string>
                { _loc.Get(RangeWholeKey), _loc.Get(RangeLoopKey), _loc.Get(RangeCustomKey) };
            _range.index = range < 0 ? 0 : range;

            var quality = _quality.index;
            _quality.choices = new List<string>
            {
                _loc.Get(DraftKey), _loc.Get(StandardKey), _loc.Get(HighKey), _loc.Get(LosslessKey),
            };
            _quality.index = quality < 0 ? (int)VideoQuality.High : quality;

            OnProbeChanged();
        }
    }
}