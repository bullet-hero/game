using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Resources;

namespace BH.GameEditor.Operations
{
    // Only the REFERENCE is undoable, never the image file itself. Setting a logo copies the picked
    // file into the level folder as logo.png, and that copy is a filesystem write with no inverse -
    // exactly like BaseLevelResourceView copying a texture in. Removing therefore clears the Uri and
    // leaves the file where it is, so an undo has something to point back at.

    /// <summary>
    /// Which image LevelMeta.LevelLogo points at - the level's cover, shown in every level browser.
    /// </summary>
    public class OpMetaLevelLogo : UpdateValueOperation<ResourceKey>
    {
        public override string OperationNameKey => "op_meta_level-logo";

        public override bool ActiveMeta => true;
        protected override ResourceKey GetValue(LevelMeta meta) => meta.LevelLogo.Copy();
        protected override void SetValue(LevelMeta meta, ResourceKey value) => meta.LevelLogo = value.Copy();
    }
}
