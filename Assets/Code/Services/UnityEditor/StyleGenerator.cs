#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Services.UnityEditor
{
    [CreateAssetMenu(menuName = "UI/Generators/" + nameof(StyleGenerator),
        fileName = nameof(StyleGenerator))]
    public class StyleGenerator : ScriptableObject
    {
        [Header("Settings")]
        public StyleSheet assetSheet;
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

            var text = builder.ToString();
            Debug.Log(text);
            var assetPath = AssetDatabase.GetAssetPath(assetSheet);
            File.WriteAllText(Path.GetFullPath(assetPath), text);
        }

        private void ProcessColor(ColorBinding binding, StringBuilder builder)
        {
            const string tab = "    ";
            const string blend = "blend";
            
            builder.Append(tab);
            BuildProperty(builder, binding.colorName);
            builder.Append(": ");
            BuildRGB(builder, binding.color);
            builder.Append(";\n");

            if (binding.type == AdditionalPropertiesType.Regular)
            {
                foreach (var alphaBinding in alphaProperties)
                {
                    builder.Append(tab);
                    BuildProperty(builder, binding.colorName, alphaBinding.propertyName);
                    builder.Append(": ");

                    BuildRGBA(builder, binding.color, alphaBinding.isDisabled ? 0f : alphaBinding.value);

                    builder.Append(";\n");
                }
            }
            if (binding.type == AdditionalPropertiesType.Inverted)
            {
                foreach (var alphaBinding in alphaProperties)
                {
                    builder.Append(tab);
                    BuildProperty(builder, binding.colorName, alphaBinding.propertyName);
                    builder.Append(": ");
                    
                    BuildRGBA(builder, binding.color, alphaBinding.isDisabled ? 0f : alphaBinding.invertValue);
                    
                    builder.Append(";\n");
                }
            }
            else if (binding.type == AdditionalPropertiesType.RegularAndBlended)
            {
                foreach (var alphaBinding in alphaProperties)
                {
                    builder.Append(tab);
                    BuildProperty(builder, binding.colorName, alphaBinding.propertyName);
                    builder.Append(": ");

                    BuildRGBA(builder, binding.color, alphaBinding.isDisabled ? 0f : alphaBinding.value);
                    builder.Append(";\n");
                }
                foreach (var alphaBinding in alphaProperties)
                {
                    if (alphaBinding.isDisabled) continue;
                    builder.Append(tab);
                    BuildProperty(builder, binding.colorName, alphaBinding.propertyName, blend);
                    builder.Append(": ");
                        
                    var color = Color.Lerp(binding.baseBlendColor, binding.color, alphaBinding.value);
                    BuildRGB(builder, color);
                    builder.Append("; /* ");
                    builder.Append(alphaBinding.value.ToString("0.00", CultureInfo.InvariantCulture));
                    builder.Append(" */\n");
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
            builder.Append("rgba(");
            builder.Append((int)(color.r * byteValue));
            builder.Append(", ");
            builder.Append((int)(color.g * byteValue));
            builder.Append(", ");
            builder.Append((int)(color.b * byteValue));
            builder.Append(", ");
            builder.Append(alpha.ToString("0.00", CultureInfo.InvariantCulture));
            builder.Append(")");
        }

        public enum AdditionalPropertiesType
        {
            None = 0,
            Inverted = 3, // primary, secondary
            RegularAndBlended = 2, // on-primary, on-secondary
            Regular = 1, // primary, secondary
        }
        
        [Serializable]
        public class AlphaPropertyBinding
        {
            public string propertyName = "hover";
            [Range(0f, 1f)] public float value = 0.1f;
            [Range(0f, 1f)] public float invertValue = 0.9f;
            public bool isDisabled;
        }
        [Serializable]
        public class ColorBinding
        {
            public Color color = Color.white;
            public string colorName = "primary";
            public AdditionalPropertiesType type = AdditionalPropertiesType.Regular;
            [AllowNesting, ShowIf(nameof(IsBlending))]
            public Color baseBlendColor = Color.white;
            
            private bool IsBlending => type == AdditionalPropertiesType.RegularAndBlended;
        }
    }
}
#endif