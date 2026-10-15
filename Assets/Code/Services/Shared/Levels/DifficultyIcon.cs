using BH.SDK.Rules;
using BH.Shared.Localization;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Levels
{
    // The picture is a USS class per tier (Style.uss, "difficulty-icon"), derived from the enum the way
    // EnumKeys derives a key. Cells are pooled, so the previous tier's class is always taken off first.

    /// <summary> A level's difficulty as its tier's icon; hidden when the level is not rated. </summary>
    [UxmlElement("DifficultyIcon")]
    public partial class DifficultyIcon : VisualElement
    {
        public const string UssClassName = "difficulty-icon";

        private string _tierClass;

        public DifficultyIcon()
        {
            AddToClassList(UssClassName);
            pickingMode = PickingMode.Ignore;
            Value = DifficultyRules.Undefined;
        }

        /// <summary> The stored difficulty, read through <see cref="DifficultyRules.Read"/>. </summary>
        public int Value
        {
            set
            {
                var tier = DifficultyRules.Read(value);

                if (!string.IsNullOrEmpty(_tierClass)) RemoveFromClassList(_tierClass);
                _tierClass = tier == DifficultyTier.Undefined ? null : ClassOf(tier);
                if (_tierClass != null) AddToClassList(_tierClass);

                style.display = _tierClass == null ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        /// <summary> The USS class drawing <paramref name="tier"/>, e.g. "difficulty-icon--downpour". </summary>
        public static string ClassOf(DifficultyTier tier)
            => UssClassName + "--" + EnumKeys.ToKebabCase(tier.ToString());
    }
}
