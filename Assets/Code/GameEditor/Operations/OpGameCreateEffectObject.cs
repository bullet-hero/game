using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations
{
    public class OpGameCreateEffectObject : CreateObjectOperation<EffectObject>
    {
        public override string OperationNameKey => "op_game_create-effect-object";

        protected override void UpdateObject(EffectObject obj)
        {
            
        }
    }
}