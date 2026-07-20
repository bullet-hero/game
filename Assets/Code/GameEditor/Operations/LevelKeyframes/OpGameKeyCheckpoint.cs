using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.Shared.Collections;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    public class OpGameKeyCheckpoint : LevelKeyframeOperation<Checkpoint, CheckpointKeyState>
    {
        protected override List<Checkpoint> GetKeyframes(Level level) => level.Game.Events.Checkpoints;
        protected override NativeSortedList<int, CheckpointKeyState> GetGroup(ref LevelState levelState) => levelState.Player.Checkpoints;
        protected override CheckpointKeyState ToState(Checkpoint keyframe, int framerate) => new(keyframe, framerate);

        protected override string AddNameKey => "op_key_game_checkpoint_add";
        protected override string RemoveNameKey => "op_key_game_checkpoint_remove";
        protected override string MoveNameKey => "op_key_game_checkpoint_move";
    }
}
