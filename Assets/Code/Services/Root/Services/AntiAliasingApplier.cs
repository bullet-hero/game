using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.Shared.Logging;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BH.Services.Root.Services
{
    // Three owners: sample count and HDR sit on the shared URP asset (survives exiting Play mode, so a
    // restore is owed), the method on the camera. Why MSAA/FXAA/none per platform and why priming
    // stays off: Docs/Architecture/ENGINE_SETTINGS.md "Anti-aliasing is authored as a setting".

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

            // A Msaa type with a None count is legal (hand-edited file): one sample, and the model is
            // never rewritten to say so.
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

        // FXAA rides the camera's post-processing flag, which PostProcessingProvider mirrors off the
        // level every frame - the pass has to be kept alive too (one UberPost pass).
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