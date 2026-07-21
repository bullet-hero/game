using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    public class OpGameKeyCheckpointValue : LevelKeyframeValueOperation<Checkpoint, CheckpointKeyState>
    {
        protected override List<Checkpoint> GetKeyframes(Level level) => level.Game.Events.Checkpoints;
        protected override NativeSortedList<int, CheckpointKeyState> GetGroup(ref LevelState levelState) => levelState.Player.Checkpoints;
        protected override CheckpointKeyState ToState(Checkpoint keyframe, int framerate) => new(keyframe, framerate);
    }
}
