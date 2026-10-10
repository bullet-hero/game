using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Interfaces;
using BH.Core.Models.KeyStates;
using BH.Core.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class FrameMath
    {
        // Resolvers take (src, track), not a shared generator: src is what the object IS, track the field
        // read, and dropping either makes different fields or objects draw the same number. A random value
        // resolves at the KEYFRAME's frame and is then interpolated like any key; GetShake is the exception.


        // --------------------------------------------------------------------------------------------------
        // Local (with global time, for general purpose)
        // --------------------------------------------------------------------------------------------------

        public static bool GetBool(int frame, ref NativeList<BoolKeyState> states, bool fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            var slice = new NativeSlice<BoolKeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out _);

            // if 1 element case - use lowest anyway
            // if 2 element case - use Floor for bool, which means - always lowest
            return slice[lowestIndex].value;
        }

        public static bool GetBool(int frame, ref NativeSortedList<int, BoolKeyState> states, bool fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out _);

            // if 1 element case - use lowest anyway
            // if 2 element case - use Floor for bool, which means - always lowest
            return states.GetValueAtIndex(lowestIndex).value;
        }

        public static int GetInt(int frame, float time, ref NativeList<IntKeyState> states,
            in RandomSource src, int track, int fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            var slice = new NativeSlice<IntKeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetInt(src.Key(track, instance.frame));
            }

            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = startInstance.GetInt(src.Key(track, startInstance.frame));
            var endValue = endInstance.GetInt(src.Key(track, endInstance.frame));

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return (int)math.lerp(startValue, endValue, t);
        }

        public static float GetFloat(int frame, float time, ref NativeList<FloatKeyState> states,
            in RandomSource src, int track, float fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            var slice = new NativeSlice<FloatKeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat(src.Key(track, instance.frame));
            }

            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = startInstance.GetFloat(src.Key(track, startInstance.frame));
            var endValue = endInstance.GetFloat(src.Key(track, endInstance.frame));

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float GetFloat(int frame, float time, ref NativeSortedList<int, FloatKeyState> states,
            in RandomSource src, int track, float fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetFloat(src.Key(track, instance.frame));
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            var startValue = startInstance.GetFloat(src.Key(track, startInstance.frame));
            var endValue = endInstance.GetFloat(src.Key(track, endInstance.frame));

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float2 GetFloat2(int frame, float time, ref NativeList<Float2KeyState> states,
            in RandomSource src, int track, float2 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            var slice = new NativeSlice<Float2KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat2(src.Key(track, instance.frame));
            }

            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = startInstance.GetFloat2(src.Key(track, startInstance.frame));
            var endValue = endInstance.GetFloat2(src.Key(track, endInstance.frame));

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float2 GetFloat2(int frame, float time, ref NativeSortedList<int, Float2KeyState> states,
            in RandomSource src, int track, float2 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetFloat2(src.Key(track, instance.frame));
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            var startValue = startInstance.GetFloat2(src.Key(track, startInstance.frame));
            var endValue = endInstance.GetFloat2(src.Key(track, endInstance.frame));

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float3 GetFloat3(int frame, float time, ref NativeList<Float3KeyState> states,
            in RandomSource src, int track, float3 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            var slice = new NativeSlice<Float3KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat3(src.Key(track, instance.frame));
            }

            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = startInstance.GetFloat3(src.Key(track, startInstance.frame));
            var endValue = endInstance.GetFloat3(src.Key(track, endInstance.frame));

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetFloat4(int frame, float time, ref NativeList<Float4KeyState> states,
            in RandomSource src, int track, float4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            var slice = new NativeSlice<Float4KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat4(src.Key(track, instance.frame));
            }

            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = startInstance.GetFloat4(src.Key(track, startInstance.frame));
            var endValue = endInstance.GetFloat4(src.Key(track, endInstance.frame));

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetColor3(int frame, float time, ref NativeList<Color3KeyState> states,
            in RandomSource src, int track, ref ThemeMatrix themeMatrix, float4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            var slice = new NativeSlice<Color3KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetColor3(src.Key(track, instance.frame), ref themeMatrix);
            }

            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = startInstance.GetColor3(src.Key(track, startInstance.frame), ref themeMatrix);
            var endValue = endInstance.GetColor3(src.Key(track, endInstance.frame), ref themeMatrix);

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetColor3(int frame, float time, ref NativeSortedList<int, Color3KeyState> states,
            in RandomSource src, int track, ref ThemeMatrix themeMatrix, float4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetColor3(src.Key(track, instance.frame), ref themeMatrix);
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            var startValue = startInstance.GetColor3(src.Key(track, startInstance.frame), ref themeMatrix);
            var endValue = endInstance.GetColor3(src.Key(track, endInstance.frame), ref themeMatrix);

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetColor4(int frame, float time, ref NativeList<Color4KeyState> states,
            in RandomSource src, int track, ref ThemeMatrix themeMatrix, float4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            var slice = new NativeSlice<Color4KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetColor4(src.Key(track, instance.frame), ref themeMatrix);
            }

            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = startInstance.GetColor4(src.Key(track, startInstance.frame), ref themeMatrix);
            var endValue = endInstance.GetColor4(src.Key(track, endInstance.frame), ref themeMatrix);

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetColor4(int frame, float time, ref NativeSortedList<int, Color4KeyState> states,
            in RandomSource src, int track, ref ThemeMatrix themeMatrix, float4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetColor4(src.Key(track, instance.frame), ref themeMatrix);
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            var startValue = startInstance.GetColor4(src.Key(track, startInstance.frame), ref themeMatrix);
            var endValue = endInstance.GetColor4(src.Key(track, endInstance.frame), ref themeMatrix);

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4x4 GetColor4X4(int frame, float time, ref NativeList<Color4X4KeyState> states,
            in RandomSource src, int track, ref ThemeMatrix themeMatrix, float4x4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            var slice = new NativeSlice<Color4X4KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetColor4X4(src.Key(track, instance.frame), ref themeMatrix);
            }

            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = startInstance.GetColor4X4(src.Key(track, startInstance.frame), ref themeMatrix);
            var endValue = endInstance.GetColor4X4(src.Key(track, endInstance.frame), ref themeMatrix);

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return BHMath.Lerp(startValue, endValue, t);
        }

        public static ThemeMatrix GetTheme(int frame, float time, ref ThemesGroup themesGroup)
        {
            if (themesGroup.Keyframes.Length == 0) return ThemeMatrix.Default;
            LevelPlayerMath.FindBoundIndexesSorted(ref themesGroup.Keyframes, frame, out var lowestIndex,
                out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = themesGroup.Keyframes.GetValueAtIndex(lowestIndex);
                return GetMatrix(ref themesGroup, instance.themeId);
            }

            // 2 elements case
            var startInstance = themesGroup.Keyframes.GetValueAtIndex(lowestIndex);
            var endInstance = themesGroup.Keyframes.GetValueAtIndex(highestIndex);

            var startValue = GetMatrix(ref themesGroup, startInstance.themeId);
            var endValue = GetMatrix(ref themesGroup, endInstance.themeId);

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return ThemeMatrix.lerp(startValue, endValue, t);
        }

        // A ThemeKeyframe may reference a ThemeId no longer in Matrices (OpLevelRemoveThemeResource does not
        // cascade): fall back to ThemeMatrix.Default instead of the indexer throwing, never rewriting the
        // key.
        private static ThemeMatrix GetMatrix(ref ThemesGroup themesGroup, ThemeId themeId) =>
            themesGroup.Matrices.TryGetValue(themeId, out var matrix) ? matrix : ThemeMatrix.Default;

        public static float2 GetShake(int frame, float time, ref NativeList<ShakeState> states,
            in RandomSource src, float2 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            var slice = new NativeSlice<ShakeState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetShake(src, frame);
            }

            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            var instance2 = ShakeState.lerp(startInstance, endInstance, t);
            return instance2.GetShake(src, frame);
        }

        public static float2 GetShake(int frame, float time, ref NativeSortedList<int, ShakeState> states,
            in RandomSource src, float2 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;

            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetShake(src, frame);
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            var instance2 = ShakeState.lerp(startInstance, endInstance, t);
            return instance2.GetShake(src, frame);
        }

        // The screen's own aspect is an ARGUMENT rather than a Screen read, because this runs inside
        // BuildCameraJob on a worker thread - see CameraMath.GetGameAspect for both reasons.
        public static float GetScreenLimit(int frame, float time,
            ref NativeSortedList<int, ScreenLimitKeyState> states, float realAspect)
        {
            if (states.Length == 0) return realAspect; // default value - real aspect

            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetGameAspect(realAspect);
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            var startValue = startInstance.GetGameAspect(realAspect);
            var endValue = endInstance.GetGameAspect(realAspect);

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        // --------------------------------------------------------------------------------------------------
        // Global (with local time, for instances)
        // --------------------------------------------------------------------------------------------------

        public static int GetGlobalInt<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<IntKeyState> slice, in RandomSource src, int track, int fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;

            var localFrame = FrameUtils.ToLocalFrameClamped(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetInt(src.Key(track, stateFrame));
            }

            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];

            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetInt(src.Key(track, startStateFrame));

            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetInt(src.Key(track, endStateFrame));

            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return (int)math.lerp(startValue, endValue, t);
        }

        public static float GetGlobalFloat<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<FloatKeyState> slice, in RandomSource src, int track, float fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;

            var localFrame = FrameUtils.ToLocalFrameClamped(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetFloat(src.Key(track, stateFrame));
            }

            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];

            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetFloat(src.Key(track, startStateFrame));

            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetFloat(src.Key(track, endStateFrame));

            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }

        // The one track with a polymorphic key class: a size, or a band to fit into. The mode of a frame
        // between two keys follows the LATER key (a mode cannot be interpolated). BOTH edges are always
        // lerped: a plain key is a degenerate band (min == max), so crossing into or out of auto never jumps.

        /// <summary> The font-size band this frame, floor in x and ceiling in y; <paramref name="auto"/>
        /// says whether the renderer fits the text into it or just draws at the ceiling. </summary>
        public static float2 GetGlobalFontSize<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<FontSizeKeyState> slice, in RandomSource src, int track, float fallbackValue,
            out bool auto)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0)
            {
                auto = false;
                return new float2(fallbackValue, fallbackValue);
            }

            var localFrame = FrameUtils.ToLocalFrameClamped(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                auto = state.IsAuto();
                return state.GetFontSizeBand(src.Key(track, stateFrame));
            }

            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            auto = endState.IsAuto();

            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startBand = startState.GetFontSizeBand(src.Key(track, startStateFrame));

            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startBand;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endBand = endState.GetFontSizeBand(src.Key(track, endStateFrame));

            var lerpT = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startBand, endBand, lerpT);
        }

        // Per-character text effects (FillmentKey/AppearingKey): a plain float with no RandomSource (no track
        // id to draw against), and a MODE taken from the LATER key like ease, since a mode describes the
        // segment arriving at its key.

        /// <summary> Resolves a text-effect track to its value this frame, plus the mode in force. </summary>
        public static float GetGlobalTextEffect<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<TextEffectKeyState> slice, float fallbackValue, byte fallbackMode, out byte mode)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0)
            {
                mode = fallbackMode;
                return fallbackValue;
            }

            var localFrame = FrameUtils.ToLocalFrameClamped(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                mode = state.mode;
                return state.value;
            }

            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            mode = endState.mode;

            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startState.value;

            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startState.value, endState.value, t);
        }

        public static float2 GetGlobalFloat2<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Float2KeyState> slice, in RandomSource src, int track, float2 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;

            var localFrame = FrameUtils.ToLocalFrameClamped(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetFloat2(src.Key(track, stateFrame));
            }

            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];

            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetFloat2(src.Key(track, startStateFrame));

            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetFloat2(src.Key(track, endStateFrame));

            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float3 GetGlobalFloat3<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Float3KeyState> slice, in RandomSource src, int track, float3 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;

            var localFrame = FrameUtils.ToLocalFrameClamped(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetFloat3(src.Key(track, stateFrame));
            }

            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];

            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetFloat3(src.Key(track, startStateFrame));

            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetFloat3(src.Key(track, endStateFrame));

            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetGlobalFloat4<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Float4KeyState> slice, in RandomSource src, int track, float4 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;

            var localFrame = FrameUtils.ToLocalFrameClamped(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetFloat4(src.Key(track, stateFrame));
            }

            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];

            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetFloat4(src.Key(track, startStateFrame));

            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetFloat4(src.Key(track, endStateFrame));

            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetGlobalColor4<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Color4KeyState> slice, in RandomSource src, int track, ref ThemeMatrix themeMatrix,
            float4 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;

            var localFrame = FrameUtils.ToLocalFrameClamped(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetColor4(src.Key(track, stateFrame), ref themeMatrix);
            }

            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];

            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetColor4(src.Key(track, startStateFrame), ref themeMatrix);

            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetColor4(src.Key(track, endStateFrame), ref themeMatrix);

            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4x4 GetGlobalColor4X4<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Color4X4KeyState> slice, in RandomSource src, int track, ref ThemeMatrix themeMatrix,
            float4x4 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;

            var localFrame = FrameUtils.ToLocalFrameClamped(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetColor4X4(src.Key(track, stateFrame), ref themeMatrix);
            }

            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];

            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetColor4X4(src.Key(track, startStateFrame), ref themeMatrix);

            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetColor4X4(src.Key(track, endStateFrame), ref themeMatrix);

            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return BHMath.Lerp(startValue, endValue, t);
        }

        public static float4 GetGlobalUV<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Float4KeyState> slice, in RandomSource src, int track, float4 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;

            var localFrame = FrameUtils.ToLocalFrameClamped(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetFloat4(src.Key(track, stateFrame));
            }

            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];

            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetFloat4(src.Key(track, startStateFrame));

            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetFloat4(src.Key(track, endStateFrame));

            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }

        internal static float GetLerpT(float time, float startTime,
            float startStateTime, float endStateTime, EaseType endEase)
        {
            // math.max, not the bare conversion: a frame before the authored start is legal on the render
            // path, and its negative local time would EXTRAPOLATE the first segment backwards instead of
            // holding it.
            time = math.max(FrameUtils.ToLocalTime(time, startTime), 0f);

            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startStateTime) / (endStateTime - startStateTime);
            t = Easings.Get(t, endEase); // take ease from end
            return t;
        }

        internal static float GetLerpT(float time, float startStateTime, float endStateTime, EaseType endEase)
        {
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startStateTime) / (endStateTime - startStateTime);
            t = Easings.Get(t, endEase); // take ease from end
            return t;
        }
    }
}