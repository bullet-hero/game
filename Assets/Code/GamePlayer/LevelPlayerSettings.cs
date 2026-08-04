using System;
using BH.GamePlayer.Models;
using UnityEngine;

namespace BH.GamePlayer
{
    [CreateAssetMenu(menuName = "Game/Player/" + nameof(LevelPlayerSettings),
        fileName = nameof(LevelPlayerSettings))]
    public class LevelPlayerSettings : ScriptableObject
    {
        [Header("Limits")]
        [SerializeField] private LevelCapacityProfile _desktop = new();
        [SerializeField] private LevelCapacityProfile _mobile = new();

        [field: SerializeField] public int MaxChildInherit { get; private set; } = 16;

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
    }
}
