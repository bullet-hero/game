using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Utils;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // What an operation records must be a field ModificationTable can apply, or the override is saved, listed
    // and never applied (silently). KeyTrackModificationFieldsTests compares two tables with each other; this
    // compares against what Apply can write.

    /// <summary> Every modification field an operation records must be one ModificationTable can apply. </summary>
    public class ModificationFieldResolutionTests
    {
        // Operations declaring ModificationField are found by reflection; the rest record with a literal
        // through ModificationRecorder.Record, so they are listed.
        private static readonly (int field, Type target)[] DirectlyRecorded =
        {
            (ModificationFields.HorizontalAlignment, typeof(TextObject)),  // OpLevelObjectAlignment
            (ModificationFields.VerticalAlignment, typeof(TextObject)),    // OpLevelObjectAlignment
            (ModificationFields.Layer, typeof(RectObject)),                // OpLevelObjectMove, OpLevelObjectParent
            (ModificationFields.ParentObjectId, typeof(RectObject)),       // OpLevelObjectParent
            (ModificationFields.ShapeId, typeof(ShapeObject)),             // OpLevelObjectShapeId
            (ModificationFields.ColliderId, typeof(ShapeObject)),          // OpLevelObjectColliderId
            (ModificationFields.EffectId, typeof(EffectObject)),           // OpLevelObjectEffectId
        };

        // EMPTY, AND IT STAYS THAT WAY. It held the five sites above while they were spellings; the
        // array is kept so a fresh one lands here as a diff rather than as a bare assertion failure,
        // and so this file still fails in BOTH directions.
        private static readonly string[] KnownBroken = { };

        /// <summary> Whether the field id is one the generated table can apply, and whether it belongs
        /// to the object that operation edits. </summary>
        private static bool Resolves(Type target, int field)
        {
            var property = ModificationTable.PropertyOf(field);

            return property?.DeclaringType != null
                   && property.DeclaringType.IsAssignableFrom(target);
        }

        /// <summary> Every field the type can carry, for a failure message that says what it should have been. </summary>
        private static string FieldsOf(Type target)
        {
            var fields = typeof(ModificationFields)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(int))
                .Select(field => (Name: field.Name, Value: (int)field.GetRawConstantValue()))
                .Where(pair => pair.Value != ModificationFields.None && Resolves(target, pair.Value))
                .Select(pair => pair.Name)
                .OrderBy(name => name, StringComparer.Ordinal);

            return string.Join(", ", fields);
        }

        // `protected virtual`, so a plain GetProperty does not return it for a derived type - the
        // walk up the chain is what finds it on EditObjectOperation/KeyframeOperation/
        // KeyframeValueOperation. Same shape as KeyTrackModificationFieldsTests' own reader.
        private static bool TryReadField(Type operationType, out int field)
        {
            field = ModificationFields.None;

            for (var type = operationType; type != null; type = type.BaseType)
            {
                var property = type.GetProperty("ModificationField",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
                    | BindingFlags.DeclaredOnly);

                if (property == null) continue;

                field = (int)property.GetValue(Activator.CreateInstance(operationType));
                return true;
            }

            return false;
        }

        // The edited object is the RectObject type argument of the operation's generic base, in any position.
        private static Type TargetOf(Type operationType)
        {
            for (var type = operationType; type != null; type = type.BaseType)
            {
                if (!type.IsGenericType) continue;

                foreach (var argument in type.GetGenericArguments())
                    if (typeof(RectObject).IsAssignableFrom(argument))
                        return argument;
            }

            return null;
        }

        private static IEnumerable<Type> Operations() => typeof(EditObjectOperation<,>).Assembly
            .GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && !type.IsGenericTypeDefinition)
            .Where(type => type.GetConstructor(Type.EmptyTypes) != null);

        // The failure line is deliberately short and free of the field list: it is compared against
        // KnownBroken, so it has to be stable text, while the diagnostic detail belongs in the
        // message the comparison prints.
        private static string Site(string who, int field) => $"{who} -> 0x{field:X4}";

        private static string Report(List<string> failures, Type sample)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" field(s) resolve to nothing applicable. ");
            builder.Append("A field has to be one the object can carry - ");
            builder.Append(sample.Name).Append(" has: ").Append(FieldsOf(sample)).Append('.');
            foreach (var failure in failures) builder.AppendLine().Append("  ").Append(failure);
            return builder.ToString();
        }

        // THE ONE THIS FILE EXISTS FOR.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryRecordedField_IsOneTheObjectItEditsCanCarry()
        {
            var failures = new List<string>();
            var swept = 0;

            foreach (var operationType in Operations())
            {
                if (!TryReadField(operationType, out var field)) continue;
                if (field == ModificationFields.None) continue; // opted out, which is the default

                var target = TargetOf(operationType);
                if (target == null)
                {
                    failures.Add(Site(operationType.Name, field) + " - edits no RectObject");
                    continue;
                }

                swept++;
                if (Resolves(target, field)) continue;

                failures.Add(Site(operationType.Name, field));
            }

            foreach (var (field, target) in DirectlyRecorded)
            {
                swept++;
                if (Resolves(target, field)) continue;

                failures.Add(Site("ModificationRecorder.Record", field) + $" on {target.Name}");
            }

            // A sweep that found nothing would pass this file while proving nothing - the operations
            // are discovered by reflection, so "the discovery broke" and "everything is fine" look
            // identical without it.
            Assert.Greater(swept, 30, "The sweep found almost no recorded fields at all.");

            // Equivalent, not equal: the sweep's order is Assembly.GetTypes()' own and is not stable
            // between builds.
            CollectionAssert.AreEquivalent(KnownBroken, failures,
                "The set of fields that resolve to nothing has MOVED. A new entry is a fresh override "
                + "that will never apply; a missing one was fixed and its line in KnownBroken has to "
                + "go. " + Report(failures, typeof(RectObject)));
        }
    }
}
