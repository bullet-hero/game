using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.Keyframes
{
    public class OpKeyStereoPan : AudioKeyframeOperation<FloatKey, FloatKeyState>
    {
        protected override List<FloatKey> GetKeyframes(LevelTrack track) => track.Effects.StereoPans;
        protected override NativeListedHashMap<AudioId, FloatKeyState> GetGroup(ref LevelState levelState)
            => levelState.Audio.StereoPanStates;
        protected override FloatKeyState ToState(FloatKey keyframe, int framerate) => new(keyframe, framerate);

        protected override FloatKey BuildNewKeyframe(LevelTrack track, int frame)
        {
            var nearest = FindNearest(track.Effects.StereoPans, frame);
            var value = nearest != null ? nearest.Value.Copy() : new FloatValue(AudioRules.StereoPanDefault);
            return new FloatKey(value, frame, FrameRules.DefaultEase);
        }
    }
}
