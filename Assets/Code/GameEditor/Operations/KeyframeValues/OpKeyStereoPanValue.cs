using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.KeyframeValues
{
    public class OpKeyStereoPanValue : AudioKeyframeValueOperation<FloatKey, FloatKeyState>
    {
        protected override List<FloatKey> GetKeyframes(LevelTrack track) => track.Effects.StereoPans;
        protected override NativeListedHashMap<AudioId, FloatKeyState> GetGroup(ref LevelState levelState)
            => levelState.Audio.StereoPanStates;
        protected override FloatKeyState ToState(FloatKey keyframe, int framerate) => new(keyframe, framerate);
    }
}
