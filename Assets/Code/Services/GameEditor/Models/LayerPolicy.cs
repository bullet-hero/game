using BH.SDK.Rules;
using BH.Shared.Collections;

namespace BH.Services.GameEditor.Models
{
    public struct LayerPolicy : INativePoolPolicy<float>
    {
        public float NextLayer;

        public static LayerPolicy DefaultSelection => new() { NextLayer = ValueRules.MinLayerSelection };
        public static LayerPolicy DefaultColliders => new() { NextLayer = ValueRules.MinLayerColliders };
        public static LayerPolicy DefaultBotDebug => new() { NextLayer = ValueRules.MinLayerBotDebug };
        public static LayerPolicy DefaultGizmos => new() { NextLayer = ValueRules.MinLayerGizmos };

        public float Create()
        {
            var layer = NextLayer;
            NextLayer += ValueRules.MinLayerDelta;
            return layer;
        }
        public void OnGet(ref float value) { }
        public void OnRelease(ref float value) { }
        public void OnDestroy(ref float value) { }
    }
}