using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Values;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // Docs/Plans/MULTIPLAYER_PLAN.md, section 2. Pure and order-defined: every client resolves the same room
    // list to the same looks, so no message carries a colour. The local avatar is never altered.

    /// <summary> How one avatar of a room is told apart: its seat, its body colours as others see them, its
    /// ring and how solid it draws. </summary>
    public readonly struct AvatarIdentityLook
    {
        /// <summary> The seat, in join order from 0. </summary>
        public readonly int Seat;

        /// <summary> Whether this is the player on this machine. </summary>
        public readonly bool IsLocal;

        /// <summary> The body colours to draw: the skin's own, or the seat hue at their lightness. </summary>
        public readonly IReadOnlyList<Color4Value> Colors;

        /// <summary> Whether <see cref="Colors"/> differ from the skin's. </summary>
        public readonly bool Recolored;

        /// <summary> The lit hitbox ring's colour. </summary>
        public readonly float4 Ring;

        /// <summary> How solid the body draws, 1 being as the skin says. </summary>
        public readonly float Alpha;

        public AvatarIdentityLook(int seat, bool isLocal, IReadOnlyList<Color4Value> colors, bool recolored,
            float4 ring, float alpha)
        {
            Seat = seat;
            IsLocal = isLocal;
            Colors = colors;
            Recolored = recolored;
            Ring = ring;
            Alpha = alpha;
        }
    }

    /// <summary> Tells the avatars of a room apart without anyone picking a skin. </summary>
    public static class AvatarIdentity
    {
        /// <summary> Two body colours nearer than this in OKLab read as the same avatar. </summary>
        public const float SameColorDistance = 0.12f;

        /// <summary> How solid a remote avatar draws, so the local one reads as on top. </summary>
        public const float RemoteAlpha = 0.75f;

        // Twelve hues, each next one as far as possible from those before: a small room is all contrast.
        private static readonly int[] SeatHues = { 0, 6, 3, 9, 1, 7, 4, 10, 2, 8, 5, 11 };
        private const int SeatRung = 2;

        /// <summary> The colour of seat <paramref name="seat"/>. </summary>
        public static Color4Value SeatColor(int seat)
        {
            var hue = SeatHues[((seat % SeatHues.Length) + SeatHues.Length) % SeatHues.Length];
            return AvatarColorPalette.Colors[hue * AvatarColorPalette.Rungs + SeatRung].Copy();
        }

        /// <summary> The look of every member of <paramref name="room"/>, in join order; the one whose id is
        /// <paramref name="localId"/> keeps its skin as it is. </summary>
        public static AvatarIdentityLook[] Resolve(IReadOnlyList<(string PlayerId, AvatarSkin Skin)> room,
            string localId)
        {
            var looks = new AvatarIdentityLook[room.Count];
            var taken = new List<float3>(room.Count);

            for (var seat = 0; seat < room.Count; seat++)
                if (room[seat].PlayerId == localId)
                {
                    var own = room[seat].Skin.Colors;
                    looks[seat] = new AvatarIdentityLook(seat, true, own, false, AvatarRingStyle.HitboxLit, 1f);
                    taken.Add(ToOkLab(own[0]));
                }

            for (var seat = 0; seat < room.Count; seat++)
            {
                if (room[seat].PlayerId == localId) continue;

                var colors = room[seat].Skin.Colors;
                var body = ToOkLab(colors[0]);
                var collides = false;
                foreach (var other in taken)
                    collides |= math.distance(body, other) < SameColorDistance;

                var seatColor = SeatColor(seat);
                IReadOnlyList<Color4Value> shown = colors;
                if (collides)
                {
                    var recolored = new List<Color4Value>(colors.Count);
                    foreach (var color in colors) recolored.Add(InHueOf(color, seatColor));
                    shown = recolored;
                }

                taken.Add(ToOkLab(shown[0]));
                looks[seat] = new AvatarIdentityLook(seat, false, shown, collides,
                    new float4(seatColor.R, seatColor.G, seatColor.B, 1f), RemoteAlpha);
            }

            return looks;
        }

        // The seat's hue and chroma at the colour's own lightness: the skin's bands stay readable.
        private static Color4Value InHueOf(Color4Value color, Color4Value seat)
        {
            var lab = ToOkLab(color);
            var hue = ToOkLab(seat);
            var rgb = FromOkLab(new float3(lab.x, hue.y, hue.z));
            return new Color4Value(rgb.x, rgb.y, rgb.z, color.A);
        }

        private static float3 ToOkLab(Color4Value color)
        {
            var linear = new float3(ToLinear(color.R), ToLinear(color.G), ToLinear(color.B));
            var l = 0.4122214708f * linear.x + 0.5363325363f * linear.y + 0.0514459929f * linear.z;
            var m = 0.2119034982f * linear.x + 0.6806995451f * linear.y + 0.1073969566f * linear.z;
            var s = 0.0883024619f * linear.x + 0.2817188376f * linear.y + 0.6299787005f * linear.z;
            l = math.pow(math.max(l, 0f), 1f / 3f);
            m = math.pow(math.max(m, 0f), 1f / 3f);
            s = math.pow(math.max(s, 0f), 1f / 3f);
            return new float3(
                0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s,
                1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s,
                0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s);
        }

        private static float3 FromOkLab(float3 lab)
        {
            var l = lab.x + 0.3963377774f * lab.y + 0.2158037573f * lab.z;
            var m = lab.x - 0.1055613458f * lab.y - 0.0638541728f * lab.z;
            var s = lab.x - 0.0894841775f * lab.y - 1.2914855480f * lab.z;
            l *= l * l;
            m *= m * m;
            s *= s * s;
            var linear = new float3(
                4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s,
                -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s,
                -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s);
            return new float3(FromLinear(linear.x), FromLinear(linear.y), FromLinear(linear.z));
        }

        private static float ToLinear(float c) => c <= 0.04045f ? c / 12.92f : math.pow((c + 0.055f) / 1.055f, 2.4f);

        private static float FromLinear(float c)
        {
            c = math.saturate(c);
            return c <= 0.0031308f ? c * 12.92f : 1.055f * math.pow(c, 1f / 2.4f) - 0.055f;
        }
    }
}
