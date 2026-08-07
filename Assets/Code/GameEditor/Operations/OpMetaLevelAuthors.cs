using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Meta;
using BH.SDK.Utils;

namespace BH.GameEditor.Operations
{
    // Replaces the whole author list rather than editing one entry. UpdateValueOperation has no
    // notion of a key into a collection, the list is small, and every commit from the metadata form
    // is debounced anyway - so one undo step per commit, and no new base class.
    //
    // Both GetValue and SetValue copy. Without that the operation's cached "previous value" would be
    // the live list itself, and every later edit would mutate the snapshot the undo buffer is
    // holding: the first Undo would look right and the second would restore whatever was typed since.

    public class OpMetaLevelAuthors : UpdateValueOperation<List<Author>>
    {
        public override string OperationNameKey => "op_meta_level-authors";

        public override bool ActiveMeta => true;
        protected override List<Author> GetValue(LevelMeta meta) => meta.LevelAuthors.CopyList();
        protected override void SetValue(LevelMeta meta, List<Author> value) => meta.LevelAuthors = value.CopyList();
    }
}
