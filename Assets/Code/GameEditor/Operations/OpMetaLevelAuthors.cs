using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Meta;
using BH.SDK.Utils;

namespace BH.GameEditor.Operations
{
    // Replaces the whole list (UpdateValueOperation has no collection key; one undo step per debounced
    // commit). GetValue and SetValue both copy, or the cached "previous value" is the live list and the
    // second Undo restores later typing.

    public class OpMetaLevelAuthors : UpdateValueOperation<List<Author>>
    {
        public override string OperationNameKey => "op_meta_level-authors";

        public override bool ActiveMeta => true;
        protected override List<Author> GetValue(LevelMeta meta) => meta.LevelAuthors.CopyList();
        protected override void SetValue(LevelMeta meta, List<Author> value) => meta.LevelAuthors = value.CopyList();
    }
}
