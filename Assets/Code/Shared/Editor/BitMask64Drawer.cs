#if UNITY_EDITOR
using BH.Shared.Collections;
using BH.Shared.Primitives;
using UnityEditor;
using UnityEngine;

namespace BH.Shared.Editor
{
    // BitMask64 is not a plain bitset like FixedBitArray8/16/32/64 (see FixedBitArrayDrawer.cs) -
    // the top 2 bits (AllowMultipleIndex/AllowEmptyIndex) are selection-policy flags, not data, so
    // they're excluded from the matrix (only BitMask64.Length == 62 data bits are shown). Per-cell
    // toggling goes through Get/Set, which already self-corrects for allowMultiple/allowEmpty;
    // Enable All/Disable All go through the Value setter (also self-correcting) instead of writing
    // raw bits directly, so the drawer can never produce a state BitMask64.IsValid would reject.
    [CustomPropertyDrawer(typeof(BitMask64))]
    public sealed class BitMask64Drawer : PropertyDrawer
    {
        private const float CellSize = 18f;
        private const float CellSpacing = 2f;
        private const float ButtonHeight = 18f;
        private const float RowSpacing = 2f;

        private static readonly int GridSide = Mathf.CeilToInt(Mathf.Sqrt(BitMask64.Length));
        private static readonly int GridRows = Mathf.CeilToInt((float)BitMask64.Length / GridSide);

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUIUtility.singleLineHeight + RowSpacing // label
                 + EditorGUIUtility.singleLineHeight + RowSpacing // AllowMultiple / AllowEmpty / Count info
                 + ButtonHeight + RowSpacing // Enable All / Disable All
                 + GridRows * (CellSize + CellSpacing) // 62-bit matrix
                 + EditorGUIUtility.singleLineHeight; // readonly value field
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var value = (BitMask64)property.boxedValue;
            var y = position.y;

            var labelRect = new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(labelRect, label, EditorStyles.boldLabel);
            y += EditorGUIUtility.singleLineHeight + RowSpacing;

            var infoRect = new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(infoRect,
                $"AllowMultiple: {value.AllowMultiple}   AllowEmpty: {value.AllowEmpty}   Count: {value.Count()}",
                EditorStyles.miniLabel);
            y += EditorGUIUtility.singleLineHeight + RowSpacing;

            var buttonWidth = (position.width - CellSpacing) * 0.5f;
            var enableRect = new Rect(position.x, y, buttonWidth, ButtonHeight);
            var disableRect = new Rect(position.x + buttonWidth + CellSpacing, y, buttonWidth, ButtonHeight);

            if (GUI.Button(enableRect, "Enable All"))
            {
                value.Value = BitMask64.ConstValueMask;
                property.boxedValue = value;
            }
            if (GUI.Button(disableRect, "Disable All"))
            {
                value.Value = BitMask64.ConstNone;
                property.boxedValue = value;
            }
            y += ButtonHeight + RowSpacing;

            for (var index = 0; index < BitMask64.Length; index++)
            {
                var row = index / GridSide;
                var col = index % GridSide;
                var cellRect = new Rect(
                    position.x + col * (CellSize + CellSpacing),
                    y + row * (CellSize + CellSpacing),
                    CellSize, CellSize);

                var bit = value.Get(index);
                EditorGUI.BeginChangeCheck();
                var newBit = EditorGUI.Toggle(cellRect, new GUIContent(string.Empty, index.ToString()), bit);
                if (EditorGUI.EndChangeCheck())
                {
                    // Set() already enforces allowMultiple/allowEmpty (mirrors the struct's own
                    // invariant-preserving logic) - don't replicate that correction here.
                    value.Set(index, newBit);
                    property.boxedValue = value;
                }
            }
            y += GridRows * (CellSize + CellSpacing);

            var valueRect = new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight);
            using (new EditorGUI.DisabledScope(true))
                EditorGUI.TextField(valueRect, "Value", $"{value.Value} (0x{value.Value:X16})");

            EditorGUI.EndProperty();
        }
    }
}
#endif
