using System;
using System.Linq;
using BH.Core.Extensions;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Core.Models.Groups
{
    public struct TextInstancesGroup : IDisposable
    {
        public NativeHashMap<ObjectId, TextInstance> TextInstances;
        public NativeListedHashMap<ObjectId, Color4KeyState> ClrStates;
        public NativeListedHashMap<ObjectId, FloatKeyState> FontSizeStates;
        public NativeListedHashMap<ObjectId, TextEffectKeyState> FillmentStates;
        public NativeListedHashMap<ObjectId, TextEffectKeyState> AppearingStates;

        // The display string itself is NOT here - it lives in Core's TextRegistry, which every
        // Add/Remove below writes through. This group is read by BuildInstancesJob, so it has to
        // stay unmanaged, and a string is not; keeping one as a FixedString made the SDK's character
        // limit and the runtime's disagree and cost a copy of it per text per frame. The registry is
        // threaded in as a parameter rather than held as a field for the same reason - see
        // TextRegistry's own header.

        public void AddDefault(TextObject textObject, int framerate, TextRegistry textRegistry)
        {
            var textInstance = new TextInstance(textObject);

            var clr = textObject.Colors.Select(clr => new Color4KeyState(clr, framerate));
            var fontSizes = textObject.FontSizes.Select(floatKey => new FloatKeyState(floatKey, framerate));
            var fillments = textObject.Fillments.Select(key => new TextEffectKeyState(key, framerate));
            var appearings = textObject.Appearings.Select(key => new TextEffectKeyState(key, framerate));

            TextInstances.Add(textObject.ObjectId, textInstance);
            // The AUTHORED IString, not a resolved string: the registry keeps it so a language switch
            // can re-resolve in place instead of needing the level walked again.
            textRegistry.Set(textObject.ObjectId, textObject.Text, textObject.AppearingMask);
            ClrStates.AddRange(textObject.ObjectId, clr, textObject.Colors.Count);
            FontSizeStates.AddRange(textObject.ObjectId, fontSizes, textObject.FontSizes.Count);
            FillmentStates.AddRange(textObject.ObjectId, fillments, textObject.Fillments.Count);
            AppearingStates.AddRange(textObject.ObjectId, appearings, textObject.Appearings.Count);
        }

        // Inframe text (the editor's avatar, overlays) gets one keyframe per field and no per-character
        // effects at all - an empty Fillment/Appearing track reads as "off" through TextRules'
        // fallbacks, which is exactly right for something that is never animated.
        //
        // "Empty" still means a REGISTERED key with a zero-length list, not a missing one:
        // BuildInstancesJob reads every track with GetSlice, which throws on an absent key rather
        // than handing back an empty slice. AddDefault gets this for free because AddRange registers
        // the key even at count 0; here it has to be said out loud, and leaving either line out
        // crashes the job the moment an avatar or an overlay enters the frame.
        public void AddInframe(ObjectId objectId, TextInstance textInstance,
            string text, float4 color, FloatKeyState fontSize, TextRegistry textRegistry)
        {
            TextInstances.Add(objectId, textInstance);
            textRegistry.Set(objectId, text, TextRules.AppearingMask_Default);
            var colorState = Color4KeyState.GetValue(color);
            ClrStates.Add(objectId, colorState);
            FontSizeStates.Add(objectId, fontSize);
            FillmentStates.AddRange(objectId);
            AppearingStates.AddRange(objectId);
        }
        /// <summary> Overwrites an existing object's authored display text
        /// (e.g. after editing TextObject.Text in the editor) - use Add/AddInframe when the object doesn't have an entry yet. </summary>
        public void SetText(ObjectId objectId, IString text, TextRegistry textRegistry)
            => textRegistry.SetText(objectId, text);
        
        /// <summary> Overwrites an existing object's appearing mask, keeping its text. </summary>
        public void SetAppearingMask(ObjectId objectId, string mask, TextRegistry textRegistry)
            => textRegistry.SetMask(objectId, mask);
        
        /// <summary> Overwrites an existing object's cached WordWrap
        /// (TextInstance is a read-modify-write value struct, not a reference). </summary>
        public void SetWordWrap(ObjectId objectId, bool wordWrap)
        {
            var instance = TextInstances[objectId];
            instance.WordWrap = wordWrap;
            TextInstances[objectId] = instance;
        }
        /// <summary> Overwrites an existing object's cached Horizontal/Vertical alignment together
        /// (TextInstance is a read-modify-write value struct, not a reference). </summary>
        public void SetAlignment(ObjectId objectId, TextObjectHorizontalAlignment horizontal, TextObjectVerticalAlignment vertical)
        {
            var instance = TextInstances[objectId];
            instance.HorizontalAlignment = horizontal;
            instance.VerticalAlignment = vertical;
            TextInstances[objectId] = instance;
        }
        /// <summary> Overwrites an existing object's cached FontResourceId
        /// (TextInstance is a read-modify-write value struct, not a reference) - doesn't touch the level's
        /// FontCharacters hint, same accepted scope as SetText not re-warming glyphs for newly-typed characters. </summary>
        public void SetFontResourceId(ObjectId objectId, FontResourceId fontResourceId)
        {
            var instance = TextInstances[objectId];
            instance.FontResourceId = fontResourceId;
            TextInstances[objectId] = instance;
        }
        public void Remove(ObjectId objectId, TextRegistry textRegistry)
        {
            TextInstances.Remove(objectId);
            textRegistry.Remove(objectId);
            ClrStates.Remove(objectId);
            FontSizeStates.Remove(objectId);
            FillmentStates.Remove(objectId);
            AppearingStates.Remove(objectId);
        }

        public TextInstancesGroup(int instancesCapacity, int keyframesCapacity)
        {
            TextInstances = new NativeHashMap<ObjectId, TextInstance>(instancesCapacity, Allocator.Persistent);
            ClrStates = new NativeListedHashMap<ObjectId, Color4KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            FontSizeStates = new NativeListedHashMap<ObjectId, FloatKeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            FillmentStates = new NativeListedHashMap<ObjectId, TextEffectKeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            AppearingStates = new NativeListedHashMap<ObjectId, TextEffectKeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextInstances.Dispose();
            ClrStates.Dispose();
            FontSizeStates.Dispose();
            FillmentStates.Dispose();
            AppearingStates.Dispose();
        }
    }
}