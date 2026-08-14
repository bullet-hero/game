using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates
{
    public struct ThemeKeyState : IKeyframeState
    {
        public ThemeId themeId;
        public int frame;
        public float time;
        public EaseType ease;
        
        public ThemeKeyState(ThemeKeyframe theme, int framerate)
        {
            frame = theme.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = theme.Ease;
            
            themeId = theme.ThemeId;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;
    }
}