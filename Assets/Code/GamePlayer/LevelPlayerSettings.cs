using System;
using BH.GamePlayer.Models;
using UnityEngine;

namespace BH.GamePlayer
{
    [CreateAssetMenu(menuName = "Game/Player/" + nameof(LevelPlayerSettings),
        fileName = nameof(LevelPlayerSettings))]
    public class LevelPlayerSettings : ScriptableObject
    {
        public const float MinRenderScale = 0.1f;
        public const float MaxRenderScale = 2f;

        [Header("Limits")]
        [SerializeField] private LevelCapacityProfile _desktop = new();
        [SerializeField] private LevelCapacityProfile _mobile = new();

        [SerializeField] private int _maxChildInherit = 16;
        public int MaxChildInherit => _maxChildInherit;

        [Header("Graphics")]
        [SerializeField, Range(MinRenderScale, MaxRenderScale)] private float _desktopRenderScale = 1f;
        [SerializeField, Range(MinRenderScale, MaxRenderScale)] private float _mobileRenderScale = 1f;

        [NonSerialized] private bool _maximumResolved;
        [NonSerialized] private FrameCapacities _maximum;
        [NonSerialized] private LevelCapacityProfile _fallbackProfile;

        // A profile can be missing entirely on an asset saved before these fields existed -
        // LevelCapacityProfile's own fallbacks cover the "present but unconfigured" case, see its
        // comments.
        public LevelCapacityProfile Profile
        {
            get
            {
                var profile = Application.isMobilePlatform ? _mobile : _desktop;
                if (profile != null) return profile;
                
                _fallbackProfile ??= new LevelCapacityProfile();
                return _fallbackProfile;
            }
        }

        /// <summary> Startup capacities, before a level's own demand is taken into account. </summary>
        public FrameCapacities Recommended => Profile.Recommended;

        /// <summary> Hard ceiling for this device - nothing may ever allocate above it. Derived once
        /// from the active profile's parameters and the device's memory (see LevelCapacityProfile). </summary>
        public FrameCapacities Maximum
        {
            get
            {
                if (_maximumResolved) return _maximum;
                _maximum = Profile.GetMaximum(SystemInfo.systemMemorySize);
                _maximumResolved = true;
                return _maximum;
            }
        }

        public float GrowthFactor => Profile.GrowthFactor;

        /// <summary> Clamps any requested capacity into [Recommended, Maximum] - the single place
        /// every allocation path goes through. </summary>
        public FrameCapacities Resolve(FrameCapacities requested) =>
            FrameCapacities.Clamp(requested, Recommended, Maximum);

        // Render scale lives here rather than on the UniversalRenderPipelineAsset because the asset
        // is one shared file across every platform, while this is the only per-device tuning asset
        // the project has - the same Desktop/Mobile split the capacity profiles above already use.
        // The contract is: UniversalRP.asset keeps m_RenderScale at 1, and SettingsApplier writes
        // the resolved value into the live pipeline asset exactly once at boot (restoring it on
        // dispose so an Editor session never leaves the shared asset mutated). Editing the asset's
        // own render scale instead would silently win over this and desync the two.
        //
        // Fragment cost scales with the square of this, so it is the one lever that cuts
        // rasterization, texture sampling and blending together - see the note above
        // UnlitPassFragment in Unlit2D.shader for why those three dominate on phones.

        /// <summary> Resolved render scale for the platform this build runs on. </summary>
        public float RenderScale => GetRenderScale(Application.isMobilePlatform);

        /// <summary> Platform-independent form, so the choice can be exercised without a device. </summary>
        public float GetRenderScale(bool isMobile) => Mathf.Clamp(
            isMobile ? _mobileRenderScale : _desktopRenderScale, MinRenderScale, MaxRenderScale);
    }
}
