using System.Collections.Generic;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // An edit on a materialized child must also be recorded on the owning placement, or the next Resync
    // discards it. ObjectId is scope-relative: the wrong scope can MATCH an unrelated object
    // (RecordsAgainstTheScopeItWasHanded).

    /// <summary> ModificationRecorder's TryFind/Record/Revert triad, including the scope-relative id
    /// trap its own header warns about. </summary>
    public class ModificationRecorderTests
    {
        private const int Field = ModificationFields.Name;
        private const int OtherField = ModificationFields.Layer;

        private static readonly ObjectId InnerId = new(1);
        private static readonly ObjectId OuterId = new(7);

        private sealed class Scope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        /// <summary> A scope holding one placement whose template child was materialized under
        /// <paramref name="outerId"/> - the shape every override is recorded against. </summary>
        private static Scope WithPlacement(ObjectId outerId, out PrefabObject placement)
        {
            var scope = new Scope();

            placement = new PrefabObject { ObjectId = new ObjectId(100) };
            placement.ObjectIds[InnerId] = outerId;
            scope.Objects.Add(placement.ObjectId, placement);

            // The materialized copy itself, exactly as the materializer leaves it: an ordinary
            // object in the scope, indistinguishable from authored content except that a placement
            // claims it.
            scope.Objects.Add(outerId, new RectObject { ObjectId = outerId, Name = "materialized" });

            return scope;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryFind_WithNoOverrideYet_FindsThePlacementAndReportsNoValue()
        {
            var scope = WithPlacement(OuterId, out var placement);

            var found = ModificationRecorder.TryFind(scope, OuterId, Field,
                out var owner, out var key, out var modification);

            Assert.IsFalse(found, "nothing has been overridden yet");
            Assert.AreSame(placement, owner, "the owning placement is what an edit records against");
            Assert.IsNull(modification);

            // The key is still handed back, and that is deliberate: Record uses it to write, so it
            // has to describe the slot whether or not the slot is occupied.
            Assert.AreEqual(InnerId, key.ObjectId, "the key addresses the TEMPLATE-inner id");
            Assert.AreEqual(Field, key.Field);
        }

        // Authored content is what must record NOTHING, and it is told apart from a materialized
        // copy by no placement claiming it - not by a "are we in Prefab Mode" flag, which is why
        // there is no such flag anywhere in the recorder.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryFind_OnAnObjectNoPlacementClaims_FindsNothingAndNamesNoPlacement()
        {
            var scope = new Scope();
            scope.Objects.Add(new ObjectId(3), new RectObject { ObjectId = new ObjectId(3) });

            var found = ModificationRecorder.TryFind(scope, new ObjectId(3), Field,
                out var placement, out _, out var modification);

            Assert.IsFalse(found);
            Assert.IsNull(placement, "an edit on authored content must record no override at all");
            Assert.IsNull(modification);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Record_ThenTryFind_ReadsBackTheValueUnderTheInnerId()
        {
            var scope = WithPlacement(OuterId, out var placement);

            ModificationRecorder.Record(scope, OuterId, Field, "edited", out _, out _, out var previous);

            Assert.IsNull(previous, "there was nothing there before");
            Assert.AreEqual(1, placement.Modifications.Count);

            Assert.IsTrue(ModificationRecorder.TryFind(scope, OuterId, Field, out _, out _, out var stored));
            Assert.AreEqual("edited", stored.Value);
            Assert.AreEqual(InnerId, stored.Key.ObjectId,
                "the override is keyed by the template-inner id, so it survives re-materialization");
        }

        // Recording is re-derived on EVERY Redo, not just the first, so the second write has to hand
        // back what the first one left - that is what an Undo restores to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Record_OverAnExistingOverride_HandsBackThePreviousOne()
        {
            var scope = WithPlacement(OuterId, out var placement);

            ModificationRecorder.Record(scope, OuterId, Field, "first", out _, out _, out _);
            ModificationRecorder.Record(scope, OuterId, Field, "second", out var owner, out var key,
                out var previous);

            Assert.IsNotNull(previous);
            Assert.AreEqual("first", previous.Value);
            Assert.AreEqual(1, placement.Modifications.Count, "the second write replaced rather than added");

            // And that is exactly what Undo puts back.
            ModificationRecorder.Revert(owner, key, previous);

            Assert.IsTrue(ModificationRecorder.TryFind(scope, OuterId, Field, out _, out _, out var restored));
            Assert.AreEqual("first", restored.Value);
        }

        // Reverting to "there was nothing" REMOVES the entry rather than storing a null value: an
        // override that exists holding nothing would keep re-applying nothing over the template's
        // own value after every resync.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Revert_WithNoPreviousValue_RemovesTheOverrideEntirely()
        {
            var scope = WithPlacement(OuterId, out var placement);

            ModificationRecorder.Record(scope, OuterId, Field, "edited", out var owner, out var key,
                out var previous);
            Assert.AreEqual(1, placement.Modifications.Count);

            ModificationRecorder.Revert(owner, key, previous);

            CollectionAssert.IsEmpty(placement.Modifications,
                "an undone first edit must leave no override behind, not an empty one");
        }

        // Two fields of one object are two independent overrides - the key carries the path as well
        // as the id, and reverting one may not disturb the other.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Record_TwoFieldsOnOneObject_AreIndependent()
        {
            var scope = WithPlacement(OuterId, out var placement);

            ModificationRecorder.Record(scope, OuterId, Field, "name", out var nameOwner, out var nameKey,
                out var namePrevious);
            ModificationRecorder.Record(scope, OuterId, OtherField, 5, out _, out _, out _);

            Assert.AreEqual(2, placement.Modifications.Count);

            ModificationRecorder.Revert(nameOwner, nameKey, namePrevious);

            Assert.IsFalse(ModificationRecorder.TryFind(scope, OuterId, Field, out _, out _, out _));
            Assert.IsTrue(ModificationRecorder.TryFind(scope, OuterId, OtherField, out _, out _, out var other));
            Assert.AreEqual(5, other.Value);
        }

        // Two scopes each hold a placement claiming a child under the SAME outer id; the wrong scope finds
        // the WRONG one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Record_UsesTheScopeItWasHanded_EvenWhenAnotherScopeReusesTheSameId()
        {
            var edited = WithPlacement(OuterId, out var editedPlacement);
            var unrelated = WithPlacement(OuterId, out var unrelatedPlacement);

            ModificationRecorder.Record(edited, OuterId, Field, "edited", out var owner, out _, out _);

            Assert.AreSame(editedPlacement, owner);
            Assert.AreEqual(1, editedPlacement.Modifications.Count);
            CollectionAssert.IsEmpty(unrelatedPlacement.Modifications,
                "an edit pinned to one scope reached a placement in another - the id is scope-relative");

            // And read back through the other scope, the same id answers with the other placement's
            // (empty) state rather than with this override.
            Assert.IsFalse(ModificationRecorder.TryFind(unrelated, OuterId, Field, out _, out _, out _));
        }

        // Record on authored content is a no-op rather than a throw: the opted-in operations call it
        // unconditionally on every Redo and only find out afterwards whether there was a placement.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Record_OnAuthoredContent_WritesNothingAndReportsNoPlacement()
        {
            var scope = new Scope();
            scope.Objects.Add(new ObjectId(3), new RectObject { ObjectId = new ObjectId(3) });

            ModificationRecorder.Record(scope, new ObjectId(3), Field, "edited",
                out var placement, out var key, out var previous);

            Assert.IsNull(placement);
            Assert.IsNull(previous);

            // Revert has to survive the same shape, since Undo runs whatever Redo produced.
            Assert.DoesNotThrow(() => ModificationRecorder.Revert(placement, key, previous));
        }

        // The field is a stable number, so an override survives re-materialization, a C# rename and a JSON
        // key rename.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheKeyField_IsTheNumberItWasRecordedUnder()
        {
            var scope = WithPlacement(OuterId, out _);

            ModificationRecorder.Record(scope, OuterId, ModificationFields.Name, "edited",
                out _, out var key, out _);

            Assert.AreEqual(ModificationFields.Name, key.Field);
            Assert.AreEqual(ModificationKey.WholeField, key.Index,
                "A recorder call with no index addresses the field whole.");
        }

        // The UI asks through an index built once per edit, operations through the scan; both must
        // name the same placement and the same key, or an override toggle would show a state no
        // operation would ever record.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryFind_WithAnOwnerIndex_AnswersExactlyAsTheScan()
        {
            var scope = WithPlacement(OuterId, out var placement);
            scope.Objects.Add(new ObjectId(3), new RectObject { ObjectId = new ObjectId(3) });
            ModificationRecorder.Record(scope, OuterId, Field, "edited", out _, out _, out _);

            var owners = new PlacementOwnerIndex();
            owners.Build(scope);

            var ids = new[] { OuterId, new ObjectId(3), placement.ObjectId, new ObjectId(999) };
            foreach (var id in ids)
            foreach (var field in new[] { Field, OtherField })
            {
                var scanned = ModificationRecorder.TryFind(scope, id, field,
                    out var scanPlacement, out var scanKey, out var scanModification);
                var indexed = ModificationRecorder.TryFind(scope, id, field, owners,
                    out var indexPlacement, out var indexKey, out var indexModification);

                Assert.AreEqual(scanned, indexed, $"found differs for {id.value}/{field}");
                Assert.AreSame(scanPlacement, indexPlacement, $"placement differs for {id.value}/{field}");
                Assert.AreEqual(scanKey, indexKey, $"key differs for {id.value}/{field}");
                Assert.AreSame(scanModification, indexModification, $"value differs for {id.value}/{field}");
            }
        }
    }
}