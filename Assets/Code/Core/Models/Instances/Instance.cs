using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.Shared.Utils;
using Object = BH.SDK.Models.Objects.Object;

namespace BH.Core.Models.Instances
{
    [Serializable]
    public struct Instance : IInstanceState
    {
        public int startFrame; // 4 bytes
        public int endFrame; // 4 bytes
        public float startTime; // 4 bytes
        public float endTime; // 4 bytes
        public bool visible; // 1 byte
        public ObjectType type; // 1 byte
        
        public Instance(Object obj, ObjectType type, int framerate)
        {
            visible = obj.Visible;
            startFrame = obj.StartFrame;
            endFrame = obj.EndFrame;
            startTime = FrameUtils.ToTime(obj.StartFrame, framerate);
            endTime = FrameUtils.ToTime(obj.EndFrame, framerate);
            this.type = type;
        }
        public Instance(bool visible, int startFrame, int endFrame, float startTime, float endTime, ObjectType type)
        {
            this.visible = visible;
            this.startFrame = startFrame;
            this.endFrame = endFrame;
            this.startTime = startTime;
            this.endTime = endTime;
            this.type = type;
        }
        public Instance(bool visible, ObjectType type)
        {
            this.visible = visible;
            startFrame = 0;
            endFrame = 0;
            startTime = 0f;
            endTime = 0f;
            this.type = type;
        }

        public static Instance GetObject(bool visible) => new(visible, ObjectType.Object);
        public static Instance GetRect(bool visible) => new(visible, ObjectType.RectObject);
        public static Instance GetTexture(bool visible) => new(visible, ObjectType.Texture);
        public static Instance GetEffect(bool visible) => new(visible, ObjectType.Effect);
        public static Instance GetText(bool visible) => new(visible, ObjectType.Text);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IInstanceState.GetStartFrame() => startFrame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IInstanceState.GetEndFrame() => endFrame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IInstanceState.GetStartTime() => startTime;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IInstanceState.GetEndTime() => endTime;
    }
}