using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.Shared.Avatars;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.Shared.Tests
{
    /// <summary> <see cref="AvatarSkinResolver"/> and <see cref="AvatarSkinDerivation"/>: the classic skin
    /// draws exactly as before skins, and a file's mask, cells, meshes, elements and limits reach the
    /// avatar intact. </summary>
    public class AvatarSkinResolverTests
    {
        private const float Tolerance = 0.0001f;

        private static readonly ShapeId MeshId = ShapeId.NewId();

        private static AvatarSkin Skin() => new() { Id = AvatarSkinId.NewId() };

        // Today's colours before skins existed, written out once more so a drift in AvatarSkinDefaults fails here.
        private static readonly float4 Body = new(0.5137255f, 0.7607844f, 0.9568628f, 1f);
        private static readonly float4 Eyes = new(1f, 1f, 1f, 1f);
        private static readonly float4 Hands = new(0.8039216f, 0.9254903f, 0.9529412f, 1f);
        private static readonly float4 MoveEffect = new(0f, 0.6f, 0.9568628f, 0.6f);
        private static readonly float4 DashEffect = new(0.162f, 0.422f, 1f, 0.6f);
        private static readonly float4 DamageEffect = new(1f, 0.269f, 0.209f, 0.8f);
        private static readonly float4 Shadow = new(0f, 0f, 0f, 0.5f);
        private static readonly float4 DashBody = new(0.4708f, 0.6752f, 0.9773f, 1f);

        private static void AssertColor(float4 expected, float4 actual, string what)
        {
            for (var c = 0; c < 4; c++) Assert.AreEqual(expected[c], actual[c], Tolerance, what);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheClassicSkin_IsTodaysAvatar()
        {
            var state = AvatarSkinResolver.Resolve(AvatarSkinBuiltins.Classic, null);

            AssertColor(Body, state.colorBackground, "body");
            AssertColor(Eyes, state.colorEyes, "eyes");
            AssertColor(Hands, state.colorHands, "hands");
            AssertColor(MoveEffect, state.colorMoveEffect, "move");
            AssertColor(DashEffect, state.colorDashEffect, "dash");
            AssertColor(DamageEffect, state.colorDamageEffect, "damage");
            AssertColor(Shadow, state.colorShadow, "shadow");
            AssertColor(DashBody, state.colorDashBody, "dash body");

            Assert.AreEqual(AvatarSkin.ClassicSide, state.columns);
            Assert.AreEqual(AvatarSkin.ClassicSide, state.rows);
            Assert.AreEqual(AvatarSkin.ClassicSide * AvatarSkin.ClassicSide, state.FilledCount);
            Assert.AreEqual(1f, state.size);
            Assert.AreEqual(AvatarSkinElements.Classic, state.elements);
            for (var i = 0; i < state.parts.Length; i++) Assert.AreEqual(ShapeId.Square.Fill, state.parts[i].shape);
            for (var i = 0; i < state.colors.Length; i++) AssertColor(Body, state.colors[i], $"colour {i}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheMaskAndCells_LandInTheGrid_AndHolesStayEmpty()
        {
            var skin = Skin();
            skin.Columns = 3;
            skin.Rows = 3;
            skin.Mask = AvatarSkinMask.Full(3, 3) & ~AvatarSkinMask.Bit(2, 2);
            skin.Parts.Add(new AvatarSkinPart(ShapeId.Circle.Fill, 0));
            skin.Cells = new List<int> { 0, 0, 0, 0, 0, 0, 1, 1 };

            var state = AvatarSkinResolver.Resolve(skin, null);

            // The mask strides by 8, the grid by its width: (column 1, row 2) is mask bit 17, grid cell 7.
            Assert.AreEqual(1, state.cellParts[0]);
            Assert.AreEqual(2, state.cellParts[6]);
            Assert.AreEqual(2, state.cellParts[7]);
            Assert.AreEqual(0, state.cellParts[8], "a hole resolves to empty");
            Assert.AreEqual(8, state.FilledCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EmptyCells_DrawPartZeroEverywhere()
        {
            var skin = Skin();
            skin.Parts[0] = new AvatarSkinPart(ShapeId.Circle.Fill, 0);

            var state = AvatarSkinResolver.Resolve(skin, null);

            for (var i = 0; i < state.cellParts.Length; i++) Assert.AreEqual(1, state.cellParts[i], $"cell {i}");
            Assert.AreEqual(ShapeId.Circle.Fill, state.parts[0].shape);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ASkinsOwnMesh_TakesTheIdTheServiceRegistered()
        {
            var skin = Skin();
            skin.Parts.Add(new AvatarSkinPart(MeshId, 0));
            skin.Meshes.Add(new AvatarSkinShape(MeshId,
                new List<Vector2Value> { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0f, 0.5f) },
                new List<int> { 0, 1, 2 }));
            var registered = ShapeId.NewId();

            var state = AvatarSkinResolver.Resolve(skin, own => own == MeshId ? registered : ShapeId.Null);

            Assert.AreEqual(ShapeId.Square.Fill, state.parts[0].shape, "a catalogue shape is not remapped");
            Assert.AreEqual(registered, state.parts[1].shape);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PartColours_AndElements_ReachTheState()
        {
            var skin = Skin();
            skin.Colors.Add(new Color4Value(1f, 0f, 0f, 1f));
            skin.Parts[0].Color = 1;
            skin.Elements = AvatarSkinElements.Eyes | AvatarSkinElements.Shadow;

            var state = AvatarSkinResolver.Resolve(skin, null);

            Assert.AreEqual(1, state.parts[0].color);
            AssertColor(new float4(1f, 0f, 0f, 1f), state.colors[1], "colour 1");
            Assert.IsTrue(state.Has(AvatarSkinElements.Eyes));
            Assert.IsFalse(state.Has(AvatarSkinElements.Hands));
            Assert.IsFalse(state.Has(AvatarSkinElements.DamageEffect));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OutOfRangeValues_AreClamped()
        {
            var skin = Skin();
            skin.Size = 9f;
            skin.Parts[0].Scale = 0.01f;
            skin.Colors[0] = new Color4Value(1f, 0f, 0f, 0.1f);
            skin.Shadow = new Color4Value(0f, 0f, 0f, 0f);

            var state = AvatarSkinResolver.Resolve(skin, null);

            Assert.AreEqual(AvatarSkinRules.MaxBodySize, state.size, Tolerance);
            Assert.AreEqual(AvatarSkinRules.MinPartScale, state.parts[0].scale, Tolerance);
            Assert.AreEqual(AvatarSkinRules.MinBodyAlpha, state.colors[0].w, Tolerance);
            Assert.AreEqual(AvatarSkinRules.MinBodyAlpha, state.colorShadow.w, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnInvalidSkin_ResolvesToTheDefault()
        {
            var skin = Skin();
            skin.Mask = AvatarSkinMask.Bit(0, 0);

            var state = AvatarSkinResolver.Resolve(skin, null);

            Assert.AreEqual(AvatarSkinState.Default.FilledCount, state.FilledCount);
            AssertColor(Body, state.colorBackground, "body");
        }

        [TestCase(1f, 0f, 0f, 0f, 0f, 1f)]
        [TestCase(0.2f, 0.4f, 0.6f, 0.9f, 0.8f, 0.1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PickedColours_DeriveTheRest(float r1, float g1, float b1, float r2, float g2, float b2)
        {
            var skin = Skin();
            skin.Colors = new List<Color4Value> { new(r1, g1, b1, 1f), new(r2, g2, b2, 1f) };
            skin.Eyes = new Color4Value(0f, 0f, 0f, 1f);

            AvatarSkinDerivation.FromColors(skin);

            Assert.AreEqual(r1 + (1f - r1) * AvatarSkinDerivation.HandsLift, skin.Hands.R, Tolerance);
            Assert.AreEqual(AvatarSkinDerivation.TrailAlpha, skin.MoveEffect.A, Tolerance);
            Assert.AreEqual(r1, skin.MoveEffect.R, Tolerance);
            Assert.AreEqual(g2, skin.DashEffect.G, Tolerance);
            Assert.AreEqual(b1 + (b2 - b1) * AvatarSkinDerivation.DashBodyShift, skin.DashBody.B, Tolerance);
            Assert.AreEqual(AvatarSkinDefaults.DamageEffect(), skin.DamageEffect, "the damage red is a signal");
            Assert.AreEqual(0f, skin.Eyes.R, Tolerance);
        }
    }
}
