using Unity.Mathematics;

namespace BH.Services.Menu.Services.Attacks
{
    // What every attack shares, so a preset is placement math and nothing else.
    //
    // SPEED IS NOT HERE, AND THAT IS THE POINT. Every preset carries its own, in world units per
    // second, because how fast a hazard may travel depends entirely on which DIRECTION the escape is:
    //
    //   - escaped SIDEWAYS (a volley, rain) - the avatar steps out of a line rather than outrunning
    //     it, so the hazard may cross faster than the avatar walks and still be perfectly fair;
    //   - escaped by GETTING AWAY or THROUGH (an aimed shot, either ring) - the avatar is racing the
    //     thing itself, so it has to be well under walking pace or the dodge does not exist.
    //
    // The avatar walks at AvatarRules.MoveSpeed, 15 units a second, and the arena is 17.8 x 10
    // units. Those two numbers are what every speed below is chosen against (the speeds were tuned
    // while the walk was still 10, so they only got fairer), and one shared
    // TravelSeconds could express none of it - it made a crossing take the same TIME whatever the
    // distance, which is how the aimed shot ended up as fast as the volley.

    /// <summary> Shared tunables handed to every <see cref="IMenuAttack"/>. </summary>
    public readonly struct MenuAttackTuning
    {
        /// <summary> Side of an ordinary hazard, in world units. </summary>
        public readonly float HazardSize;

        /// <summary> Smallest gap left between two hazards of one wave, in world units. A wave is
        /// thinned until it fits rather than being packed tighter - a wall with no passable gap is
        /// not a hard moment for a reactive dodger, it is an unfair one. </summary>
        public readonly float MinGap;

        /// <summary> What a hazard is drawn in. </summary>
        public readonly float4 Color;

        public MenuAttackTuning(float hazardSize, float minGap, float4 color)
        {
            HazardSize = math.max(hazardSize, 0.01f);
            MinGap = math.max(minGap, 0.01f);
            Color = color;
        }

        /// <summary> How many hazards fit across <paramref name="span"/> world units while keeping
        /// <see cref="MinGap"/> between their centres. Always at least one. </summary>
        public int FitAcross(float span, int wanted)
        {
            var fits = (int)(span / (HazardSize + MinGap));
            return math.max(1, math.min(wanted, fits));
        }
    }
}