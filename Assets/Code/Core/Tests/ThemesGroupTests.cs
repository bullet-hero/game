using System.Collections.Generic;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.SDK.Models.Data;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using NUnit.Framework;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.Core.Tests
{
    // Source of every ThemeRef colour (a lost matrix draws white = ThemeMatrix.Default). Matrices holds
    // every theme, Keyframes the switches; only the USER half is removed on unload.

    public class ThemesGroupTests
    {
        private const int Framerate = 60;
        private const int Capacity = 8;
        private const float Tolerance = 1e-5f;

        private static ThemeData Theme(ThemeId id, float4 fill)
        {
            var data = new ThemeData(id, "test");
            for (var index = 0; index < ThemeMatrix.Length; index++)
                data.Matrix[index] = new Color4Value(fill.x, fill.y, fill.z, fill.w);
            return data;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddUserDefined_StoresBothTheMatricesAndTheKeyframes()
        {
            var id = ThemeId.NewId();
            var themes = new Dictionary<ThemeId, ThemeData> { { id, Theme(id, new float4(0.2f, 0.4f, 0.6f, 1f)) } };
            var keyframes = new List<ThemeKeyframe> { new(id, FrameRules.MinFrame + 30) };

            var group = new ThemesGroup(Capacity, Capacity);
            try
            {
                group.AddUserDefined(themes, keyframes, Framerate);

                Assert.IsTrue(group.Matrices.TryGetValue(id, out var matrix));
                Assert.AreEqual(0.2f, matrix[0].x, Tolerance);
                Assert.AreEqual(0.6f, matrix[63].z, Tolerance);

                Assert.AreEqual(1, group.Keyframes.Length);
                Assert.AreEqual(FrameRules.MinFrame + 30, group.Keyframes.GetKeyAtIndex(0));
                Assert.AreEqual(0.5f, group.Keyframes.GetValueAtIndex(0).time, Tolerance);
            }
            finally
            {
                group.Dispose();
            }
        }

        // A keyframe whose theme was deleted is legal (OpLevelRemoveThemeResource does not cascade);
        // FrameMath.GetTheme answers ThemeMatrix.Default instead of throwing in a job.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveUserDefined_DropsTheMatricesAndEveryKeyframe()
        {
            var id = ThemeId.NewId();
            var themes = new Dictionary<ThemeId, ThemeData> { { id, Theme(id, new float4(1f, 0f, 0f, 1f)) } };
            var keyframes = new List<ThemeKeyframe> { new(id, FrameRules.MinFrame), new(id, FrameRules.MinFrame + 60) };

            var group = new ThemesGroup(Capacity, Capacity);
            try
            {
                group.AddUserDefined(themes, keyframes, Framerate);
                group.RemoveUserDefined(themes);

                Assert.IsFalse(group.Matrices.ContainsKey(id));
                Assert.AreEqual(0, group.Keyframes.Length);
            }
            finally
            {
                group.Dispose();
            }
        }

        /// <summary> Keyframes arrive as an authored list and are stored on the timeline's order. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddUserDefined_SortsKeyframesByFrame()
        {
            var first = ThemeId.NewId();
            var second = ThemeId.NewId();
            var themes = new Dictionary<ThemeId, ThemeData>
            {
                { first, Theme(first, new float4(1f, 0f, 0f, 1f)) },
                { second, Theme(second, new float4(0f, 1f, 0f, 1f)) },
            };
            var keyframes = new List<ThemeKeyframe> { new(second, FrameRules.MinFrame + 120), new(first, FrameRules.MinFrame) };

            var group = new ThemesGroup(Capacity, Capacity);
            try
            {
                group.AddUserDefined(themes, keyframes, Framerate);

                Assert.AreEqual(FrameRules.MinFrame, group.Keyframes.GetKeyAtIndex(0));
                Assert.AreEqual(FrameRules.MinFrame + 120, group.Keyframes.GetKeyAtIndex(1));
                Assert.AreEqual(first, group.Keyframes.GetValueAtIndex(0).themeId);
                Assert.AreEqual(second, group.Keyframes.GetValueAtIndex(1).themeId);
            }
            finally
            {
                group.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clear_EmptiesBothHalvesAndLeavesTheGroupReusable()
        {
            var id = ThemeId.NewId();
            var themes = new Dictionary<ThemeId, ThemeData> { { id, Theme(id, new float4(1f, 1f, 1f, 1f)) } };

            var group = new ThemesGroup(Capacity, Capacity);
            try
            {
                group.AddUserDefined(themes, new List<ThemeKeyframe> { new(id, FrameRules.MinFrame) }, Framerate);
                group.Clear();

                Assert.AreEqual(0, group.Matrices.Count);
                Assert.AreEqual(0, group.Keyframes.Length);

                group.AddUserDefined(themes, new List<ThemeKeyframe> { new(id, FrameRules.MinFrame) }, Framerate);
                Assert.AreEqual(1, group.Matrices.Count);
            }
            finally
            {
                group.Dispose();
            }
        }
    }
}
