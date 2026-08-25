using System.Collections.Generic;
using BH.SDK.Generators;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Tests
{
    // What is actually being pinned here is the promise the whole generator system rests on: a
    // generator writes no UI, so the form has to come out right from the type + hints alone. Field
    // ORDER specifically is worth a test of its own - Type.GetFields() ordering is unspecified by
    // the CLI, so a regression here is invisible until some unrelated recompile reshuffles a form.
    //
    // Only the parts reachable without a live UI Toolkit panel are exercised: the selector views
    // (texture/theme/prefab/...) and the registries behind the texture/collider previews are passed
    // as null, which is safe because the selectors are only touched inside a picker button's click
    // handler and the previews degrade to empty, and the Composites/Values editors need real
    // VisualTreeAssets that an EditMode test has no way to supply.
    public class GeneratorFormBuilderTests
    {
        private enum SampleMode
        {
            First,
            Second,
        }

        private class SampleGenerator : BaseContentGenerator<SampleGenerator.Parameters>
        {
            public override string NameKey => "gen_test_form";

            public override GeneratorHints Hints { get; } = new GeneratorHints.Builder()
                // Deliberately NOT declaration order - that is the whole point of Order existing.
                .Order(nameof(Parameters.Radius), nameof(Parameters.Count), nameof(Parameters.Mode),
                    nameof(Parameters.Outline))
                .Range(nameof(Parameters.Count), 1, 10)
                .Unit(nameof(Parameters.Radius), "px")
                .VisibleWhen(nameof(Parameters.Outline), p => ((Parameters)p).Mode == SampleMode.Second)
                .Build();

            protected override void Generate(GeneratorContext context, Parameters parameters) { }
            protected override GeneratorCost EstimateTyped(GeneratorContext context, Parameters parameters)
                => new(parameters.Count);

            public class Parameters
            {
                public int Count = 4;
                public float Radius = 2f;
                public SampleMode Mode = SampleMode.First;
                public bool Outline;
            }
        }

        /// <summary> A field type the builder has no editor for - must degrade to a placeholder
        /// rather than take the whole form down with it. </summary>
        private class OddGenerator : BaseContentGenerator<OddGenerator.Parameters>
        {
            public override string NameKey => "gen_test_odd";

            public override GeneratorHints Hints { get; } = new GeneratorHints.Builder()
                .Order(nameof(Parameters.Count), nameof(Parameters.Frames))
                .Build();

            protected override void Generate(GeneratorContext context, Parameters parameters) { }
            protected override GeneratorCost EstimateTyped(GeneratorContext context, Parameters parameters)
                => GeneratorCost.Zero;

            public class Parameters
            {
                public int Count = 1;
                public Dictionary<string, int> Frames = new();
            }
        }

        private GeneratorFormBuilder _builder;
        private EditorSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<EditorSettings>();
            // A real GameData rather than null: the builder reads the author's own commit
            // debounce off UserSettings now, and a default-constructed GameData is exactly the
            // shipped defaults. Every other collaborator stays null - none is reached by a
            // field-to-editor mapping.
            _builder = new GeneratorFormBuilder(_settings, null, null, new GameData(), null, null, null, null,
                new FakeLocalizedText());
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_settings);
        }

        // A section header IS a Label, a field row CONTAINS one - and Q searches descendants only,
        // never the element itself, so both cases have to be handled to read a form top to bottom.
        private static List<string> LabelsOf(VisualElement container)
        {
            var labels = new List<string>();
            foreach (var child in container.Children())
            {
                if (child is Label header)
                {
                    labels.Add(header.text);
                    continue;
                }

                var label = child.Q<Label>();
                if (label != null) labels.Add(label.text);
            }
            return labels;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_OrdersRowsByHintsOrder_NotByDeclarationOrder()
        {
            var generator = new SampleGenerator();
            var container = new VisualElement();

            using var form = _builder.Build(generator, generator.CreateDefaultParameters(), container);

            var labels = LabelsOf(container);
            Assert.AreEqual(4, container.childCount);
            Assert.AreEqual("Radius, px", labels[0]);
            Assert.AreEqual("Count", labels[1]);
            Assert.AreEqual("Mode", labels[2]);
            Assert.AreEqual("Outline", labels[3]);
        }

        // A generator that forgot a field in Order still gets a usable form; the SDK's own registry
        // test is what fails on the omission itself.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_AppendsFieldsMissingFromOrder()
        {
            var generator = new PartialOrderGenerator();
            var container = new VisualElement();

            using var form = _builder.Build(generator, generator.CreateDefaultParameters(), container);

            Assert.AreEqual(2, container.childCount);
            CollectionAssert.AreEqual(new[] { "Second", "First" }, LabelsOf(container));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_MapsFieldTypesToTheirEditors()
        {
            var generator = new SampleGenerator();
            var container = new VisualElement();

            using var form = _builder.Build(generator, generator.CreateDefaultParameters(), container);

            Assert.IsNotNull(container[0].Q<FloatField>(), "float -> FloatField");
            Assert.IsNotNull(container[1].Q<IntegerField>(), "int -> IntegerField");
            Assert.IsNotNull(container[2].Q<DropdownField>(), "enum -> DropdownField");
            Assert.IsNotNull(container[3].Q<Toggle>(), "bool -> Toggle");

            var dropdown = container[2].Q<DropdownField>();
            CollectionAssert.AreEqual(new[] { nameof(SampleMode.First), nameof(SampleMode.Second) },
                dropdown.choices);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_HidesRowsWhoseVisiblePredicateIsFalse()
        {
            var generator = new SampleGenerator();
            var parameters = (SampleGenerator.Parameters)generator.CreateDefaultParameters();
            var container = new VisualElement();

            using var form = _builder.Build(generator, parameters, container);

            Assert.AreEqual(DisplayStyle.None, container[3].style.display.value, "Outline hidden in First mode");

            parameters.Mode = SampleMode.Second;
            form.RefreshVisibility();

            Assert.AreEqual(DisplayStyle.Flex, container[3].style.display.value, "Outline shown in Second mode");
        }

        // Every editor writes through GeneratorForm.Write rather than calling FieldInfo.SetValue
        // itself, which is what makes the write path testable at all: UI Toolkit only dispatches
        // ChangeEvent when a control is attached to a panel, so setting `toggle.value` here would
        // silently update the control and never reach the parameters object. Testing Write directly
        // covers the conversion and the commit; that a control is subscribed to it is the trivial
        // half, and Build_MapsFieldTypesToTheirEditors already proves the controls exist.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Write_PutsTheValueIntoTheParametersObject()
        {
            var generator = new SampleGenerator();
            var parameters = (SampleGenerator.Parameters)generator.CreateDefaultParameters();
            var container = new VisualElement();

            using var form = _builder.Build(generator, parameters, container);

            Assert.IsTrue(form.Write(nameof(SampleGenerator.Parameters.Outline), true));
            Assert.IsTrue(parameters.Outline);

            Assert.IsTrue(form.Write(nameof(SampleGenerator.Parameters.Count), 9));
            Assert.AreEqual(9, parameters.Count);
        }

        // A dropdown hands over the enum member's NAME, not the enum - converting that is exactly
        // what Write centralises.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Write_ConvertsADropdownStringToItsEnum_AndReRunsVisibility()
        {
            var generator = new SampleGenerator();
            var parameters = (SampleGenerator.Parameters)generator.CreateDefaultParameters();
            var container = new VisualElement();

            using var form = _builder.Build(generator, parameters, container);
            Assert.IsTrue(form.Write(nameof(SampleGenerator.Parameters.Mode), nameof(SampleMode.Second)));

            Assert.AreEqual(SampleMode.Second, parameters.Mode);
            Assert.AreEqual(DisplayStyle.Flex, container[3].style.display.value,
                "changing one field must re-evaluate every Visible predicate");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Write_RejectsAnUnknownFieldOrAnUnconvertibleValue()
        {
            var generator = new SampleGenerator();
            var parameters = (SampleGenerator.Parameters)generator.CreateDefaultParameters();
            var container = new VisualElement();

            using var form = _builder.Build(generator, parameters, container);

            Assert.IsFalse(form.Write("NoSuchField", 1));
            Assert.IsFalse(form.Write(nameof(SampleGenerator.Parameters.Mode), "NotAMode"));
            Assert.AreEqual(SampleMode.First, parameters.Mode, "a rejected write changes nothing");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Write_NotifiesTheOwnerSoItCanReEstimate()
        {
            var generator = new SampleGenerator();
            var container = new VisualElement();
            var changes = 0;

            using var form = _builder.Build(generator, generator.CreateDefaultParameters(), container,
                () => changes++);
            form.Write(nameof(SampleGenerator.Parameters.Count), 3);

            Assert.AreEqual(1, changes);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_UnknownFieldType_ProducesAPlaceholderInsteadOfThrowing()
        {
            var generator = new OddGenerator();
            var container = new VisualElement();

            Assert.DoesNotThrow(() =>
            {
                using var form = _builder.Build(generator, generator.CreateDefaultParameters(), container);
            });
            Assert.AreEqual(2, container.childCount);
            Assert.IsNull(container[1].Q<IntegerField>(), "an unmapped type gets no real editor");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_ClearsPreviousContent()
        {
            var generator = new SampleGenerator();
            var container = new VisualElement();
            container.Add(new Label("stale"));

            using var form = _builder.Build(generator, generator.CreateDefaultParameters(), container);

            Assert.AreEqual(4, container.childCount);
        }

        // Sections are what a form is grouped by, and grouping REORDERS: a Main field listed after
        // an Additional one still comes first. That is the whole difference from plain Order, so it
        // is what this pins.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_GroupsRowsBySection_AndHeadsEachGroup()
        {
            var generator = new SectionedGenerator();
            var container = new VisualElement();

            using var form = _builder.Build(generator, generator.CreateDefaultParameters(), container);

            // 2 headers + 3 rows.
            Assert.AreEqual(5, container.childCount);
            CollectionAssert.AreEqual(new[] { "Main", "Count", "Radius", "Additional", "Offset" },
                LabelsOf(container));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_SingleSection_AddsNoHeader()
        {
            var generator = new SampleGenerator();
            var container = new VisualElement();

            using var form = _builder.Build(generator, generator.CreateDefaultParameters(), container);

            Assert.AreEqual(4, container.childCount, "one group needs no heading over it");
        }

        // A section whose every field is hidden must take its header with it - otherwise the form
        // shows a heading over nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_HidesASectionHeaderWhoseRowsAreAllHidden()
        {
            var generator = new SectionedGenerator();
            var parameters = (SectionedGenerator.Parameters)generator.CreateDefaultParameters();
            var container = new VisualElement();

            using var form = _builder.Build(generator, parameters, container);

            Assert.AreEqual(DisplayStyle.Flex, container[3].style.display.value, "Additional starts visible");

            parameters.Count = 0; // hides Offset, the section's only field
            form.RefreshVisibility();

            Assert.AreEqual(DisplayStyle.None, container[3].style.display.value);
        }

        private class SectionedGenerator : BaseContentGenerator<SectionedGenerator.Parameters>
        {
            public override string NameKey => "gen_test_sections";

            public override GeneratorHints Hints { get; } = new GeneratorHints.Builder()
                // Additional declared BEFORE Main's second field on purpose - grouping must win.
                .Section(GeneratorSections.Main, nameof(Parameters.Count))
                .Section(GeneratorSections.Additional, nameof(Parameters.Offset))
                .Section(GeneratorSections.Main, nameof(Parameters.Radius))
                .VisibleWhen(nameof(Parameters.Offset), p => ((Parameters)p).Count > 0)
                .Build();

            protected override void Generate(GeneratorContext context, Parameters parameters) { }
            protected override GeneratorCost EstimateTyped(GeneratorContext context, Parameters parameters)
                => new(parameters.Count);

            public class Parameters
            {
                public int Count = 4;
                public float Radius = 2f;
                public float Offset;
            }
        }

        private class PartialOrderGenerator : BaseContentGenerator<PartialOrderGenerator.Parameters>
        {
            public override string NameKey => "gen_test_partial_order";

            public override GeneratorHints Hints { get; } = new GeneratorHints.Builder()
                .Order(nameof(Parameters.Second))
                .Build();

            protected override void Generate(GeneratorContext context, Parameters parameters) { }
            protected override GeneratorCost EstimateTyped(GeneratorContext context, Parameters parameters)
                => GeneratorCost.Zero;

            public class Parameters
            {
                public int First = 1;
                public int Second = 2;
            }
        }
    }
}
