using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.Core.Utils
{
    // One pass over the model measures what a level will occupy EXACTLY (NativeFlattenedList reserves
    // max(count, ElementCapacity) per sub-list), so the build does not grow every collection by doubling.
    // Not a limit: too little only restores the growth. Interval indices are absent (no capacity API).

    /// <summary> What one level's objects will occupy, measured off the model in a single pass. </summary>
    public readonly struct LevelCapacityEstimate
    {
        public readonly int Objects;
        public readonly int Shapes;
        public readonly int Texts;
        public readonly int Effects;

        public readonly int Positions;
        public readonly int Rotations;
        public readonly int Scales;
        public readonly int Sizes;
        public readonly int AnchorsMin;
        public readonly int AnchorsMax;
        public readonly int Pivots;

        public readonly int ShapeColors;
        public readonly int ShapeUVs;

        public readonly int TextColors;
        public readonly int TextFontSizes;
        public readonly int TextFillments;
        public readonly int TextAppearings;

        private LevelCapacityEstimate(int objects, int shapes, int texts, int effects,
            int positions, int rotations, int scales, int sizes,
            int anchorsMin, int anchorsMax, int pivots,
            int shapeColors, int shapeUVs,
            int textColors, int textFontSizes, int textFillments, int textAppearings)
        {
            Objects = objects;
            Shapes = shapes;
            Texts = texts;
            Effects = effects;

            Positions = positions;
            Rotations = rotations;
            Scales = scales;
            Sizes = sizes;
            AnchorsMin = anchorsMin;
            AnchorsMax = anchorsMax;
            Pivots = pivots;

            ShapeColors = shapeColors;
            ShapeUVs = shapeUVs;

            TextColors = textColors;
            TextFontSizes = textFontSizes;
            TextFillments = textFillments;
            TextAppearings = textAppearings;
        }

        /// <summary> Measures one level. <paramref name="elementCapacity"/> is the per-sub-list
        /// reserve the listed maps were built with (ResourceSettings.InstanceKeysCapacity). </summary>
        public static LevelCapacityEstimate Measure(Level level, int elementCapacity)
        {
            if (level?.Game?.Objects == null) return default;

            var objects = 0;
            var shapes = 0;
            var texts = 0;
            var effects = 0;

            var positions = 0;
            var rotations = 0;
            var scales = 0;
            var sizes = 0;
            var anchorsMin = 0;
            var anchorsMax = 0;
            var pivots = 0;

            var shapeColors = 0;
            var shapeUVs = 0;

            var textColors = 0;
            var textFontSizes = 0;
            var textFillments = 0;
            var textAppearings = 0;

            foreach (var obj in level.Game.Objects.Values)
            {
                if (obj == null) continue;
                objects++;

                positions += SubList(obj.Positions, elementCapacity);
                rotations += SubList(obj.Rotations, elementCapacity);
                scales += SubList(obj.Scales, elementCapacity);
                sizes += SubList(obj.Sizes, elementCapacity);
                anchorsMin += SubList(obj.AnchorsMin, elementCapacity);
                anchorsMax += SubList(obj.AnchorsMax, elementCapacity);
                pivots += SubList(obj.Pivots, elementCapacity);

                switch (obj)
                {
                    case ShapeObject shapeObject:
                        shapes++;
                        shapeColors += SubList(shapeObject.Colors, elementCapacity);
                        shapeUVs += SubList(shapeObject.UVs, elementCapacity);
                        break;
                    case TextObject textObject:
                        texts++;
                        textColors += SubList(textObject.Colors, elementCapacity);
                        textFontSizes += SubList(textObject.FontSizes, elementCapacity);
                        textFillments += SubList(textObject.Fillments, elementCapacity);
                        textAppearings += SubList(textObject.Appearings, elementCapacity);
                        break;
                    case EffectObject:
                        effects++;
                        break;
                }
            }

            return new LevelCapacityEstimate(objects, shapes, texts, effects,
                positions, rotations, scales, sizes, anchorsMin, anchorsMax, pivots,
                shapeColors, shapeUVs,
                textColors, textFontSizes, textFillments, textAppearings);
        }

        // What ONE key list costs in the flat storage, which is not its element count: every
        // AddSubList reserves max(count, ElementCapacity), and a field with no keyframes at all
        // still gets a sub-list of the full default reserve.
        private static int SubList<T>(List<T> keys, int elementCapacity)
        {
            var count = keys?.Count ?? 0;
            return count > elementCapacity ? count : elementCapacity;
        }
    }
}
