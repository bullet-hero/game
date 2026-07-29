#if UNITY_EDITOR
using BH.Shared.Collections;
using BH.Shared.Primitives;
using UnityEditor;
using UnityEngine;

namespace BH.Shared.Editor
{
    // FixedBitArray8/16/32/64 share the exact same member shape (Get/Set/SetAll/Value), just
    // over different backing integer types - same "read one, understand all" duplication as
    // VoxelSpace2/3/4_32/64 (see Shared/CLAUDE.md), so each size gets a thin PropertyDrawer
    // subclass instead of a generic/reflection-based one.
    public abstract class FixedBitArrayDrawerBase : PropertyDrawer
    {
        private const float CellSize = 18f;
        private const float CellSpacing = 2f;
        private const float ButtonHeight = 18f;
        private const float RowSpacing = 2f;

        protected abstract int Length { get; }
        protected abstract bool GetBit(object boxedValue, int index);
        protected abstract object SetBit(object boxedValue, int index, bool bit);
        protected abstract object SetAll(object boxedValue, bool bit);
        protected abstract string FormatValue(object boxedValue);

        private int GridSide => Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(Length)));
        private int GridRows => Mathf.CeilToInt((float)Length / GridSide);

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUIUtility.singleLineHeight + RowSpacing // label
                 + ButtonHeight + RowSpacing // Enable All / Disable All
                 + GridRows * (CellSize + CellSpacing) // bit matrix
                 + EditorGUIUtility.singleLineHeight; // readonly value field
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var boxedValue = property.boxedValue;
            var y = position.y;

            var labelRect = new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(labelRect, label, EditorStyles.boldLabel);
            y += EditorGUIUtility.singleLineHeight + RowSpacing;

            var buttonWidth = (position.width - CellSpacing) * 0.5f;
            var enableRect = new Rect(position.x, y, buttonWidth, ButtonHeight);
            var disableRect = new Rect(position.x + buttonWidth + CellSpacing, y, buttonWidth, ButtonHeight);

            if (GUI.Button(enableRect, "Enable All"))
            {
                boxedValue = SetAll(boxedValue, true);
                property.boxedValue = boxedValue;
            }
            if (GUI.Button(disableRect, "Disable All"))
            {
                boxedValue = SetAll(boxedValue, false);
                property.boxedValue = boxedValue;
            }
            y += ButtonHeight + RowSpacing;

            var gridSide = GridSide;
            for (var index = 0; index < Length; index++)
            {
                var row = index / gridSide;
                var col = index % gridSide;
                var cellRect = new Rect(
                    position.x + col * (CellSize + CellSpacing),
                    y + row * (CellSize + CellSpacing),
                    CellSize, CellSize);

                var bit = GetBit(boxedValue, index);
                EditorGUI.BeginChangeCheck();
                var newBit = EditorGUI.Toggle(cellRect, new GUIContent(string.Empty, index.ToString()), bit);
                if (EditorGUI.EndChangeCheck())
                {
                    boxedValue = SetBit(boxedValue, index, newBit);
                    property.boxedValue = boxedValue;
                }
            }
            y += GridRows * (CellSize + CellSpacing);

            var valueRect = new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight);
            using (new EditorGUI.DisabledScope(true))
                EditorGUI.TextField(valueRect, "Value", FormatValue(boxedValue));

            EditorGUI.EndProperty();
        }

        protected static string FormatUnsigned(ulong value, int bitLength)
        {
            var hexDigits = Mathf.Max(1, bitLength / 4);
            return $"{value} (0x{value.ToString("X" + hexDigits)})";
        }
    }

    [CustomPropertyDrawer(typeof(FixedBitArray8))]
    public sealed class FixedBitArray8Drawer : FixedBitArrayDrawerBase
    {
        protected override int Length => FixedBitArray8.Length;
        protected override bool GetBit(object boxedValue, int index) => ((FixedBitArray8)boxedValue).Get(index);

        protected override object SetBit(object boxedValue, int index, bool bit)
        {
            var value = (FixedBitArray8)boxedValue;
            value.Set(index, bit);
            return value;
        }

        protected override object SetAll(object boxedValue, bool bit)
        {
            var value = (FixedBitArray8)boxedValue;
            value.SetAll(bit);
            return value;
        }

        protected override string FormatValue(object boxedValue) =>
            FormatUnsigned(((FixedBitArray8)boxedValue).Value, Length);
    }

    [CustomPropertyDrawer(typeof(FixedBitArray16))]
    public sealed class FixedBitArray16Drawer : FixedBitArrayDrawerBase
    {
        protected override int Length => FixedBitArray16.Length;
        protected override bool GetBit(object boxedValue, int index) => ((FixedBitArray16)boxedValue).Get(index);

        protected override object SetBit(object boxedValue, int index, bool bit)
        {
            var value = (FixedBitArray16)boxedValue;
            value.Set(index, bit);
            return value;
        }

        protected override object SetAll(object boxedValue, bool bit)
        {
            var value = (FixedBitArray16)boxedValue;
            value.SetAll(bit);
            return value;
        }

        protected override string FormatValue(object boxedValue) =>
            FormatUnsigned(((FixedBitArray16)boxedValue).Value, Length);
    }

    [CustomPropertyDrawer(typeof(FixedBitArray32))]
    public sealed class FixedBitArray32Drawer : FixedBitArrayDrawerBase
    {
        protected override int Length => FixedBitArray32.Length;
        protected override bool GetBit(object boxedValue, int index) => ((FixedBitArray32)boxedValue).Get(index);

        protected override object SetBit(object boxedValue, int index, bool bit)
        {
            var value = (FixedBitArray32)boxedValue;
            value.Set(index, bit);
            return value;
        }

        protected override object SetAll(object boxedValue, bool bit)
        {
            var value = (FixedBitArray32)boxedValue;
            value.SetAll(bit);
            return value;
        }

        protected override string FormatValue(object boxedValue) =>
            FormatUnsigned(((FixedBitArray32)boxedValue).Value, Length);
    }

    [CustomPropertyDrawer(typeof(FixedBitArray64))]
    public sealed class FixedBitArray64Drawer : FixedBitArrayDrawerBase
    {
        protected override int Length => FixedBitArray64.Length;
        protected override bool GetBit(object boxedValue, int index) => ((FixedBitArray64)boxedValue).Get(index);

        protected override object SetBit(object boxedValue, int index, bool bit)
        {
            var value = (FixedBitArray64)boxedValue;
            value.Set(index, bit);
            return value;
        }

        protected override object SetAll(object boxedValue, bool bit)
        {
            var value = (FixedBitArray64)boxedValue;
            value.SetAll(bit);
            return value;
        }

        protected override string FormatValue(object boxedValue) =>
            FormatUnsigned(((FixedBitArray64)boxedValue).Value, Length);
    }
}
#endif
