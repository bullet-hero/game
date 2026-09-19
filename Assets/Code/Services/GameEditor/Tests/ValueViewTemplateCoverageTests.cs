using System;
using System.Collections.Generic;
using System.Linq;
using BH.SDK.Models.Interfaces.Values;
using BH.Services.GameEditor.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Tests
{
    // WHAT THIS EXISTS TO PREVENT HAS ALREADY HAPPENED TWICE. IVector4 and IInt were full members of
    // the SDK's polymorphic value system with no editor at all - Vector4Rect.MinW and MaxW could be
    // written by a generator or an importer and then never read back by any author, and nothing in
    // the project said so. A missing view is silent by construction: the inspector falls through to
    // a placeholder, the value survives every round trip, and the only symptom is a field nobody can
    // reach.
    //
    // So the roster is checked against the interfaces themselves, by reflection, rather than against
    // a list someone has to remember to extend. Adding a value interface to the SDK fails this test
    // until its editor and its template exist.

    /// <summary> Every polymorphic value interface in the SDK has a view template registered on
    /// EditorSettings. </summary>
    [TestFixture]
    public class ValueViewTemplateCoverageTests
    {
        // The property on EditorSettings.Templates that serves each interface. Spelled out rather
        // than derived from the name: AlignmentValueView serves IVector2 through Vector2ValueView,
        // so the mapping is a decision, not a convention.
        private static readonly (Type Interface, string Template)[] Roster =
        {
            (typeof(IFloat), "FloatValueView"),
            (typeof(IInt), "IntValueView"),
            (typeof(IVector2), "Vector2ValueView"),
            (typeof(IVector3), "Vector3ValueView"),
            (typeof(IVector4), "Vector4ValueView"),
            (typeof(IColor3), "Color3ValueView"),
            (typeof(IColor4), "Color4ValueView"),
        };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheRosterNamesEveryValueInterfaceTheSdkDeclares()
        {
            // IString and IScreenLimit are deliberately out: neither is a NUMERIC value, and both
            // are edited by a view of their own shape rather than by the dropdown-plus-panels one
            // this roster is about.
            var prefixes = new[] { "IFloat", "IInt", "IVector", "IColor" };
            var declared = typeof(IFloat).Assembly
                .GetTypes()
                .Where(type => type.IsInterface
                               && type.Namespace == typeof(IFloat).Namespace
                               && prefixes.Any(prefix => type.Name.StartsWith(prefix, StringComparison.Ordinal)))
                .ToList();

            var missing = declared
                .Where(type => Roster.All(entry => entry.Interface != type))
                .Select(type => type.Name)
                .ToList();

            Assert.IsNotEmpty(declared, "the reflection filter matched nothing");
            Assert.IsEmpty(missing,
                "value interfaces with no entry in the roster: " + string.Join(", ", missing));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryRosteredInterfaceHasATemplateProperty()
        {
            var templates = typeof(EditorSettings)
                .GetNestedTypes()
                .FirstOrDefault(type => type.Name.Contains("Template"));

            Assert.IsNotNull(templates, "EditorSettings no longer has a templates group");

            var missing = new List<string>();
            foreach (var (_, name) in Roster)
            {
                var property = templates.GetProperty(name);
                if (property == null || property.PropertyType != typeof(VisualTreeAsset))
                    missing.Add(name);
            }

            Assert.IsEmpty(missing,
                "templates group has no VisualTreeAsset property for: " + string.Join(", ", missing));
        }

        // The property existing is not the same as the ASSET being wired - an unassigned reference
        // is what a view sees as a null template, which clones nothing and leaves an empty row.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryTemplateReferenceIsAssignedOnTheShippedSettings()
        {
            var settings = Resources.FindObjectsOfTypeAll<EditorSettings>().FirstOrDefault();
            if (settings == null)
                Assert.Ignore("EditorSettings is not loaded in this run - nothing to check against");

            var group = typeof(EditorSettings)
                .GetProperty("Templates")?
                .GetValue(settings);
            Assert.IsNotNull(group, "EditorSettings.Templates did not resolve");

            var missing = new List<string>();
            foreach (var (_, name) in Roster)
            {
                var property = group.GetType().GetProperty(name);
                if (property == null || property.GetValue(group) == null) missing.Add(name);
            }

            Assert.IsEmpty(missing, "unassigned value view templates: " + string.Join(", ", missing));
        }
    }
}