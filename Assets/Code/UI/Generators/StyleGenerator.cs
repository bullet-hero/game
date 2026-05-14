#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NaughtyAttributes;
using UnityEngine;

namespace UI.Generators
{
    [CreateAssetMenu(menuName = "UI/Generators/" + nameof(StyleGenerator),
        fileName = nameof(StyleGenerator))]
    public class StyleGenerator : ScriptableObject
    {
        [Header("Settings")]
        public string propertySeparator = "-";
        public string propertyPrefix = "-";
        public string propertyPostfix = "color";
        
        [Header("Content")]
        public List<AlphaPropertyBinding> alphaProperties = new();
        public List<ColorBinding> colors = new();
        
        [Button]
        public void Generate()
        {
            var builder = new StringBuilder(1024);
            
            builder.AppendLine(":root { /* Auto-generated */");
            foreach (var colorBinding in colors)
                ProcessColor(colorBinding, builder);
            builder.AppendLine("}");

            Debug.Log(builder.ToString());
        }

        private void ProcessColor(ColorBinding binding, StringBuilder builder)
        {
            const string tab = "    ";
            builder.Append(tab);
            BuildProperty(builder, binding.colorName);
            builder.Append(": ");
            BuildRGB(builder, binding.color);
            builder.Append(";\n");

            if (binding.generateAlphaProperties)
            {
                foreach (var alphaBinding in alphaProperties)
                {
                    builder.Append(tab);
                    BuildProperty(builder, binding.colorName, alphaBinding.propertyName);
                    builder.Append(": ");
                    var alpha = binding.inverseAlphaProperties ? 1f - alphaBinding.value : alphaBinding.value;
                    BuildRGBA(builder, binding.color, alpha);
                    builder.Append(";\n");
                }
            }
            builder.AppendLine(tab);
        }
        private void BuildProperty(StringBuilder builder, params string[] parts)
        {
            builder.Append(propertyPrefix);
            builder.Append(propertySeparator);

            foreach (var part in parts)
            {
                builder.Append(part);
                builder.Append(propertySeparator);
            }
            builder.Append(propertyPostfix);
        }
        private void BuildRGB(StringBuilder builder, Color color)
        {
            const float byteValue = byte.MaxValue;
            builder.Append("rgb(");
            builder.Append((int)(color.r * byteValue));
            builder.Append(", ");
            builder.Append((int)(color.g * byteValue));
            builder.Append(", ");
            builder.Append((int)(color.b * byteValue));
            builder.Append(")");
        }
        private void BuildRGBA(StringBuilder builder, Color color, float alpha)
        {
            const float byteValue = byte.MaxValue;
            builder.Append("rgb(");
            builder.Append((int)(color.r * byteValue));
            builder.Append(", ");
            builder.Append((int)(color.g * byteValue));
            builder.Append(", ");
            builder.Append((int)(color.b * byteValue));
            builder.Append(", ");
            builder.Append(alpha.ToString("0.00", CultureInfo.InvariantCulture));
            builder.Append(")");
        }

        [Serializable]
        public class AlphaPropertyBinding
        {
            public string propertyName = "hover";
            [Range(0f, 1f)]
            public float value = 0.1f;
        }
        [Serializable]
        public class ColorBinding
        {
            public Color color = Color.white;
            public string colorName = "primary";
            public bool generateAlphaProperties = true;
            public bool inverseAlphaProperties = false;
        }
    }
}
#endif