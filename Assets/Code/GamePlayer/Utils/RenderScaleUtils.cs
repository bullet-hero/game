using BH.Shared.Logging;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BH.GamePlayer.Utils
{
    // Writes go to the live UniversalRenderPipelineAsset instance, which is a shared project asset.
    // In a player build that is harmless (the asset is a runtime-only copy), but in the Editor the
    // change survives exiting Play mode until the next domain reload - which is why every caller
    // must pair TrySet with a restore, and why LevelPlayerSettings owns the authored value instead
    // of the asset itself. Nothing here marks the asset dirty, so the change never reaches disk.

    /// <summary> Reads and writes the active render pipeline's render scale. Both methods are a
    /// no-op returning false when the active pipeline is not URP, so callers need no guard. </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class RenderScaleUtils
    {
        /// <summary> Current render scale of the active URP asset, 1 when there is none. </summary>
        public static bool TryGet(out float renderScale)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
            {
                renderScale = asset.renderScale;
                return true;
            }

            renderScale = 1f;
            return false;
        }

        // THE TWO SCALES COMPOSE, THEY DO NOT COMPETE, and this is the one place that says so.
        // LevelPlayerSettings authors what a CLASS OF DEVICE can take - a phone lower than a desktop
        // - while UserSettings.Graphics.Display.RenderScale is what the player wants on top of that.
        // Multiplying keeps both meaningful and makes the shipped player default of 1.0 change
        // nothing at all, which is what let the player-facing control ship without re-tuning either
        // platform. Taking the smaller of the two, or letting either win outright, would have made
        // one of them a lie on some device.

        /// <summary> The device's authored scale and the player's own, composed and clamped into the
        /// range URP accepts. </summary>
        public static float Compose(float device, float player)
            => Mathf.Clamp(device * player,
                LevelPlayerSettings.MinRenderScale, LevelPlayerSettings.MaxRenderScale);

        /// <summary> Writes the render scale, clamped into the range URP itself accepts. </summary>
        public static bool TrySet(float renderScale)
        {
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset)
            {
                BHLogger.LogWarning("Active render pipeline is not URP, render scale left untouched",
                    null, nameof(RenderScaleUtils));
                return false;
            }

            asset.renderScale = Mathf.Clamp(renderScale,
                LevelPlayerSettings.MinRenderScale, LevelPlayerSettings.MaxRenderScale);
            return true;
        }
    }
}
