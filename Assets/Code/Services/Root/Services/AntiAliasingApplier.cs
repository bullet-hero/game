using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.Shared.Logging;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BH.Services.Root.Services
{
    // Why this is one service rather than three writes inside SettingsApplier: the anti-aliasing
    // decision lands on THREE different owners - the sample count and the HDR switch on the shared
    // UniversalRenderPipelineAsset, the method on the camera - and two of those are a project asset
    // whose mutation survives exiting Play mode in the Editor. Whoever writes them owes a restore,
    // and that bookkeeping is the whole reason the type exists (RenderScaleUtils' header states the
    // same contract for the render scale).
    //
    // Why MSAA is the DESKTOP default rather than FXAA: every shape in this game is real geometry, so
    // the edges that alias are the ones multisampling resolves, at full sharpness. A PHONE defaults
    // to none at all instead, because the level renders offscreen and MSAA there multisamples the
    // whole frame, while FXAA keeps the post-processing pass alive on every level - see
    // `GameSavesFlow.ApplyPlatformGraphics` for the measurement. FXAA stays offered because its cost is one full-screen pass regardless of how
    // much the level overdraws, while MSAA's grows with transparent overdraw - which is the trade a
    // weak phone running a 1000-shape menu actually faces.
    //
    // Depth priming is NOT a consideration here even though URP disables it under MSAA: this
    // project measured priming as a LOSS on its own content and keeps it off unconditionally.

    /// <summary> Applies the player's anti-aliasing/HDR choice to URP and to the game camera, and
    /// restores whatever the project's own assets said when the session ends. </summary>
    public class AntiAliasingApplier
    {
        private readonly LevelPlayer _player;
        private readonly UniversalAdditionalCameraData _cameraData;

        private bool _captured;
        private int _msaaBefore;
        private bool _hdrBefore;
        private AntialiasingMode _cameraModeBefore;

        public AntiAliasingApplier(Camera camera, LevelPlayer player)
        {
            _player = player;

            // Optional on purpose, same as PostProcessingProvider: an ad-hoc test scene with no game
            // camera still gets a working applier, it just leaves the camera's own method alone.
            _cameraData = camera == null ? null : camera.GetUniversalAdditionalCameraData();
        }

        /// <summary> Writes the settings out. Safe to call every time settings change - each of the
        /// three writes compares first, since URP rebuilds its render targets on a sample count or
        /// HDR change. </summary>
        public void Apply(AntiAliasingGraphicsSettings settings)
        {
            if (settings == null) return;
            Capture();

            // A Msaa type with a None count is legal data (the UI cannot produce it, a hand-edited
            // file can) and means one sample per pixel, i.e. exactly what None means. Nothing here
            // rewrites the model to say so - a setting the player never touched must read back the
            // way they left it.
            var sampleCount = settings.Type == AntiAliasingType.Msaa
                ? (int)settings.MSAA
                : 1;
            var fxaa = settings.Type == AntiAliasingType.Fxaa;

            ApplyMsaa(sampleCount);
            ApplyHdr(settings.HDR);
            ApplyCameraMode(fxaa);
        }

        /// <summary> Puts back what the project's own assets held before the first
        /// <see cref="Apply"/>, so an Editor session never leaves them mutated. </summary>
        public void Restore()
        {
            if (!_captured) return;

            AntiAliasingUtils.TrySetMsaaSampleCount(_msaaBefore);
            AntiAliasingUtils.TrySetHdr(_hdrBefore);
            if (_cameraData != null) _cameraData.antialiasing = _cameraModeBefore;
            _player.PostProcessingCameraPassRequired = false;

            _captured = false;
        }

        // Read once, before anything is written - a second capture would record this service's own
        // last write as if the project had authored it.
        private void Capture()
        {
            if (_captured) return;

            AntiAliasingUtils.TryGetMsaaSampleCount(out _msaaBefore);
            AntiAliasingUtils.TryGetHdr(out _hdrBefore);
            _cameraModeBefore = _cameraData == null ? AntialiasingMode.None : _cameraData.antialiasing;

            _captured = true;
        }

        private void ApplyMsaa(int sampleCount)
        {
            sampleCount = AntiAliasingUtils.SnapSampleCount(sampleCount);
            if (!AntiAliasingUtils.TryGetMsaaSampleCount(out var current) || current == sampleCount) return;
            if (!AntiAliasingUtils.TrySetMsaaSampleCount(sampleCount)) return;

            BHLogger.Log<AntiAliasingApplier>($"Set MSAA samples: {sampleCount}");
        }

        private void ApplyHdr(bool hdr)
        {
            if (!AntiAliasingUtils.TryGetHdr(out var current) || current == hdr) return;
            if (!AntiAliasingUtils.TrySetHdr(hdr)) return;

            BHLogger.Log<AntiAliasingApplier>($"Set HDR: {hdr}");
        }

        // FXAA is scheduled by the camera's own post-processing flag, which PostProcessingProvider
        // mirrors off the level's data every frame - so asking for the method is not enough, the
        // pass it rides in has to be kept alive too. Costs one UberPost pass on a level that
        // authored post-processing off, which is what FXAA is.
        private void ApplyCameraMode(bool fxaa)
        {
            _player.PostProcessingCameraPassRequired = fxaa;

            if (_cameraData == null) return;

            var mode = fxaa ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
            if (_cameraData.antialiasing == mode) return;

            _cameraData.antialiasing = mode;
            BHLogger.Log<AntiAliasingApplier>($"Set camera anti-aliasing: {mode}");
        }
    }
}