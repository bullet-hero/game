using BH.Core;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // WHAT KEEPS THE SHARED OWNER INDEX HONEST. LevelEditor hands every read-only UI pass one
    // copy -> placement index and rebuilds it only when its key moves: the epoch every applied
    // operation advances, the scope instance and the object count. An operation that rewrites a
    // placement's ObjectIds without changing how many objects exist is exactly what the count cannot
    // see, so these drive that shape through a real Execute and an Undo.
    //
    // Driven against a Prefab as TargetScope for CarriedPlacementResyncTests' reason: the operation
    // then skips its LevelState writes, and the index is a pure model question either way.

    public class LevelEditorPlacementOwnersTests
    {
        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, ScriptableObject.CreateInstance<ResourceSettings>());
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        // A template holding one plain object and one placement claiming a second object as its copy.
        // The placement has no PrefabId, so no resync ever rewrites what the test wrote by hand.
        private static Level BuildLevel(out Prefab scope, out ObjectId plainId, out ObjectId copyId,
            out PrefabObject placement)
        {
            var level = new Level();
            level.Settings.Fps = 60;
            level.Settings.FrameDuration = 600;

            scope = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            level.Resources.Prefabs.Add(scope.PrefabId, scope);

            plainId = scope.GetNextObjectId();
            scope.Objects.Add(plainId, new RectObject
            {
                ObjectId = plainId, Name = "plain", Span = new FrameSpan(20, 30),
            });

            copyId = scope.GetNextObjectId();
            scope.Objects.Add(copyId, new RectObject
            {
                ObjectId = copyId, Name = "copy", Span = new FrameSpan(20, 30),
            });

            placement = new PrefabObject
            {
                ObjectId = scope.GetNextObjectId(), Name = "placement", Span = new FrameSpan(20, 30),
            };
            placement.ObjectIds[new ObjectId(1)] = copyId;
            scope.Objects.Add(placement.ObjectId, placement);

            return level;
        }

        private static OpLevelObjectMove Move(OperationPool pool, Prefab scope, ObjectId objectId)
        {
            var operation = pool.Get<OpLevelObjectMove>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(objectId, 1, 0);
            return operation;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetPlacementOwners_AfterAnExecute_ReflectsObjectIdsRewrittenInPlace()
        {
            var level = BuildLevel(out var scope, out var plainId, out var copyId, out var placement);
            using var pool = MakePool();
            using var editor = new LevelEditor(
                new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop), pool);

            Assert.IsTrue(editor.GetPlacementOwners(scope).TryGetOwner(copyId, out var owner));
            Assert.AreSame(placement, owner);

            // Same object count, different copy: the one change only the epoch can catch. The id
            // names nothing in the scope, so the move below stays an edit of an ordinary object.
            var rewrittenId = new ObjectId(50);
            placement.ObjectIds[new ObjectId(1)] = rewrittenId;

            var levelState = default(LevelState);
            editor.Execute(Move(pool, scope, plainId), level, null, ref levelState);

            var owners = editor.GetPlacementOwners(scope);
            Assert.IsTrue(owners.TryGetOwner(rewrittenId, out owner), "the index was rebuilt for the new epoch");
            Assert.AreSame(placement, owner);
            Assert.IsFalse(owners.TryGetOwner(copyId, out _), "the old copy is no longer claimed");

            placement.ObjectIds[new ObjectId(1)] = copyId;
            editor.Undo(level, null, ref levelState);

            Assert.IsTrue(editor.GetPlacementOwners(scope).TryGetOwner(copyId, out _),
                "an Undo moves the epoch exactly as an Execute does");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetPlacementOwners_ForAnotherScope_IsBuiltForThatScope()
        {
            BuildLevel(out var scope, out _, out var copyId, out _);
            var other = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            using var pool = MakePool();
            using var editor = new LevelEditor(
                new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop), pool);

            Assert.IsTrue(editor.GetPlacementOwners(scope).TryGetOwner(copyId, out _));

            var otherOwners = editor.GetPlacementOwners(other);
            Assert.AreSame(other, otherOwners.Scope);
            Assert.IsFalse(otherOwners.TryGetOwner(copyId, out _),
                "a scope switch rebuilds even within one epoch");
            Assert.IsNull(editor.GetPlacementOwners(null));
        }
    }
}
