using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.SDK.Models;

namespace BH.GameEditor.Operations
{
    // Copies on both sides: UpdateValueOperation caches the previous value, so handing it the model's own
    // List would undo by restoring the list into itself.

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
