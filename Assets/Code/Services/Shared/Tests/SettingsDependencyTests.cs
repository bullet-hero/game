using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // A DEPENDENT SETTING IS SAID TWICE AND THE TWO HAVE TO AGREE: SettingsValues.PushEnabled makes
    // the row go dead while its parent is off, and SettingsScreen.uxml indents it under that parent
    // (`.settings-child`). Neither half is visible from the other - one is C# reading the model, the
    // other is a class on a container three levels up in the markup - so a row gains a gate and
    // keeps its flat indent, or is indented and never goes dead, and both defects look exactly like
    // the screen working.
    //
    // The bridge between them is `root.Q<T>("element-name")` in SettingsValues' constructor, which
    // is what lets a test written against FILES check a contract that otherwise only exists at
    // runtime. That is also the whole reason this is markup-and-source parsing rather than a view
    // test: instantiating this screen needs a panel, VContainer and nine adopted views.
    public class SettingsDependencyTests
    {
        private const string Uxml = "Assets/UI Toolkit/UXML/Root/SettingsScreen.uxml";
        private const string Values = "Assets/Code/Services/Shared/Utils/SettingsValues.cs";

        private const string ChildClass = "settings-child";
        private const string Child2Class = "settings-child2";

        // Gated somewhere other than PushEnabled, and stated here rather than exempted silently.
        // The framerate cap answers to vsync as well as to the target above it, so SettingsView owns
        // it - see PushFramerateEnabled.
        private static readonly string[] GatedElsewhere = { "graphics-fixed-framerate" };

        private static readonly XNamespace Ui = "UnityEngine.UIElements";

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryGatedRow_IsIndentedUnderItsParent()
        {
            var document = XDocument.Load(Uxml);
            var gated = GatedElementNames();

            Assert.IsNotEmpty(gated, "PushEnabled gated nothing - the parser stopped matching it.");

            var flat = new List<string>();
            foreach (var name in gated)
            {
                var element = FindByName(document, name);
                Assert.IsNotNull(element, $"'{name}' is gated in C# and exists in no .uxml element.");

                if (!IsIndented(element)) flat.Add(name);
            }

            Assert.IsEmpty(flat,
                "gated but not indented under its parent (add `settings-child` to the row): "
                + string.Join(", ", flat));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryIndentedRow_IsGated()
        {
            var document = XDocument.Load(Uxml);
            var gated = new HashSet<string>(GatedElementNames());

            var ungated = new List<string>();
            foreach (var container in document.Descendants().Where(HasIndentClass))
            {
                foreach (var control in container.DescendantsAndSelf().Where(IsNamedControl))
                {
                    var name = control.Attribute("name")?.Value;
                    if (string.IsNullOrEmpty(name)) continue;
                    if (gated.Contains(name) || GatedElsewhere.Contains(name)) continue;

                    ungated.Add(name);
                }
            }

            Assert.IsEmpty(ungated,
                "indented as dependent but never disabled (add it to PushEnabled): "
                + string.Join(", ", ungated));
        }

        // The three audio readouts are filled by PushAudioReadouts and by nothing else, so they carry
        // `runtime-text` like every other label a view writes - the localization audit reads that
        // class to know a missing binding is deliberate.
        [TestCase("audio-volume-value")]
        [TestCase("audio-game-value")]
        [TestCase("audio-ui-value")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AudioReadout_IsARuntimeTextLabel(string name)
        {
            var element = FindByName(XDocument.Load(Uxml), name);

            Assert.IsNotNull(element, $"'{name}' is missing from the markup.");
            Assert.AreEqual(Ui + "Label", element.Name, $"'{name}' is not a Label.");

            var classes = Classes(element);
            CollectionAssert.Contains(classes, "runtime-text");
            CollectionAssert.Contains(classes, "settings-slider-value");
        }

        // THE THREE LONG TABS ARE SECTIONED, and the test is the shape rather than the count: a new
        // setting is added to one of these tabs every few weeks, and the way to add it is inside a
        // section. A plain `.header` label appearing here again is that habit coming back - it reads
        // identically in the markup and turns the tab back into a forty-row flat scroll.
        [TestCase("Graphics", "Framerate", "Display")]
        [TestCase("Interface", "Gameplay", "Game Interface")]
        [TestCase("Game Editor", "Saving", "Camera", "Grid")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void LongTab_IsBuiltOutOfCollapsibleSections(string tabLabel, params string[] openSections)
        {
            var tab = XDocument.Load(Uxml).Descendants()
                .FirstOrDefault(e => e.Name.LocalName == "Tab" && e.Attribute("label")?.Value == tabLabel);

            Assert.IsNotNull(tab, $"no tab labelled '{tabLabel}'.");

            var flat = tab.Descendants()
                .Where(e => Classes(e).Contains("header"))
                .Select(e => e.Attribute("text")?.Value)
                .ToArray();

            Assert.IsEmpty(flat, "flat section headers left on a sectioned tab: " + string.Join(", ", flat));

            var sections = tab.Descendants()
                .Where(e => e.Name.LocalName == "Foldout" && Classes(e).Contains("settings-section"))
                .ToArray();

            Assert.IsNotEmpty(sections, $"'{tabLabel}' has no sections at all.");

            foreach (var section in sections)
            {
                var titled = section.Elements().Where(e => e.Name.LocalName == "Bindings")
                    .Descendants()
                    .Any(e => e.Name.LocalName.EndsWith("LocalizedString")
                              && e.Attribute("property")?.Value == "text");

                Assert.IsTrue(titled,
                    $"section '{section.Attribute("text")?.Value}' has no localized title.");
            }

            // WHAT A PLAYER TOUCHES OPENS, WHAT TUNES THE ENGINE IS FOLDED - exactly the listed
            // sections, and this has flipped twice. It once asserted every section open, because
            // starting everything collapsed made each visit a hunt through closed captions; testers
            // then reported the fully open screen as the hard part, and nothing on it may be
            // removed. The answer both times is the SAME split rather than all-or-nothing: the
            // everyday sections stay open so the tab never reads as a menu of captions, and only
            // the tuning is folded (Docs/Plans/SETTINGS_UX_PLAN.md).
            var open = sections.Where(s => s.Attribute("value")?.Value == "true")
                .Select(s => s.Attribute("text")?.Value).ToArray();

            CollectionAssert.AreEquivalent(openSections, open,
                $"'{tabLabel}' opens these sections: " + string.Join(", ", open));
        }

        // FIVE CORNER ICONS AND THREE RED BUTTONS, and which a reset is depends on what a press
        // costs rather than on which tab it sits in. These five put back a page of ordinary fields
        // whose defaults are one glance away, so they are a glyph in the corner and nothing else -
        // text would be wrong on a 44px button, so the label lives on the tooltip, and a tooltip
        // nothing binds is a tooltip that stays English.
        [TestCase("general-reset")]
        [TestCase("audio-reset")]
        [TestCase("graphics-reset")]
        [TestCase("interface-reset")]
        [TestCase("game-editor-reset")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TabReset_IsAnIconWithALocalizedTooltip(string name)
        {
            var element = FindByName(XDocument.Load(Uxml), name);

            Assert.IsNotNull(element, $"'{name}' is missing from the markup.");
            CollectionAssert.Contains(Classes(element), "btn-icon--reset");
            CollectionAssert.DoesNotContain(Classes(element), "btn-dangerous1",
                $"'{name}' resets ordinary fields - a red button says it costs more than it does.");

            // The binding element is written out fully qualified in the markup, so its LOCAL name is
            // the whole `UnityEngine.Localization.LocalizedString` - dots are legal in an XML name
            // and nothing splits them into a namespace.
            var bound = element.Descendants()
                .Any(e => e.Name.LocalName.EndsWith("LocalizedString")
                          && e.Attribute("property")?.Value == "tooltip");

            Assert.IsTrue(bound, $"'{name}' has no localized tooltip.");
        }

        // THE OTHER THREE THROW AWAY WORK A PLAYER CANNOT REDO BY HAND - a platform's whole control
        // setup, every rebind, every setting at once - so they are red, they carry their own words,
        // and they sit at the foot of their tab's scroll rather than in the corner: a destructive
        // button reached by scrolling past everything it would destroy is one nobody presses by
        // accident. The confirmation itself is C#'s (SettingsView / KeybindingsView); what markup can
        // promise is the shape.
        [TestCase("controls-reset")]
        [TestCase("keybindings-reset")]
        [TestCase("reset")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DestructiveReset_IsARedButtonThatCarriesItsOwnWords(string name)
        {
            var element = FindByName(XDocument.Load(Uxml), name);

            Assert.IsNotNull(element, $"'{name}' is missing from the markup.");

            var classes = Classes(element);
            CollectionAssert.Contains(classes, "btn-dangerous1");
            CollectionAssert.Contains(classes, "settings-reset-all");
            CollectionAssert.DoesNotContain(classes, "settings-tab-reset",
                $"'{name}' cannot be both a corner glyph and a confirmed red button.");

            var bound = element.Descendants()
                .Any(e => e.Name.LocalName.EndsWith("LocalizedString")
                          && e.Attribute("property")?.Value == "text");

            Assert.IsTrue(bound, $"'{name}' has no localized label.");
        }

        // Every one of the three asks before it runs, and the ask is a KEY declared in C#. A red
        // button wired straight to the reset is the defect this catches: it looks identical in the
        // markup and destroys the settings on the first click.
        [TestCase("Assets/Code/Services/Root/Views/SettingsView.cs", "settings_controls_confirm-reset")]
        [TestCase("Assets/Code/Services/Root/Views/SettingsView.cs", "settings_other_confirm-reset")]
        [TestCase("Assets/Code/Services/Root/Views/Keybindings/KeybindingsView.cs",
            "settings_keybindings_confirm-reset")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DestructiveReset_DeclaresItsConfirmationKey(string source, string key)
        {
            Assert.IsTrue(File.Exists(source), $"'{source}' is gone - this test names it.");
            StringAssert.Contains(key, File.ReadAllText(source));
        }

        // NOTHING ON THIS SCREEN SCROLLS SIDEWAYS. A settings list is a column, and a horizontal
        // scroller there is always a layout defect showing through rather than a way to reach
        // content: the row it would scroll is one whose control refused to give the `?` button its
        // 54px back (see the min-width note over `.field1` in Style.uss). Hiding the scroller is the
        // second half of that fix and not a substitute for it - with `min-width: 0` on the four
        // control classes nothing overflows, and with this nothing can quietly start to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryScroll_HidesItsHorizontalScroller()
        {
            var loose = XDocument.Load(Uxml).Descendants()
                .Where(e => e.Name.LocalName == "ScrollView")
                .Where(e => e.Attribute("horizontal-scroller-visibility")?.Value != "Hidden")
                .Select(e => e.Attribute("name")?.Value ?? "<unnamed>")
                .ToArray();

            Assert.IsEmpty(loose,
                "settings scrolls that can scroll sideways: " + string.Join(", ", loose));
        }

        // ONE CONTROL PER ROW TAKES THE SLACK. The row is `flex-direction: row` holding a control
        // and a fixed 54px `?`; if the control does not grow, the row's width is whatever its
        // contents happen to measure and the two stop lining up with every other row on the screen.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryHintRow_HasExactlyOneGrowingControl()
        {
            var document = XDocument.Load(Uxml);

            var broken = new List<string>();
            foreach (var hint in document.Descendants()
                         .Where(e => e.Name.LocalName.EndsWith("Button")
                                     && Classes(e).Contains("hint-btn--field")))
            {
                var row = hint.Parent;
                if (row == null) continue;

                var growing = row.Elements()
                    .Where(e => e.Attribute("style")?.Value.Contains("flex-grow: 1") == true)
                    .ToArray();

                if (growing.Length != 1)
                    broken.Add((row.Elements().Select(e => e.Attribute("name")?.Value)
                                   .FirstOrDefault(n => !string.IsNullOrEmpty(n)) ?? "<unnamed row>")
                               + $" ({growing.Length} growing)");
            }

            Assert.IsEmpty(broken,
                "rows whose control does not take the slack beside the `?`: " + string.Join(", ", broken));
        }

        // Element names, not C# field names: PushEnabled writes fields, the markup names elements,
        // and the constructor's own Q<T>("...") is the only place the two are tied together.
        private static IReadOnlyList<string> GatedElementNames()
        {
            var source = File.ReadAllText(Values);

            var body = Regex.Match(source, @"public void PushEnabled\(\)\s*\{(.*?)\n        \}",
                RegexOptions.Singleline);
            Assert.IsTrue(body.Success, "PushEnabled was renamed or reshaped - this test parses it.");

            var elementOf = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(source, @"(\w+)\s*=\s*root\.Q<\w+>\(""([\w-]+)""\)"))
                elementOf[m.Groups[1].Value] = m.Groups[2].Value;

            var names = new List<string>();
            foreach (Match m in Regex.Matches(body.Groups[1].Value, @"(\w+)\s*\??\.SetEnabled\("))
                if (elementOf.TryGetValue(m.Groups[1].Value, out var element))
                    names.Add(element);

            return names;
        }

        private static XElement FindByName(XDocument document, string name) =>
            document.Descendants().FirstOrDefault(e => e.Attribute("name")?.Value == name);

        private static bool IsIndented(XElement element) =>
            element.AncestorsAndSelf().Any(HasIndentClass);

        private static bool HasIndentClass(XElement element)
        {
            var classes = Classes(element);
            return classes.Contains(ChildClass) || classes.Contains(Child2Class);
        }

        private static string[] Classes(XElement element) =>
            element.Attribute("class")?.Value.Split(' ') ?? System.Array.Empty<string>();

        // A control is a named element that takes a value. A container, a label and a hint button
        // are all named too and none of them is a setting.
        private static bool IsNamedControl(XElement element)
        {
            var local = element.Name.LocalName;
            return local is "Toggle" or "Slider" or "SliderInt" or "FloatField" or "IntegerField"
                or "TextField" or "DropdownField";
        }
    }
}