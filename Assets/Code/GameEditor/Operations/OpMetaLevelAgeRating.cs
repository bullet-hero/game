using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;

namespace BH.GameEditor.Operations
{
    public class OpMetaLevelAgeRating : UpdateValueOperation<AgeRating>
    {
        public override string OperationNameKey => "op_meta_level-age-rating";

        public override bool ActiveMeta => true;
        protected override AgeRating GetValue(LevelMeta meta) => meta.LevelAgeRating;
        protected override void SetValue(LevelMeta meta, AgeRating value) => meta.LevelAgeRating = value;
    }
}
