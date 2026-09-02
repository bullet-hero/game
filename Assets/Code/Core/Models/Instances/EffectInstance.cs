using BH.SDK.Models.Primitives;
using BH.Shared.Primitives;

namespace BH.Core.Models.Instances
{
    public struct EffectInstance
    {
        public EffectId EffectId;
        public FixedBitArray64 UpdateMask;
        public float SpawnRealTime;
        public bool UseSpawnRealTime;

        public static readonly EffectInstance Default = new()
        {
            EffectId = EffectId.Null,
            UpdateMask = FixedBitArray64.ConstNone,
            SpawnRealTime = 0f,
            UseSpawnRealTime = false,
        };
        
        public static EffectInstance Get(EffectId effectId) => new()
        {
            EffectId = effectId,
            UpdateMask = FixedBitArray64.ConstNone,
            SpawnRealTime = 0f,
            UseSpawnRealTime = false,
        };
        public static EffectInstance Get(EffectId effectId, FixedBitArray64 updateMask) => new()
        {
            EffectId = effectId,
            UpdateMask = updateMask,
            SpawnRealTime = 0f,
            UseSpawnRealTime = false,
        };
        
        public static EffectInstance GetInframe(EffectId effectId, TimeData timeData) => new()
        {
            EffectId = effectId,
            UpdateMask = FixedBitArray64.ConstNone,
            SpawnRealTime = timeData.Time,
            UseSpawnRealTime = true,
        };
        public static EffectInstance GetInframe(EffectId effectId, FixedBitArray64 updateMask, TimeData timeData) => new()
        {
            EffectId = effectId,
            UpdateMask = updateMask,
            SpawnRealTime = timeData.Time,
            UseSpawnRealTime = true,
        };
    }
}