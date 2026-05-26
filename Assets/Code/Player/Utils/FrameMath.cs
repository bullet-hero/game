using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Keyframes;
using BH.Core.Models.Values;
using BH.Core.Utils;
using BH.SDK.Models.Enum;
using BH.Shared;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player.Utils
{
    public static class FrameMath
    {
        // --------------------------------------------------------------------------------------------------
        // Local (with global time, for general purpose)
        // --------------------------------------------------------------------------------------------------
        
        public static ThemeMatrix GetTheme(int frame, float time, ref ThemesGroup themesGroup)
        {
            if (themesGroup.Keyframes.Length == 0) return ThemeMatrix.Default;
            var slice = new NativeSlice<ThemeState>(themesGroup.Keyframes.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return themesGroup.Matrices[instance.ThemeIndex];
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = themesGroup.Matrices[startInstance.ThemeIndex];
            var endValue = themesGroup.Matrices[endInstance.ThemeIndex];
            
            var t = GetLerpT(time, startInstance.Time, endInstance.Time, endInstance.Ease);
            return ThemeMatrix.lerp(startValue, endValue, t);
        }
        
        public static float2 GetPos(int frame, float time, ref NativeList<PosState> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return PosState.Default;
            
            var slice = new NativeSlice<PosState>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat2(ref noise, instance.Frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetFloat2(ref noise, startInstance.Frame);
            var endValue = endInstance.GetFloat2(ref noise, endInstance.Frame);
            
            var t = GetLerpT(time, startInstance.Time, endInstance.Time, endInstance.Ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float GetRot(int frame, float time, ref NativeList<RotState> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return RotState.Default;
            
            var slice = new NativeSlice<RotState>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat(ref noise, instance.Frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetFloat(ref noise, startInstance.Frame);
            var endValue = endInstance.GetFloat(ref noise, endInstance.Frame);
            
            var t = GetLerpT(time, startInstance.Time, endInstance.Time, endInstance.Ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float2 GetSca(int frame, float time, ref NativeList<ScaState> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return ScaState.Default;
            
            var slice = new NativeSlice<ScaState>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat2(ref noise, instance.Frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetFloat2(ref noise, startInstance.Frame);
            var endValue = endInstance.GetFloat2(ref noise, endInstance.Frame);
            
            var t = GetLerpT(time, startInstance.Time, endInstance.Time, endInstance.Ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetClr(int frame, float time, ref NativeList<ClrState> instances, 
            ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            if (instances.Length == 0) return ClrState.Default;
            
            var slice = new NativeSlice<ClrState>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetColor(ref noise, ref themeMatrix, frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetColor(ref noise, ref themeMatrix, frame);
            var endValue = endInstance.GetColor(ref noise, ref themeMatrix, frame);
            
            var t = GetLerpT(time, startInstance.Time, endInstance.Time, endInstance.Ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float2 GetShake(int frame, float time, ref NativeList<ShakeState> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return ShakeState.Default;
            
            var slice = new NativeSlice<ShakeState>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetShake(ref noise, frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var t = GetLerpT(time, startInstance.Time, endInstance.Time, endInstance.Ease);
            var instance2 = ShakeState.lerp(startInstance, endInstance, t);
            return instance2.GetShake(ref noise, frame);
        }
        
        public static float GetZoom(int frame, float time, ref NativeList<ZoomState> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return ZoomState.Default;
            
            var slice = new NativeSlice<ZoomState>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetZoom(ref noise);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetZoom(ref noise);
            var endValue = endInstance.GetZoom(ref noise);
            
            var t = GetLerpT(time, startInstance.Time, endInstance.Time, endInstance.Ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float GetFloat(int frame, float time,
            ref NativeSlice<FloatKeyState> slice, ref FastNoise noise, float fallbackValue)
        {
            if (slice.Length == 0) return fallbackValue;
            
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat(ref noise, frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetFloat(ref noise, frame);
            var endValue = endInstance.GetFloat(ref noise, frame);
            
            var t = GetLerpT(time, startInstance.Time, endInstance.Time, endInstance.Ease);
            return math.lerp(startValue, endValue, t);
        }
        
        // --------------------------------------------------------------------------------------------------
        // Global (with local time, for instances)
        // --------------------------------------------------------------------------------------------------
        
        public static void GetGlobalPos<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<PosState> slice, ref FastNoise noise, out float2 pos, out float2 anchor)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0)
            {
                pos = PosState.Default;
                anchor = AlignmentState.Default;
                return;
            }
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindMatchIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.Frame, instance.GetStartFrame());
                pos = state.GetFloat2(ref noise, stateFrame);
                anchor = state.Anchor.GetFloat2(ref noise, stateFrame);
                return;
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.Frame, instance.GetStartFrame());
            var startValue = startState.GetFloat2(ref noise, startStateFrame);
            var startAnchor = startState.Anchor.GetFloat2(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.Frame == endState.Frame)
            {
                pos = startValue;
                anchor = startAnchor;
                return;
            }
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.Frame, instance.GetStartFrame());
            var endValue = endState.GetFloat2(ref noise, endStateFrame);
            var endAnchor = endState.Anchor.GetFloat2(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.Time, endState.Time, endState.Ease);
            pos = math.lerp(startValue, endValue, t);
            anchor = math.lerp(startAnchor, endAnchor, t);
        }
        
        public static float2 GetGlobalPos<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<PosState> slice, ref FastNoise noise)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return PosState.Default;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindMatchIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.Frame, instance.GetStartFrame());
                return state.GetFloat2(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.Frame, instance.GetStartFrame());
            var startValue = startState.GetFloat2(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.Frame == endState.Frame) return startValue;
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.Frame, instance.GetStartFrame());
            var endValue = endState.GetFloat2(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.Time, endState.Time, endState.Ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float2 GetGlobalAnchor<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<PosState> slice, ref FastNoise noise)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return AlignmentState.CenterMiddle;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindMatchIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.Frame, instance.GetStartFrame());
                return state.Anchor.GetFloat2(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.Frame, instance.GetStartFrame());
            var startValue = startState.Anchor.GetFloat2(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.Frame == endState.Frame) return startValue;
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.Frame, instance.GetStartFrame());
            var endValue = endState.Anchor.GetFloat2(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.Time, endState.Time, endState.Ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float GetGlobalRot<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<RotState> slice, ref FastNoise noise)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return RotState.Default;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindMatchIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.Frame, instance.GetStartFrame());
                return state.GetFloat(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.Frame, instance.GetStartFrame());
            var startValue = startState.GetFloat(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.Frame == endState.Frame) return startValue;
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.Frame, instance.GetStartFrame());
            var endValue = endState.GetFloat(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.Time, endState.Time, endState.Ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float2 GetGlobalSca<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<ScaState> slice, ref FastNoise noise)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return ScaState.Default;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindMatchIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.Frame, instance.GetStartFrame());
                return state.GetFloat2(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.Frame, instance.GetStartFrame());
            var startValue = startState.GetFloat2(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.Frame == endState.Frame) return startValue;
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.Frame, instance.GetStartFrame());
            var endValue = endState.GetFloat2(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.Time, endState.Time, endState.Ease);
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetGlobalClr<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<ClrState> slice, ref FastNoise noise, ref ThemeMatrix themeMatrix)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return ClrState.Default;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindMatchIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.Frame, instance.GetStartFrame());
                return state.GetColor(ref noise, ref themeMatrix, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.Frame, instance.GetStartFrame());
            var startValue = startState.GetColor(ref noise, ref themeMatrix, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.Frame == endState.Frame) return startValue;

            var endStateFrame = FrameUtils.ToGlobalFrame(endState.Frame, instance.GetStartFrame());
            var endValue = endState.GetColor(ref noise, ref themeMatrix, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.Time, endState.Time, endState.Ease);
            return math.lerp(startValue, endValue, t);
        }
        
        public static float GetGlobalFloat<TInstance>(int frame, float time, ref TInstance instance,
            ref NativeSlice<FloatKeyState> slice, ref FastNoise noise, float fallbackValue)
            where TInstance : unmanaged, IInstanceState
        {
            if (slice.Length == 0) return fallbackValue;
            
            var localFrame = FrameUtils.ToLocalFrame(frame, instance.GetStartFrame());
            LevelPlayerMath.FindMatchIndexes(ref slice, localFrame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var state = slice[lowestIndex];
                var stateFrame = FrameUtils.ToGlobalFrame(state.Frame, instance.GetStartFrame());
                return state.GetFloat(ref noise, stateFrame);
            }
            
            // 2 elements case
            var startState = slice[lowestIndex];
            var endState = slice[highestIndex];
            
            var startStateFrame = FrameUtils.ToGlobalFrame(startState.Frame, instance.GetStartFrame());
            var startValue = startState.GetFloat(ref noise, startStateFrame);
            
            // case if elements stay at same frame, lerp for them doesn't work, use start value
            if (startState.Frame == endState.Frame) return startValue;
            
            var endStateFrame = FrameUtils.ToGlobalFrame(endState.Frame, instance.GetStartFrame());
            var endValue = endState.GetFloat(ref noise, endStateFrame);
            
            var t = GetLerpT(time, instance.GetStartTime(), startState.Time, endState.Time, endState.Ease);
            return math.lerp(startValue, endValue, t);
        }
        
        
        private static float GetLerpT(float time, float startTime,
            float startStateTime, float endStateTime, EaseType endEase)
        {
            time = FrameUtils.ToLocalTime(time, startTime);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startStateTime) / (endStateTime - startStateTime);
            t = Easings.Get(t, endEase); // take ease from end
            return t;
        }
        private static float GetLerpT(float time, float startStateTime, float endStateTime, EaseType endEase)
        {
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startStateTime) / (endStateTime - startStateTime);
            t = Easings.Get(t, endEase); // take ease from end
            return t;
        }
    }
}