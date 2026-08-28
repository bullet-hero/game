using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.SDK.Models;

namespace BH.GameEditor.Operations
{
    // COPIES ON BOTH SIDES, and that is not defensiveness. UpdateValueOperation caches the previous
    // value to undo with, so handing it the model's own List would cache a reference to the very
    // list the next edit mutates - the undo would then restore the list into itself and change
    // nothing. Every other Op* here copies for the same reason; the ones taking an int simply get it
    // for free.

    /// <summary> Sets the level's filter tags. </summary>
    public class OpMetaLevelTags : UpdateValueOperation<List<string>>
    {
        public override string OperationNameKey => "op_meta_level-tags";

        public override bool ActiveMeta => true;
        protected override List<string> GetValue(LevelMeta meta) => new(meta.LevelTags);
        protected override void SetValue(LevelMeta meta, List<string> value) =>
            meta.LevelTags = new List<string>(value);
    }
}
