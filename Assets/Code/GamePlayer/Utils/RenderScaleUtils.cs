using BH.Shared.Logging;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BH.GamePlayer.Utils
{
    // Writes go to the live UniversalRenderPipelineAsset (a shared project asset): in the Editor the change
    // survives Play mode, so every caller pairs TrySet with a restore, LevelPlayerSettings owns the authored
    // value, and nothing marks the asset dirty.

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

        // THE TWO SCALES COMPOSE: LevelPlayerSettings authors what a class of device can take,
        // UserSettings.Graphics.Display.RenderScale is the player's wish on top. Multiplying keeps both
        // meaningful and the player default of 1.0 neutral; min or either-wins makes one a lie somewhere.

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
