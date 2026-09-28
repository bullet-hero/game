using Unity.Mathematics;

namespace BH.Services.Shared.Arena
{
    /// <summary> Every attack preset an arena plays, in the order <see cref="ArenaAttacks.Create"/>
    /// builds them - the value IS the index a director picks. </summary>
    public enum ArenaAttackKind
    {
        Volley = 0,
        Rain = 1,
        Aimed = 2,
        Bloom = 3,
        Sweep = 4,
        ClosingRing = 5,
    }

    // The tuning is shared by every preset, so a preset is placement math and nothing else - see
    // ArenaAttackTuning. Building the table in one place rather than registering six services keeps
    // "which attacks exist" one readable list, and the enum above names its slots for a screen that
    // fires them by hand.

    /// <summary> The preset table every arena plays. </summary>
    public static class ArenaAttacks
    {
        /// <summary> How many presets there are - the length of <see cref="Create"/>'s table. </summary>
        public const int Count = 6;

        /// <summary> One instance of every preset, indexed by <see cref="ArenaAttackKind"/>. </summary>
        public static IArenaAttack[] Create(ArenaSettings settings)
        {
            var color = settings.hazardColor;
            var tuning = new ArenaAttackTuning(settings.hazardSize, settings.minGap,
                new float4(color.r, color.g, color.b, color.a));

            return new IArenaAttack[]
            {
                new VolleyAttack(tuning, settings.volleyCount, settings.volleySpeed),
                new RainAttack(tuning, settings.rainCount, settings.rainSpeed, settings.rainSpeedJitter),
                new AimedAttack(tuning, settings.aimedCount, settings.aimedSpeed),
                new BloomAttack(tuning, settings.bloomRadiusFraction, settings.bloomClearance,
                    settings.bloomRimSpeed),
                new SweepAttack(tuning, settings.sweepThicknessScale, settings.sweepTurnsPerLife,
                    settings.sweepLifeSeconds, settings.sweepLengthScale),
                new ClosingRingAttack(tuning, settings.closingRingRimSpeed,
                    settings.closingRingOvershoot),
            };
        }
    }
}
