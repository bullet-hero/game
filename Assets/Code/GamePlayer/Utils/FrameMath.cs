using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Interfaces;
using BH.Core.Models.KeyStates;
using BH.Core.Utils;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Primitives;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Utils
{
    public static class FrameMath
    {
        // TODO solve random problem, create byte mask as a unique random pattern for each type
        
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
            ref FastNoise noise, int fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            var slice = new NativeSlice<IntKeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetInt(ref noise, instance.frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetInt(ref noise, startInstance.frame);
            var endValue = endInstance.GetInt(ref noise, endInstance.frame);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return (int)math.lerp(startValue, endValue, t);
        }
        
        public static float GetFloat(int frame, float time, ref NativeList<FloatKeyState> states,
            ref FastNoise noise, float fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            var slice = new NativeSlice<FloatKeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat(ref noise, instance.frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetFloat(ref noise, startInstance.frame);
            var endValue = endInstance.GetFloat(ref noise, endInstance.frame);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }
        public static float GetFloat(int frame, float time, ref NativeSortedList<int, FloatKeyState> states,
            ref FastNoise noise, float fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetFloat(ref noise, instance.frame);
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);
            
            var startValue = startInstance.GetFloat(ref noise, startInstance.frame);
            var endValue = endInstance.GetFloat(ref noise, endInstance.frame);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float2 GetFloat2(int frame, float time, ref NativeList<Float2KeyState> states,
            ref FastNoise noise, float2 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            var slice = new NativeSlice<Float2KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat2(ref noise, instance.frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetFloat2(ref noise, startInstance.frame);
            var endValue = endInstance.GetFloat2(ref noise, endInstance.frame);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }
        public static float2 GetFloat2(int frame, float time, ref NativeSortedList<int, Float2KeyState> states,
            ref FastNoise noise, float2 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetFloat2(ref noise, instance.frame);
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);
            
            var startValue = startInstance.GetFloat2(ref noise, startInstance.frame);
            var endValue = endInstance.GetFloat2(ref noise, endInstance.frame);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float3 GetFloat3(int frame, float time, ref NativeList<Float3KeyState> states,
            ref FastNoise noise, float3 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            var slice = new NativeSlice<Float3KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat3(ref noise, instance.frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetFloat3(ref noise, startInstance.frame);
            var endValue = endInstance.GetFloat3(ref noise, endInstance.frame);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float4 GetFloat4(int frame, float time, ref NativeList<Float4KeyState> states,
            ref FastNoise noise, float4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            var slice = new NativeSlice<Float4KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat4(ref noise, instance.frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetFloat4(ref noise, startInstance.frame);
            var endValue = endInstance.GetFloat4(ref noise, endInstance.frame);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float4 GetColor3(int frame, float time, ref NativeList<Color3KeyState> states,
            ref FastNoise noise, ref ThemeMatrix themeMatrix, float4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            var slice = new NativeSlice<Color3KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetColor3(ref noise, ref themeMatrix, frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetColor3(ref noise, ref themeMatrix, frame);
            var endValue = endInstance.GetColor3(ref noise, ref themeMatrix, frame);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }
        public static float4 GetColor3(int frame, float time, ref NativeSortedList<int, Color3KeyState> states,
            ref FastNoise noise, ref ThemeMatrix themeMatrix, float4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetColor3(ref noise, ref themeMatrix, frame);
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            var startValue = startInstance.GetColor3(ref noise, ref themeMatrix, frame);
            var endValue = endInstance.GetColor3(ref noise, ref themeMatrix, frame);

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float4 GetColor4(int frame, float time, ref NativeList<Color4KeyState> states,
            ref FastNoise noise, ref ThemeMatrix themeMatrix, float4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            var slice = new NativeSlice<Color4KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetColor4(ref noise, ref themeMatrix, frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetColor4(ref noise, ref themeMatrix, frame);
            var endValue = endInstance.GetColor4(ref noise, ref themeMatrix, frame);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }
        public static float4 GetColor4(int frame, float time, ref NativeSortedList<int, Color4KeyState> states,
            ref FastNoise noise, ref ThemeMatrix themeMatrix, float4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetColor4(ref noise, ref themeMatrix, frame);
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            var startValue = startInstance.GetColor4(ref noise, ref themeMatrix, frame);
            var endValue = endInstance.GetColor4(ref noise, ref themeMatrix, frame);

            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4x4 GetColor4X4(int frame, float time, ref NativeList<Color4X4KeyState> states,
            ref FastNoise noise, ref ThemeMatrix themeMatrix, float4x4 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            var slice = new NativeSlice<Color4X4KeyState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetColor4X4(ref noise, ref themeMatrix, frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetColor4X4(ref noise, ref themeMatrix, frame);
            var endValue = endInstance.GetColor4X4(ref noise, ref themeMatrix, frame);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return BHMath.Lerp(startValue, endValue, t);
        }
        
        public static ThemeMatrix GetTheme(int frame, float time, ref ThemesGroup themesGroup)
        {
            if (themesGroup.Keyframes.Length == 0) return ThemeMatrix.Default;
            LevelPlayerMath.FindBoundIndexesSorted(ref themesGroup.Keyframes, frame, out var lowestIndex, out var highestIndex);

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

        // A ThemeKeyframe can end up referencing a ThemeId no longer in Matrices (its Theme
        // resource was removed from the level while a keyframe still pointed at it - see
        // OpLevelRemoveThemeResource, which intentionally doesn't touch/cascade-delete keyframes
        // that reference it) - fall back to ThemeMatrix.Default instead of the NativeHashMap
        // indexer throwing KeyNotPresent, without ever rewriting the keyframe data itself.
        private static ThemeMatrix GetMatrix(ref ThemesGroup themesGroup, ThemeId themeId) =>
            themesGroup.Matrices.TryGetValue(themeId, out var matrix) ? matrix : ThemeMatrix.Default;
        
        public static float2 GetShake(int frame, float time, ref NativeList<ShakeState> states,
            ref FastNoise noise, float2 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            var slice = new NativeSlice<ShakeState>(states.AsArray());
            LevelPlayerMath.FindBoundIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetShake(ref noise, frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            var instance2 = ShakeState.lerp(startInstance, endInstance, t);
            return instance2.GetShake(ref noise, frame);
        }
        public static float2 GetShake(int frame, float time, ref NativeSortedList<int, ShakeState> states,
            ref FastNoise noise, float2 fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetShake(ref noise, frame);
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            var instance2 = ShakeState.lerp(startInstance, endInstance, t);
            return instance2.GetShake(ref noise, frame);
        }
        
        public static float GetScreenLimit(int frame, float time, ref NativeSortedList<int, ScreenLimitKeyState> states)
        {
            if (states.Length == 0) return CameraMath.GetRealAspect(); // default value - real aspect
            
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return instance.GetGameAspect();
            }

            // 2 elements case
            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);
            
            var startValue = startInstance.GetGameAspect();
            var endValue = endInstance.GetGameAspect();
            
            var t = GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        // --------------------------------------------------------------------------------------------------
        // Global (with local time, for instances)
        // --------------------------------------------------------------------------------------------------
        
        public static int GetGlobalInt<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<IntKeyState> slice, ref FastNoise noise, int fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetInt(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetInt(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetInt(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return (int)math.lerp(startValue, endValue, t);
        }
        
        public static float GetGlobalFloat<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<FloatKeyState> slice, ref FastNoise noise, float fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetFloat(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetFloat(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetFloat(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float2 GetGlobalFloat2<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Float2KeyState> slice, ref FastNoise noise, float2 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetFloat2(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetFloat2(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetFloat2(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float3 GetGlobalFloat3<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Float3KeyState> slice, ref FastNoise noise, float3 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetFloat3(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetFloat3(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetFloat3(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float4 GetGlobalFloat4<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Float4KeyState> slice, ref FastNoise noise, float4 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetFloat4(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetFloat4(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetFloat4(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float4 GetGlobalColor4<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Color4KeyState> slice, ref FastNoise noise, ref ThemeMatrix themeMatrix, float4 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetColor4(ref noise, ref themeMatrix, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetColor4(ref noise, ref themeMatrix, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetColor4(ref noise, ref themeMatrix, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float4x4 GetGlobalColor4X4<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Color4X4KeyState> slice, ref FastNoise noise, ref ThemeMatrix themeMatrix, float4x4 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetColor4X4(ref noise, ref themeMatrix, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetColor4X4(ref noise, ref themeMatrix, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetColor4X4(ref noise, ref themeMatrix, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return BHMath.Lerp(startValue, endValue, t);
        }
        
        public static float4 GetGlobalUV<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<Float4KeyState> slice, ref FastNoise noise, float4 fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindBoundIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.frame, instance.GetStartFrame());
                return state.GetFloat4(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.frame, instance.GetStartFrame());
            var startValue = startState.GetFloat4(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.frame == endState.frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.frame, instance.GetStartFrame());
            var endValue = endState.GetFloat4(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.time, endState.time, endState.ease);
            return math.lerp(startValue, endValue, t);
        }
        
        internal static float GetLerpT(float time, float startTime,
            float startStateTime, float endStateTime, EaseType endEase)
        {
            time = FrameUtils.ToLocalTime(time, startTime);
            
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