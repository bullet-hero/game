using System;
using System.Runtime.CompilerServices;
using BH.Core.Models;
using BH.Core.Models.Interfaces;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Extensions
{
    public static class StateValuesExtensions
    {
        // Channel numbering, shared by every resolver below. Vector components take 0-3; a circle's
        // radius/angle pair reuses 0-1 because the two branches are mutually exclusive per value.
        // A Color4X4 is the one value drawing four independent colours at once, so its corners are
        // spaced a full component set apart - see CornerStride.

        private const int ChannelX = 0;
        private const int ChannelY = 1;
        private const int ChannelZ = 2;
        private const int ChannelW = 3;

        // A circle/sphere draws a radius and a direction, and they must not share a channel: the
        // same channel is the same hash, so a radius and an x would move in lockstep instead of
        // independently. Direction therefore starts one past the radius.
        private const int ChannelRadius = 0;
        private const int ChannelAngle = 1;
        private const int ChannelDirection = 1;

        private const int CornerStride = 4;

        public static int GetInt<T>(this T state, in RandomKey key)
            where T : unmanaged, IIntState
        {
            switch (state.GetStateType())
            {
                case IntType.Value:
                {
                    return state.GetValue();
                }
                case IntType.RandomMinMax:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();

                    var rect = math.lerp(value, value2, key.Next(ChannelX));
                    return (int)rect;
                }
                case IntType.RandomMinMaxStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();

                    var rect = math.lerp(value, value2, key.Next(ChannelX));
                    rect = BHMath.ClampStep(rect, value, value2, step);
                    return (int)rect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static float GetFloat<T>(this T state, in RandomKey key)
            where T : unmanaged, IFloatState => state.GetFloat(key, ChannelX);

        // The channel is a parameter here and nowhere else in this file, because a font-size key is
        // the one place TWO independent IFloats hang off ONE keyframe. The same channel is the same
        // hash, so a randomized floor and a randomized ceiling reading ChannelX would move in
        // lockstep - the band would keep its width and never actually be a range.
        private static float GetFloat<T>(this T state, in RandomKey key, int channel)
            where T : unmanaged, IFloatState
        {
            switch (state.GetStateType())
            {
                case FloatType.Value:
                {
                    return state.GetValue();
                }
                case FloatType.RandomMinMax:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();

                    var rect = math.lerp(value, value2, key.Next(channel));
                    return rect;
                }
                case FloatType.RandomMinMaxStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();

                    var rect = math.lerp(value, value2, key.Next(channel));
                    rect = BHMath.ClampStep(rect, value, value2, step);
                    return rect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        /// <summary> Resolves one font-size key's band, floor in x and ceiling in y. A plain key
        /// stores both edges equal, so it comes back as a zero-width band. </summary>
        public static float2 GetFontSizeBand(this FontSizeKeyState state, in RandomKey key)
            => new(state.min.GetFloat(key, ChannelX), state.max.GetFloat(key, ChannelY));

        public static float2 GetFloat2<T>(this T state, in RandomKey key)
            where T : unmanaged, IVector2State
        {
            switch (state.GetStateType())
            {
                case VectorType.Value:
                {
                    return state.GetValue();
                }
                case VectorType.RandomRect:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();

                    var xRect = math.lerp(value.x, value2.x, key.Next(ChannelX));
                    var yRect = math.lerp(value.y, value2.y, key.Next(ChannelY));

                    return new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();

                    var xRect = math.lerp(value.x, value2.x, key.Next(ChannelX));
                    var yRect = math.lerp(value.y, value2.y, key.Next(ChannelY));
                    xRect = BHMath.ClampStep(xRect, value.x, value2.x, step);
                    yRect = BHMath.ClampStep(yRect, value.y, value2.y, step);

                    return new float2(xRect, yRect);
                }
                // ONE roll, read by every axis at the same position, so the value travels the
                // straight segment from `From` to `To` and never leaves it. The step form still
                // quantizes PER AXIS - the shared roll picks the point, the grid decides where it
                // lands, and quantizing the roll itself would make one step mean a different
                // distance on each axis. The grid clamps against the ORDERED pair rather than
                // against (from, to) as authored: a segment may run downwards, and math.clamp with
                // a low above its high answers that low for every input, which would pin a
                // descending axis to its start. Both draw from ChannelX, the same channel their
                // per-component sibling's x uses: a value is only ever one variant at a time, so
                // the two can never collide.
                case VectorType.RandomLerp:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();

                    return math.lerp(value, value2, key.Next(ChannelX));
                }
                case VectorType.RandomLerpStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();

                    var rect = math.lerp(value, value2, key.Next(ChannelX));
                    rect.x = BHMath.ClampStep(rect.x, math.min(value.x, value2.x),
                        math.max(value.x, value2.x), step);
                    rect.y = BHMath.ClampStep(rect.y, math.min(value.y, value2.y),
                        math.max(value.y, value2.y), step);

                    return rect;
                }
                case VectorType.RandomCircle:
                {
                    var value = state.GetValue();
                    var radius = state.GetAdditional();

                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number. Not optimal, but random predicted
                    var distance = math.sqrt(key.Next(ChannelRadius)) * radius;

                    var angleRadians = key.NextM11(ChannelAngle) * math.PI; // -PI - PI

                    // ARGUMENT ORDER IS (x, y, DISTANCE, ANGLE), and it used to be passed the other
                    // way round here - the only call site in the project. That made the offset
                    // (angle * cos(distance), angle * sin(distance)): its magnitude was bounded by
                    // PI instead of by the authored radius, its direction was driven by the
                    // distance, and a radius of 0 still moved the point. Nothing reported it - a
                    // wrong point in a circle is still a point - so the two RandomCircle tests in
                    // Core.Tests' StateValuesExtensionsTests are what holds this order now.
                    var circlePoint = BHMath.PointInCircle(value.x, value.y, distance, angleRadians);

                    return new float2(circlePoint.x, circlePoint.y);
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static float3 GetFloat3<T>(this T state, in RandomKey key)
            where T : unmanaged, IVector3State
        {
            switch (state.GetStateType())
            {
                case VectorType.Value:
                {
                    return state.GetValue();
                }
                case VectorType.RandomRect:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();

                    var xRect = math.lerp(value.x, value2.x, key.Next(ChannelX));
                    var yRect = math.lerp(value.y, value2.y, key.Next(ChannelY));
                    var zRect = math.lerp(value.z, value2.z, key.Next(ChannelZ));

                    return new float3(xRect, yRect, zRect);
                }
                case VectorType.RandomRectStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();

                    var xRect = math.lerp(value.x, value2.x, key.Next(ChannelX));
                    var yRect = math.lerp(value.y, value2.y, key.Next(ChannelY));
                    var zRect = math.lerp(value.z, value2.z, key.Next(ChannelZ));
                    xRect = BHMath.ClampStep(xRect, value.x, value2.x, step);
                    yRect = BHMath.ClampStep(yRect, value.y, value2.y, step);
                    zRect = BHMath.ClampStep(zRect, value.z, value2.z, step);

                    return new float3(xRect, yRect, zRect);
                }
                case VectorType.RandomLerp:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();

                    return math.lerp(value, value2, key.Next(ChannelX));
                }
                case VectorType.RandomLerpStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();

                    var rect = math.lerp(value, value2, key.Next(ChannelX));
                    rect.x = BHMath.ClampStep(rect.x, math.min(value.x, value2.x),
                        math.max(value.x, value2.x), step);
                    rect.y = BHMath.ClampStep(rect.y, math.min(value.y, value2.y),
                        math.max(value.y, value2.y), step);
                    rect.z = BHMath.ClampStep(rect.z, math.min(value.z, value2.z),
                        math.max(value.z, value2.z), step);

                    return rect;
                }
                case VectorType.RandomCircle:
                {
                    const float sqrt3 = 1f / 3f;
                    var value = state.GetValue();
                    var radius = state.GetAdditional();

                    var distance = math.pow(key.Next(ChannelRadius), sqrt3) * radius;

                    var pointX = key.NextM11(ChannelDirection + ChannelX);
                    var pointY = key.NextM11(ChannelDirection + ChannelY);
                    var pointZ = key.NextM11(ChannelDirection + ChannelZ);
                    var point = math.normalize(new float3(pointX, pointY, pointZ));

                    // value is the CENTRE, exactly as in the 2D overload - it used to be dropped
                    // here, so a sphere authored anywhere but the origin drew around the origin.
                    return value + point * distance;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static float4 GetFloat4<T>(this T state, in RandomKey key)
            where T : unmanaged, IVector4State
        {
            switch (state.GetStateType())
            {
                case VectorType.Value:
                {
                    return state.GetValue();
                }
                case VectorType.RandomRect:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();

                    var xRect = math.lerp(value.x, value2.x, key.Next(ChannelX));
                    var yRect = math.lerp(value.y, value2.y, key.Next(ChannelY));
                    var zRect = math.lerp(value.z, value2.z, key.Next(ChannelZ));
                    var wRect = math.lerp(value.w, value2.w, key.Next(ChannelW));

                    return new float4(xRect, yRect, zRect, wRect);
                }
                case VectorType.RandomRectStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();

                    var xRect = math.lerp(value.x, value2.x, key.Next(ChannelX));
                    var yRect = math.lerp(value.y, value2.y, key.Next(ChannelY));
                    var zRect = math.lerp(value.z, value2.z, key.Next(ChannelZ));
                    var wRect = math.lerp(value.w, value2.w, key.Next(ChannelW));
                    xRect = BHMath.ClampStep(xRect, value.x, value2.x, step);
                    yRect = BHMath.ClampStep(yRect, value.y, value2.y, step);
                    zRect = BHMath.ClampStep(zRect, value.z, value2.z, step);
                    wRect = BHMath.ClampStep(wRect, value.w, value2.w, step);

                    return new float4(xRect, yRect, zRect, wRect);
                }
                case VectorType.RandomLerp:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();

                    return math.lerp(value, value2, key.Next(ChannelX));
                }
                case VectorType.RandomLerpStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();

                    var rect = math.lerp(value, value2, key.Next(ChannelX));
                    rect.x = BHMath.ClampStep(rect.x, math.min(value.x, value2.x),
                        math.max(value.x, value2.x), step);
                    rect.y = BHMath.ClampStep(rect.y, math.min(value.y, value2.y),
                        math.max(value.y, value2.y), step);
                    rect.z = BHMath.ClampStep(rect.z, math.min(value.z, value2.z),
                        math.max(value.z, value2.z), step);
                    rect.w = BHMath.ClampStep(rect.w, math.min(value.w, value2.w),
                        math.max(value.w, value2.w), step);

                    return rect;
                }
                case VectorType.RandomCircle:
                {
                    const float sqrt4 = 1f / 4f;
                    var value = state.GetValue();
                    var radius = state.GetAdditional();

                    var distance = math.pow(key.Next(ChannelRadius), sqrt4) * radius;

                    var pointX = key.NextM11(ChannelDirection + ChannelX);
                    var pointY = key.NextM11(ChannelDirection + ChannelY);
                    var pointZ = key.NextM11(ChannelDirection + ChannelZ);
                    var pointW = key.NextM11(ChannelDirection + ChannelW);
                    var point = math.normalize(new float4(pointX, pointY, pointZ, pointW));

                    return value + point * distance;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float4 GetColor3Impl(ColorType type, float3 value1, float3 value2, int additional,
            in RandomKey key, ref ThemeMatrix themeMatrix, int channelOffset)
        {
            switch (type)
            {
                case ColorType.Value:
                {
                    return new float4(value1.x, value1.y, value1.z, 1f);
                }
                case ColorType.ThemeRef:
                {
                    return themeMatrix[additional];
                }
                case ColorType.RandomMinMax:
                {
                    var r = math.lerp(value1.x, value2.x, key.Next(channelOffset + ChannelX));
                    var g = math.lerp(value1.y, value2.y, key.Next(channelOffset + ChannelY));
                    var b = math.lerp(value1.z, value2.z, key.Next(channelOffset + ChannelZ));
                    return new float4(r, g, b, 1f);
                }
                // ONE roll for every channel, so the result is always a colour on the LINE between
                // the two bounds rather than a mix of three unrelated draws. Still offset by
                // channelOffset, which is what keeps a Color4X4's four corners independent of each
                // other while each of them is internally uniform.
                case ColorType.RandomLerp:
                {
                    var t = key.Next(channelOffset + ChannelX);
                    var rgb = math.lerp(value1, value2, t);
                    return new float4(rgb.x, rgb.y, rgb.z, 1f);
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float4 GetColor4Impl(ColorType type, float4 value1, float4 value2, int additional,
            in RandomKey key, ref ThemeMatrix themeMatrix, int channelOffset)
        {
            switch (type)
            {
                case ColorType.Value:
                {
                    return value1;
                }
                case ColorType.ThemeRef:
                {
                    return themeMatrix[additional];
                }
                case ColorType.RandomMinMax:
                {
                    var r = math.lerp(value1.x, value2.x, key.Next(channelOffset + ChannelX));
                    var g = math.lerp(value1.y, value2.y, key.Next(channelOffset + ChannelY));
                    var b = math.lerp(value1.z, value2.z, key.Next(channelOffset + ChannelZ));
                    var a = math.lerp(value1.w, value2.w, key.Next(channelOffset + ChannelW));
                    return new float4(r, g, b, a);
                }
                case ColorType.RandomLerp:
                {
                    var t = key.Next(channelOffset + ChannelX);
                    return math.lerp(value1, value2, t);
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static float4 GetColor3<T>(this T state, in RandomKey key, ref ThemeMatrix themeMatrix)
            where T : unmanaged, IColor3State
        {
            return GetColor3Impl(state.GetStateType(), state.GetValue(), state.GetValue2(),
                state.GetAdditional(), key, ref themeMatrix, 0);
        }

        public static float4 GetColor4<T>(this T state, in RandomKey key, ref ThemeMatrix themeMatrix)
            where T : unmanaged, IColor4State
        {
            return GetColor4Impl(state.GetStateType(), state.GetValue(), state.GetValue2(),
                state.GetAdditional(), key, ref themeMatrix, 0);
        }

        // The four corners are the one place a single value draws four independent colours, so each
        // gets its own block of channels - sharing them made a gradient rect authored with one
        // range on every corner come out flat, every corner landing on the same colour.
        // A UNIFORM CORNER IS UNIFORM WITHIN ITSELF, NOT ACROSS THE FOUR. Each corner resolves at
        // its own channelOffset = corner * CornerStride, so four corners authored with the same
        // uniform range still draw four different colours. Collapsing them to one roll would flatten
        // every gradient rect written that way, which is the defect CornerStride exists to prevent -
        // so this method needs no case of its own, and must not grow one.
        public static float4x4 GetColor4X4<T>(this T state, in RandomKey key, ref ThemeMatrix themeMatrix)
            where T : unmanaged, IColor4X4State
        {
            var colorA = GetColor4Impl(state.GetStateTypeBL(), state.GetValueBL1(), state.GetValueBL2(),
                state.GetAdditionalBL(), key, ref themeMatrix, 0 * CornerStride);

            var colorB = GetColor4Impl(state.GetStateTypeBR(), state.GetValueBR1(), state.GetValueBR2(),
                state.GetAdditionalBR(), key, ref themeMatrix, 1 * CornerStride);

            var colorC = GetColor4Impl(state.GetStateTypeTL(), state.GetValueTL1(), state.GetValueTL2(),
                state.GetAdditionalTL(), key, ref themeMatrix, 2 * CornerStride);

            var colorD = GetColor4Impl(state.GetStateTypeTR(), state.GetValueTR1(), state.GetValueTR2(),
                state.GetAdditionalTR(), key, ref themeMatrix, 3 * CornerStride);

            return new float4x4(colorA, colorB, colorC, colorD);
        }

        // Shake is the one value that is genuinely per-FRAME rather than per-keyframe: it is a
        // vibration, so it takes the RandomSource and the frame being PLAYED instead of a finished
        // key built around a keyframe's frame. Rounding is what makes speed slow the shake down - a
        // fractional frame would otherwise land on a different integer every single frame whatever
        // the speed.
        public static float2 GetShake(this ShakeState state, in RandomSource src, int frame)
        {
            var shakeFrame = (int)math.round(frame * state.speed);
            var key = src.Key(RandomTracks.Camera_Shake, shakeFrame);

            var xt = key.NextM11(ChannelX);
            var yt = key.NextM11(ChannelY);
            return state.intensity * new float2(xt, yt);
        }

        public static bool IsActive<T>(this T state)
            where T : unmanaged, IAudioState
        {
            return AudioRules.IsActiveMixLevel(state.GetMixLevel());
        }
    }
}