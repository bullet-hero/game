using System;
using System.Linq;
using BH.Core.Extensions;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Core.Models.Groups
{
    public struct TextInstancesGroup : IDisposable
    {
        public NativeHashMap<ObjectId, TextInstance> TextInstances;
        public NativeHashMap<ObjectId, FixedString512Bytes> Texts;
        public NativeListedHashMap<ObjectId, Color4KeyState> ClrStates;
        public NativeListedHashMap<ObjectId, FloatKeyState> FontSizeStates;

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
        public void AddInframe(ObjectId objectId, TextInstance textInstance,
            string text, float4 color, FloatKeyState fontSize)
        {
            TextInstances.Add(objectId, textInstance);
            // skip _fontCharacterCache
            Texts.Add(objectId, text.TruncateToFixedString<FixedString512Bytes>());
            var colorState = Color4KeyState.GetValue(color);
            ClrStates.Add(objectId, colorState);
            FontSizeStates.Add(objectId, fontSize);
        }
        public void Remove(ObjectId objectId)
        {
            TextInstances.Remove(objectId);
            Texts.Remove(objectId);
            ClrStates.Remove(objectId);
            FontSizeStates.Remove(objectId);
        }
        
        public TextInstancesGroup(int instancesCapacity, int keyframesCapacity)
        {
            TextInstances = new NativeHashMap<ObjectId, TextInstance>(instancesCapacity, Allocator.Persistent);
            Texts = new NativeHashMap<ObjectId, FixedString512Bytes>(instancesCapacity, Allocator.Persistent);
            ClrStates = new NativeListedHashMap<ObjectId, Color4KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            FontSizeStates = new NativeListedHashMap<ObjectId, FloatKeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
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