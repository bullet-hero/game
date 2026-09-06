using BH.SDK.Models.Data;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The effect inspector's reset buttons promise one thing - "put this back to what the SDK
    // ships" - and every one of them builds its value out of an `EffectRules.*_Default` constant.
    // So what has to hold is that those constants are the SAME values the SDK's own constructors
    // produce. Nothing on screen would say otherwise: a cone whose top radius resets to 1 instead
    // of 0.4 looks exactly like one that reset correctly.
    //
    // This does NOT check which constant each ROW picks - that mapping lives in the views, which
    // need a LevelEditor, a GameData and a live panel and are out of EditMode's reach entirely
    // (the reason MultiSelectModeServiceTests states for its own scope). What it does check is the
    // half that can drift silently: the constants those rows read.
    //
    // Written here rather than in BH.SDK.Tests because it exists for these buttons. If the SDK ever
    // wants the same lock for its own sake, AvatarRulesTests is the shape it would take there.
    public class InspectorEffectDefaultsTests
    {
        private static float Float(IFloat value) => ((FloatValue)value).Value;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ConfigDefaults_AreWhatTheConstructorBuilds()
        {
            var data = new EffectData();
            Assert.AreEqual(EffectRules.HasStopLocalFrame_Default, data.HasStopLocalFrame);
            Assert.AreEqual(EffectRules.StopLocalFrame_Default, data.StopLocalFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CoreDefaults_AreWhatTheConstructorBuilds()
        {
            var core = new EffectData().Core;
            Assert.AreEqual(EffectRules.Core.Render_Default, core.Render);
            Assert.AreEqual(EffectRules.Core.Loop_Default, core.Loop);
            Assert.AreEqual(EffectRules.Core.ParticleCount_Default, core.ParticleCount);
            Assert.AreEqual(EffectRules.Core.ParticleShapeId_Default, core.ParticleShapeId);
            Assert.AreEqual(EffectRules.Core.TextureResourceId_Default, core.TextureResourceId);

            AssertVector(EffectRules.Core.LifetimeBounds_X_Default, EffectRules.Core.LifetimeBounds_Y_Default,
                core.LifetimeBounds);
        }

        // FORCES ARE BORN EMPTY, so the parameterless constructor is no longer the thing to ask -
        // `CreateDefaults` is what hands out a populated instance, and it is what the group's reset
        // and every row's own reset build from. Both halves are locked: that the constructor sets
        // nothing (the compression the runtime's `EffectForcesState.Default` stands in for), and
        // that the factory produces exactly the constants those buttons read.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForcesConstructor_LeavesEveryForceUnset()
        {
            var forces = new EffectData().Forces;
            Assert.IsNull(forces.StartGravityMin);
            Assert.IsNull(forces.StartGravityMax);
            Assert.IsNull(forces.StartVelocityMin);
            Assert.IsNull(forces.StartVelocityMax);
            Assert.IsNull(forces.StartAngularVelocityMin);
            Assert.IsNull(forces.StartAngularVelocityMax);
            Assert.IsNull(forces.LinearVelocity);
            Assert.IsNull(forces.OrbitalVelocity);
            Assert.IsNull(forces.OrbitalCenterOffset);
            Assert.IsNull(forces.VelocitySpeed);
            Assert.IsNull(forces.LinearForce);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForcesDefaults_AreWhatCreateDefaultsBuilds()
        {
            var forces = EffectObjectForces.CreateDefaults();
            Assert.AreEqual(EffectRules.Forces.StartGravityMin_Default, Float(forces.StartGravityMin), 1e-4f);
            Assert.AreEqual(EffectRules.Forces.StartGravityMax_Default, Float(forces.StartGravityMax), 1e-4f);
            Assert.AreEqual(EffectRules.Forces.StartAngularVelocityMin_Default, Float(forces.StartAngularVelocityMin), 1e-4f);
            Assert.AreEqual(EffectRules.Forces.StartAngularVelocityMax_Default, Float(forces.StartAngularVelocityMax), 1e-4f);
            Assert.AreEqual(EffectRules.Forces.VelocitySpeed_Default, Float(forces.VelocitySpeed), 1e-4f);

            AssertVector(EffectRules.Forces.StartVelocityMin_X_Default, EffectRules.Forces.StartVelocityMin_Y_Default, forces.StartVelocityMin);
            AssertVector(EffectRules.Forces.StartVelocityMax_X_Default, EffectRules.Forces.StartVelocityMax_Y_Default, forces.StartVelocityMax);
            AssertVector(EffectRules.Forces.LinearVelocity_X_Default, EffectRules.Forces.LinearVelocity_Y_Default, forces.LinearVelocity);
            AssertVector(EffectRules.Forces.LinearForce_X_Default, EffectRules.Forces.LinearForce_Y_Default, forces.LinearForce);

            AssertVector(EffectRules.Forces.OrbitalVelocity_X_Default, EffectRules.Forces.OrbitalVelocity_Y_Default,
                EffectRules.Forces.OrbitalVelocity_Z_Default, forces.OrbitalVelocity);
            AssertVector(EffectRules.Forces.OrbitalCenterOffset_X_Default, EffectRules.Forces.OrbitalCenterOffset_Y_Default,
                EffectRules.Forces.OrbitalCenterOffset_Z_Default, forces.OrbitalCenterOffset);
        }

        // The four groups whose slots are REUSED between types - a circle's radius and a cone's top
        // radius are one row - so each variant is asked for its own numbers separately. This is the
        // half of the reset the views switch on.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ShapeDefaults_AreWhatEachVariantBuilds()
        {
            var circle = new EffectShapeCircle();
            Assert.AreEqual(EffectRules.Shape.CircleRadius_Default, Float(circle.Radius), 1e-4f);
            Assert.AreEqual(EffectRules.Shape.CircleThickness_Default, Float(circle.Thickness), 1e-4f);
            Assert.AreEqual(EffectRules.Shape.CircleAspect_Default, Float(circle.Aspect), 1e-4f);
            Assert.AreEqual(EffectRules.Shape.Arc_Default, Float(circle.Arc), 1e-4f);

            var cone = new EffectShapeCone();
            Assert.AreEqual(EffectRules.Shape.ConeTopRadius_Default, Float(cone.TopRadius), 1e-4f);
            Assert.AreEqual(EffectRules.Shape.ConeBaseRadius_Default, Float(cone.BaseRadius), 1e-4f);
            Assert.AreEqual(EffectRules.Shape.ConeHeight_Default, Float(cone.Height), 1e-4f);

            var torus = new EffectShapeTorus();
            Assert.AreEqual(EffectRules.Shape.TorusRadiusMinor_Default, Float(torus.MinorRadius), 1e-4f);
            Assert.AreEqual(EffectRules.Shape.TorusRadiusMajor_Default, Float(torus.MajorRadius), 1e-4f);

            AssertVector(EffectRules.Shape.BoxSize_X_Default, EffectRules.Shape.BoxSize_Y_Default, new EffectShapeRectangle().Size);

            var line = new EffectShapeLine();
            AssertVector(EffectRules.Shape.LineStart_X_Default, EffectRules.Shape.LineStart_Y_Default, line.Start);
            AssertVector(EffectRules.Shape.LineEnd_X_Default, EffectRules.Shape.LineEnd_Y_Default, line.End);

            var loop = new EffectShapeSpreadLoop();
            Assert.AreEqual(EffectRules.ShapeSpread.Spread_Default, Float(loop.Spread), 1e-4f);
            Assert.AreEqual(EffectRules.ShapeSpread.Speed_Default, Float(loop.Speed), 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AngleAndScaleDefaults_AreWhatEachVariantBuilds()
        {
            Assert.AreEqual(EffectRules.Angle.A_Default, Float(new EffectAngleValue().Angle), 1e-4f);

            var angleRandom = new EffectAngleRandomUniform();
            Assert.AreEqual(EffectRules.Angle.A_Default, Float(angleRandom.AngleA), 1e-4f);
            Assert.AreEqual(EffectRules.Angle.B_Default, Float(angleRandom.AngleB), 1e-4f);
            AssertVector(EffectRules.Angle.BySpeedRange_X_Default, EffectRules.Angle.BySpeedRange_Y_Default,
                new EffectAngleCurvesBySpeed().SpeedRange);

            AssertVector(EffectRules.Scale.A_X_Default, EffectRules.Scale.A_Y_Default, new EffectScaleValue().Scale);

            var scaleRandom = new EffectScaleRandomUniform();
            AssertVector(EffectRules.Scale.A_X_Default, EffectRules.Scale.A_Y_Default, scaleRandom.ScaleA);
            AssertVector(EffectRules.Scale.B_X_Default, EffectRules.Scale.B_Y_Default, scaleRandom.ScaleB);
            AssertVector(EffectRules.Scale.BySpeedRange_X_Default, EffectRules.Scale.BySpeedRange_Y_Default,
                new EffectScaleCurvesBySpeed().SpeedRange);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ColorDefaults_AreWhatEachVariantBuilds()
        {
            AssertColor(EffectRules.Color.A_R_Default, EffectRules.Color.A_G_Default,
                EffectRules.Color.A_B_Default, EffectRules.Color.A_A_Default, new EffectColorValue().Color4);

            var random = new EffectColorRandomUniform();
            AssertColor(EffectRules.Color.A_R_Default, EffectRules.Color.A_G_Default,
                EffectRules.Color.A_B_Default, EffectRules.Color.A_A_Default, random.Color4A);
            AssertColor(EffectRules.Color.B_R_Default, EffectRules.Color.B_G_Default,
                EffectRules.Color.B_B_Default, EffectRules.Color.B_A_Default, random.Color4B);

            AssertVector(EffectRules.Color.BySpeedRange_X_Default, EffectRules.Color.BySpeedRange_Y_Default,
                new EffectColorGradientBySpeed().SpeedRange);
        }

        private static void AssertVector(float x, float y, IVector2 value)
        {
            var actual = (Vector2Value)value;
            Assert.AreEqual(x, actual.X, 1e-4f);
            Assert.AreEqual(y, actual.Y, 1e-4f);
        }

        private static void AssertVector(float x, float y, float z, IVector3 value)
        {
            var actual = (Vector3Value)value;
            Assert.AreEqual(x, actual.X, 1e-4f);
            Assert.AreEqual(y, actual.Y, 1e-4f);
            Assert.AreEqual(z, actual.Z, 1e-4f);
        }

        private static void AssertColor(float r, float g, float b, float a, IColor4 value)
        {
            var actual = (Color4Value)value;
            Assert.AreEqual(r, actual.R, 1e-4f);
            Assert.AreEqual(g, actual.G, 1e-4f);
            Assert.AreEqual(b, actual.B, 1e-4f);
            Assert.AreEqual(a, actual.A, 1e-4f);
        }
    }
}
