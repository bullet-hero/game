using System;
using System.Linq;
using BH.Core.Extensions;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.SDK.Models.Objects;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Core.Models.Groups
{
    public struct TextInstancesGroup : IDisposable
    {
        public NativeHashMap<int, TextInstance> TextInstances;
        public NativeHashMap<int, FixedString512Bytes> Texts;
        public NativeListedHashMap<int, Color4KeyState> ClrStates;
        public NativeListedHashMap<int, FloatKeyState> FontSizeStates;

        public void AddDefault(TextObject textObject, int framerate, FontCharacterCache fontCharacterCache)
        {
            var textInstance = new TextInstance(textObject);
            var text = textObject.Text.ToStringItem();
            var clr = textObject.Colors.Select(clr => new Color4KeyState(clr, framerate));
            var fontSizes = textObject.FontSizes.Select(floatKey => new FloatKeyState(floatKey, framerate));
            
            TextInstances.Add(textObject.ObjectId, textInstance);
            fontCharacterCache.Add(textObject.FontResourceId, text);
            Texts.Add(textObject.ObjectId, text.TruncateToFixedString<FixedString512Bytes>());
            ClrStates.AddRange(textObject.ObjectId, clr, textObject.Colors.Count);
            FontSizeStates.AddRange(textObject.ObjectId, fontSizes, textObject.FontSizes.Count);
        }
        public void AddInframe(int objectId, TextInstance textInstance,
            string text, float4 color, FloatKeyState fontSize)
        {
            TextInstances.Add(objectId, textInstance);
            // skip _fontCharacterCache
            Texts.Add(objectId, text.TruncateToFixedString<FixedString512Bytes>());
            var colorState = Color4KeyState.GetValue(color);
            ClrStates.Add(objectId, colorState);
            FontSizeStates.Add(objectId, fontSize);
        }
        public void Remove(int objectId)
        {
            TextInstances.Remove(objectId);
            Texts.Remove(objectId);
            ClrStates.Remove(objectId);
            FontSizeStates.Remove(objectId);
        }
        
        public TextInstancesGroup(int instancesCapacity, int keyframesCapacity)
        {
            TextInstances = new NativeHashMap<int, TextInstance>(instancesCapacity, Allocator.Persistent);
            Texts = new NativeHashMap<int, FixedString512Bytes>(instancesCapacity, Allocator.Persistent);
            ClrStates = new NativeListedHashMap<int, Color4KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            FontSizeStates = new NativeListedHashMap<int, FloatKeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextInstances.Dispose();
            Texts.Dispose();
            ClrStates.Dispose();
            FontSizeStates.Dispose();
        }
    }
}