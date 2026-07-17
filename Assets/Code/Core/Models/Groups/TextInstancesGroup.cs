using System;
using System.Linq;
using BH.Core.Extensions;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.SDK.Models.Enum.Text;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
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
        /// <summary> Overwrites an existing object's runtime-resolved display text (e.g. after editing TextObject.Text in the editor) - use Add/AddInframe when the object doesn't have an entry yet. </summary>
        public void SetText(ObjectId objectId, string text) => Texts[objectId] = text.TruncateToFixedString<FixedString512Bytes>();
        /// <summary> Overwrites an existing object's cached WordWrap (TextInstance is a read-modify-write value struct, not a reference). </summary>
        public void SetWordWrap(ObjectId objectId, bool wordWrap)
        {
            var instance = TextInstances[objectId];
            instance.WordWrap = wordWrap;
            TextInstances[objectId] = instance;
        }
        /// <summary> Overwrites an existing object's cached Horizontal/Vertical alignment together (TextInstance is a read-modify-write value struct, not a reference). </summary>
        public void SetAlignment(ObjectId objectId, TextObjectHorizontalAlignment horizontal, TextObjectVerticalAlignment vertical)
        {
            var instance = TextInstances[objectId];
            instance.HorizontalAlignment = horizontal;
            instance.VerticalAlignment = vertical;
            TextInstances[objectId] = instance;
        }
        /// <summary> Overwrites an existing object's cached FontResourceId (TextInstance is a read-modify-write value struct, not a reference) - doesn't touch FontCharacterCache, same accepted scope as SetText not re-warming glyphs for newly-typed characters. </summary>
        public void SetFontResourceId(ObjectId objectId, FontResourceId fontResourceId)
        {
            var instance = TextInstances[objectId];
            instance.FontResourceId = fontResourceId;
            TextInstances[objectId] = instance;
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