using System;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.VideoExport.Models
{
    /// <summary> Everything the author chose in the export window. Plain public fields, because the
    /// machine-local settings file persists it as is (minus the range, which is per level). </summary>
    public struct VideoExportSettings
    {
        public const int MinSize = 16;
        public const int MaxSize = 7680;
        public const int MinFps = 1;
        public const int MaxFps = 240;
        public const float MaxPrerollSeconds = 10f;

        /// <summary> The simulation never steps coarser than this, whatever the video's frame rate:
        /// below it each output frame is simulated in several equal substeps (<see cref="SubstepsFor"/>),
        /// so a 24 fps video plays the bot at the step the game plays it at. </summary>
        public const int MinSimulationRate = 60;

        public const string ErrorSizeKey = "editor_video-export_error_size";
        public const string ErrorFpsKey = "editor_video-export_error_fps";
        public const string ErrorPrerollKey = "editor_video-export_error_preroll";
        public const string ErrorRangeKey = "editor_video-export_error_range";

        public int Width;
        public int Height;
        public int Fps;
        public VideoExportRange Range;

        /// <summary> First level frame rendered, used when <see cref="Range"/> is Custom. </summary>
        public int StartFrame;

        /// <summary> End boundary (exclusive) in level frames, used when <see cref="Range"/> is Custom. </summary>
        public int EndBoundary;

        /// <summary> <see cref="LevelRules.NullSeed"/> resolves the seed as the editor already does. </summary>
        public int Seed;

        // NAMED BotKind, NOT Bot: a local.json written before the choice existed holds "Bot": false,
        // and reading that into this field would turn the new default off for everyone who tried the
        // first build. A new name is simply absent there, so the default applies.

        /// <summary> Who plays the level in the video: nobody, the reflex bot or the warm bot. </summary>
        public BotKind BotKind;
        public bool PostProcessing;
        public bool Effects;
        public bool Audio;

        /// <summary> When the level has active track effects, record the engine's own mix in real
        /// time (EngineAudioPass), effects included, rather than re-mixing the tracks offline without
        /// them. </summary>
        public bool EngineAudio;

        /// <summary> Record that sound after the last frame instead of while the frames render. Slower
        /// by the range's length; for a level heavy enough that the parallel recording stutters. </summary>
        public bool SoundAfterFrames;
        public float PrerollSeconds;
        public string PresetId;
        public VideoQuality Quality;
        public bool FullChroma;

        /// <summary> 1080p60 H.264 at High, the whole level, the reflex bot playing, everything on. </summary>
        public static VideoExportSettings Default => new()
        {
            Width = 1920,
            Height = 1080,
            Fps = 60,
            Range = VideoExportRange.WholeLevel,
            StartFrame = FrameRules.MinFrame,
            EndBoundary = FrameRules.MinFrame + 1,
            Seed = LevelRules.NullSeed,
            BotKind = BotKind.Reflex,
            PostProcessing = true,
            Effects = true,
            Audio = true,
            EngineAudio = true,
            SoundAfterFrames = false,
            PrerollSeconds = 2f,
            PresetId = "h264_mp4",
            Quality = VideoQuality.High,
            FullChroma = false,
        };

        /// <summary> Engine frames per output frame, so the simulation steps at
        /// <see cref="MinSimulationRate"/> or finer. 1 at 60 fps and above. </summary>
        public static int SubstepsFor(int fps) =>
            fps <= 0 ? 1 : Math.Max(1, (MinSimulationRate + fps - 1) / fps);

        /// <summary> Whether these settings can be rendered; otherwise the localization key saying
        /// why. Sizes must be even, since every 4:2:0 encoder rejects an odd one. </summary>
        public readonly bool TryValidate(out string errorKey)
        {
            if (Width < MinSize || Width > MaxSize || Height < MinSize || Height > MaxSize ||
                Width % 2 != 0 || Height % 2 != 0)
            {
                errorKey = ErrorSizeKey;
                return false;
            }

            if (Fps < MinFps || Fps > MaxFps)
            {
                errorKey = ErrorFpsKey;
                return false;
            }

            if (PrerollSeconds < 0f || PrerollSeconds > MaxPrerollSeconds || float.IsNaN(PrerollSeconds))
            {
                errorKey = ErrorPrerollKey;
                return false;
            }

            if (Range == VideoExportRange.Custom && (StartFrame < FrameRules.MinFrame || StartFrame >= EndBoundary))
            {
                errorKey = ErrorRangeKey;
                return false;
            }

            errorKey = null;
            return true;
        }
    }
}
