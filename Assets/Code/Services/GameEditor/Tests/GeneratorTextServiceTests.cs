using BH.SDK.Generators;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // Keys are the only identity a generator exposes to a user (class names are never shown), so
    // what these produce is literally what an author reads in the editor.
    public class GeneratorTextServiceTests
    {
        private static readonly FakeLocalizedText Text = new();

        private class SampleGenerator : BaseContentGenerator<SampleGenerator.Parameters>
        {
            public override string NameKey => "gen_bullet_wave";

            public override GeneratorHints Hints { get; } = new GeneratorHints.Builder()
                .Order(nameof(Parameters.TravelFrames), nameof(Parameters.Count))
                .Label(nameof(Parameters.Count), "bullet_count")
                .Build();

            protected override void Generate(GeneratorContext context, Parameters parameters) { }
            protected override GeneratorCost EstimateTyped(GeneratorContext context, Parameters parameters)
                => GeneratorCost.Zero;

            public class Parameters
            {
                public int TravelFrames = 30;
                public int Count = 8;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GeneratorLabel_DropsKindPrefix_AndHumanizes()
        {
            Assert.AreEqual("Bullet Wave", GeneratorTextService.GeneratorLabel(new SampleGenerator(), Text));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SectionLabel_DropsTheSectionPrefix_AndHumanizes()
        {
            Assert.AreEqual("Main", GeneratorTextService.SectionLabel(GeneratorSections.Main, Text));
            Assert.AreEqual("Additional", GeneratorTextService.SectionLabel(GeneratorSections.Additional, Text));
            Assert.AreEqual("Custom Group", GeneratorTextService.SectionLabel("custom_group", Text));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FieldLabel_UsesHintLabelWhenPresent_OtherwiseSplitsCamelCase()
        {
            var generator = new SampleGenerator();

            Assert.AreEqual("Bullet Count",
                GeneratorTextService.FieldLabel(generator, nameof(SampleGenerator.Parameters.Count)));
            Assert.AreEqual("Travel Frames",
                GeneratorTextService.FieldLabel(generator, nameof(SampleGenerator.Parameters.TravelFrames)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FieldKey_IsNameKeyPlusSnakeCasedField()
        {
            Assert.AreEqual("gen_bullet_wave_travel_frames",
                GeneratorTextService.FieldKey(new SampleGenerator(), nameof(SampleGenerator.Parameters.TravelFrames)));
        }

        [TestCase("radial", ExpectedResult = "Radial")]
        [TestCase("quantize_keyframes", ExpectedResult = "Quantize Keyframes")]
        [TestCase("", ExpectedResult = "")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public string Humanize_CapitalizesEverySnakeCaseWord(string key) => GeneratorTextService.Humanize(key);

        // Every shipped generator must produce a non-empty label off its key alone - the UI has no
        // fallback to a class name to fall back to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryRegisteredGenerator_HasANonEmptyLabel()
        {
            foreach (var generator in GeneratorRegistry.All)
                Assert.IsNotEmpty(GeneratorTextService.GeneratorLabel(generator, Text), generator.NameKey);
        }
    }
}
