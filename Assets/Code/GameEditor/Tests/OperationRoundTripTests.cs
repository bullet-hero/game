using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.Values;
using BH.Shared.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // THE INVARIANT EVERY UNDO IN THE EDITOR RESTS ON, AND THE ONE NOTHING CHECKED. There are 209
    // concrete operations; each writes the level in Redo and is trusted to put it back in Undo, and
    // an Undo that puts back ALMOST everything is silent - the author sees the shape return and
    // finds out weeks later that a field did not. Two properties say it without knowing what any
    // given operation does:
    //
    //   Redo then Undo leaves the level Equals-identical to what it was;
    //   Redo, Undo, Redo leaves it identical to a single Redo.
    //
    // Both are checkable because `Level` carries a generated deep `Equals` over its whole graph
    // (ModelGenerator, every [GenerateModel] type), so the comparison restates nothing.
    //
    // THE FIXTURE IS A PREFAB TEMPLATE, AND THAT IS WHAT MAKES THIS POSSIBLE AT ALL. Four operation
    // families gate their LevelState writes on the pinned scope being `level.Game` (see GameEditor's
    // CLAUDE.md on Prefab Mode), so pinning a Prefab instead exercises the whole MODEL half with
    // `default(LevelState)` and no native collections, no registries and no loaded project - the
    // same trick OpLevelPasteObjectsTests already uses. The prefab is put INTO
    // `level.Resources.Prefabs`, so an edit inside it is an edit inside the level and one
    // `Level.Equals` still covers it.
    //
    // WHAT THIS DELIBERATELY IS NOT is one sweep over all 209. Arguments here are not values a
    // factory can invent - they are references into state the fixture has to seed first, several
    // operations take a live RegistryManager or a whole resource aggregate, and roughly 120 of them
    // write into a LevelState unconditionally and would meet an uninitialised native collection. So
    // this drives the families it can drive and `EveryOperationFamily_IsDrivenOrExcused` names every
    // family it cannot, with the reason. That last test is the point of the file: a new operation in
    // a driven family is covered the day it is written, and a new FAMILY fails the sweep until
    // somebody decides which of the two it is.

    /// <summary> Redo/Undo round trips, swept over the operation families whose model half can be
    /// exercised against a Prefab scope, plus the accounting of every family that cannot. </summary>
    public class OperationRoundTripTests
    {
        private const int ObjectIdValue = 1;
        private const int Frame = 0;

        #region Families

        private static readonly Type EditObject = typeof(EditObjectOperation<,>);
        private static readonly Type CreateObject = typeof(CreateObjectOperation<>);
        private static readonly Type UpdateValue = typeof(UpdateValueOperation<>);
        private static readonly Type Keyframe = typeof(KeyframeOperation<,,>);
        private static readonly Type KeyframeValue = typeof(KeyframeValueOperation<,,>);

        /// <summary> The families this file drives. Everything else is accounted for below. </summary>
        private static readonly Type[] Driven =
            { EditObject, CreateObject, UpdateValue, Keyframe, KeyframeValue };

        // Named by open generic definition where there is one, and by class otherwise. A reason is
        // required and is the whole value of the entry: "not done yet" and "cannot be done here" are
        // different states and only one of them is a plan.
        private static readonly Dictionary<string, string> Excused = new()
        {
            ["LevelKeyframeOperation`2"] =
                "writes GetGroup(ref levelState) with no scope gate - needs a real LevelState",
            ["LevelKeyframeValueOperation`2"] =
                "writes GetGroup(ref levelState) with no scope gate - needs a real LevelState",
            ["AudioKeyframeOperation`2"] =
                "writes the audio group with no scope gate - needs a real LevelState",
            ["AudioKeyframeValueOperation`2"] =
                "writes the audio group with no scope gate - needs a real LevelState",
            ["AudioTrackFieldOperation`1"] =
                "18 of 20 declare ActiveState, so they write LevelState unconditionally",
            ["EditEffectResourceOperation`1"] =
                "every leaf declares ActiveState, so they write LevelState unconditionally",
            ["BeatSegmentOperation`1"] =
                "next: addressed by Span.StartFrame, so the fixture has to seed a segment first",
            ["LevelSnapshotOperation"] =
                "OpLevelFixRules and OpLevelRawEdit call StateBuilder.RemoveLevel/AddLevel",
            ["LevelEditorOperation"] =
                "the bespoke ones, OpGroup included: seven take a live RegistryManager, one takes an " +
                "IScopeGenerator plus an untyped parameters bag, and several are asymmetric by design " +
                "(a resource Redo after an Undo does not reload it). A hand-written table, not a sweep.",
        };

        // A driven family may still hold an operation whose VALUE type nothing here can invent. That
        // is a smaller debt than an undriven family and is kept separately, keyed by operation, so
        // adding a `Candidates` entry forces removing the excuse rather than quietly widening it.
        private static readonly Dictionary<string, string> WithoutCandidates = new()
        {
            ["OpMetaLevelLicense"] = "ILicense is an interface with several implementations, and " +
                                     "which one is 'a licence' is a content decision rather than a default",
            ["OpMetaLevelLogo"] = "ResourceKey names a file that has to exist for the value to mean " +
                                  "anything",
        };

        #endregion

        #region Discovery

        private static List<Type> ConcreteOperations() => ReflectionUtils
            .GetImplementations<LevelEditorOperation>()
            .Where(type => !type.IsAbstract)
            // The test stand-ins in this very assembly are reachable by the same reflection that
            // OperationPool uses, and are not operations anybody ships.
            .Where(type => type.Namespace != null
                           && type.Namespace.StartsWith("BH.GameEditor", StringComparison.Ordinal)
                           && !type.Namespace.EndsWith(".Tests", StringComparison.Ordinal))
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToList();

        /// <summary> The closed base whose open definition is <paramref name="definition"/>, or null
        /// when this operation is not in that family. </summary>
        private static Type ClosedBase(Type type, Type definition)
        {
            for (var current = type.BaseType; current != null; current = current.BaseType)
            {
                if (current.IsGenericType && current.GetGenericTypeDefinition() == definition)
                    return current;
            }

            return null;
        }

        // The family is the DIRECT child of LevelEditorOperation in the chain, i.e. the intermediate
        // base an operation was written against. An operation with no intermediate base at all is
        // one of the bespoke ones, and those are ONE bucket rather than 49 - which is what lets a
        // single excuse entry describe them.

        /// <summary> The family an operation belongs to, named the way `Excused` names one. </summary>
        private static string FamilyOf(Type type)
        {
            var root = typeof(LevelEditorOperation);
            if (type.BaseType == root) return root.Name;

            for (var current = type.BaseType; current != null && current != root; current = current.BaseType)
            {
                if (current.BaseType != root) continue;
                return current.IsGenericType ? current.GetGenericTypeDefinition().Name : current.Name;
            }

            return type.Name;
        }

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" operation(s) failed the round trip:");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        #endregion

        #region Fixture

        private sealed class Fixture
        {
            public Level Level;
            public LevelMeta Meta;
            public Prefab Scope;
            public RectObject Object;
        }

        /// <summary> A level holding one prefab template, holding one object of the given type. The
        /// template is inside the level, so one Level.Equals covers an edit made inside it. </summary>
        private static Fixture Build(Type objectType)
        {
            var level = new Level();
            var prefabId = new PrefabId(Guid.NewGuid());
            var prefab = new Prefab { PrefabId = prefabId };
            prefab.Root.Name = "round-trip";
            level.Resources.Prefabs.Add(prefabId, prefab);

            RectObject seeded = null;
            if (objectType != null)
            {
                seeded = (RectObject)Activator.CreateInstance(objectType);
                seeded.ObjectId = new ObjectId(ObjectIdValue);
                seeded.Name = "seeded";
                // NOT THE DEFAULT SPAN, which starts on the timeline's own first frame and is
                // therefore a degenerate fixture: a field bounded by the distance to frame 1 - a
                // placement's PlacementOffset is the one - has no room to move there, so every
                // candidate clamps back and the sweep reports an operation that works.
                seeded.Span = new FrameSpan(10, 20);
                prefab.Objects.Add(seeded.ObjectId, seeded);
                prefab.ObjectIdCounter = ObjectIdValue + 1;
            }

            return new Fixture { Level = level, Meta = new LevelMeta(), Scope = prefab, Object = seeded };
        }

        // THROUGH THE REAL POOL, not through Activator alone: an operation reaches its collaborators
        // in Construct - the state builder, the prefab materializer, and the editor's own settings,
        // which the creations read for what a new object measures - and a bare CreateInstance leaves
        // every one of them null. One pool for the whole fixture, since building one reflects over
        // every operation type in the AppDomain; nothing is released back into it, so each case still
        // gets an instance of its own.
        private static OperationPool _pool;

        [OneTimeSetUp]
        public void CreatePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            _pool = new OperationPool(settings, builder, new PrefabMaterializer(builder, null),
                new GameEditorSettings());
        }

        [OneTimeTearDown]
        public void DisposePool() => _pool?.Dispose();

        private static LevelEditorOperation New(Type type, Fixture fixture)
        {
            var operation = _pool.Get(type);
            operation.TargetScope = fixture.Scope;
            operation.TargetCounter = fixture.Scope;
            return operation;
        }

        // A THROW IS REPORTED AS A FAILURE OF ITS OWN OPERATION, never allowed to escape. A driver
        // sweeps dozens of leaves, so an exception leaving this method aborts the whole sweep and
        // names nothing - which is exactly what an ArgumentOutOfRangeException out of a keyframe
        // list did while the value family was being paired by the wrong key. Nothing here asserts,
        // so the catch cannot swallow one.

        /// <summary> Runs Redo/Undo/Redo and reports what broke, or null. Both halves of the contract
        /// are checked here so every driver states them once. </summary>
        private static string RoundTrip(LevelEditorOperation operation, Fixture fixture)
        {
            try
            {
                return RoundTripImpl(operation, fixture);
            }
            catch (Exception exception)
            {
                var inner = exception is TargetInvocationException { InnerException: not null } wrapped
                    ? wrapped.InnerException
                    : exception;

                return $"{operation.GetType().Name}: threw {inner.GetType().Name} - {inner.Message}";
            }
        }

        private static string RoundTripImpl(LevelEditorOperation operation, Fixture fixture)
        {
            var name = operation.GetType().Name;
            var levelState = default(LevelState);

            var beforeLevel = fixture.Level.Copy();
            var beforeMeta = fixture.Meta.Copy();

            operation.Redo(fixture.Level, fixture.Meta, ref levelState);

            var afterLevel = fixture.Level.Copy();
            var afterMeta = fixture.Meta.Copy();

            // A value that changes nothing makes the round trip pass without proving anything, so it
            // is a failure of the fixture rather than a pass of the operation.
            if (beforeLevel.Equals(afterLevel) && beforeMeta.Equals(afterMeta))
                return $"{name}: Redo changed nothing, so the round trip proved nothing";

            operation.Undo(fixture.Level, fixture.Meta, ref levelState);

            if (!beforeLevel.Equals(fixture.Level)) return $"{name}: Undo did not restore the level";
            if (!beforeMeta.Equals(fixture.Meta)) return $"{name}: Undo did not restore the metadata";

            operation.Redo(fixture.Level, fixture.Meta, ref levelState);

            if (!afterLevel.Equals(fixture.Level)) return $"{name}: a second Redo differs from the first";
            if (!afterMeta.Equals(fixture.Meta)) return $"{name}: a second Redo differs from the first (metadata)";

            return null;
        }

        #endregion

        #region Value candidates

        // CANDIDATES RATHER THAN A VALUE, because what an operation needs is a value DIFFERENT from
        // the one the fixture already holds, and which one that is depends on the field: `true` is a
        // change for WordWrap and a no-op for Active. The driver walks the list until the level
        // moves, and reports a type whose whole list was a no-op.
        private static IReadOnlyList<object> Candidates(Type type)
        {
            if (type == typeof(bool)) return new object[] { true, false };
            if (type == typeof(string)) return new object[] { "round-trip", string.Empty };
            if (type == typeof(int)) return new object[] { 7, 3 };
            if (type == typeof(uint)) return new object[] { 7u, 3u };
            if (type == typeof(float)) return new object[] { 1.5f, 0.25f };
            if (type == typeof(FrameSpan)) return new object[] { new FrameSpan(5, 10), new FrameSpan(1, 2) };
            if (type == typeof(IString))
                return new object[] { new StringValue("round-trip"), new StringValue("other") };

            if (type.IsEnum) return Enum.GetValues(type).Cast<object>().ToList();

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                var element = type.GetGenericArguments()[0];
                var filled = MakeList(type, element);
                return filled == null ? Array.Empty<object>() : new[] { filled, Activator.CreateInstance(type) };
            }

            // The resource ids are all a single int behind a name, so one rule covers every one of
            // them rather than a line each.
            var fromInt = type.GetConstructor(new[] { typeof(int) });
            if (fromInt != null && type.IsValueType)
                return new[] { fromInt.Invoke(new object[] { 7 }), fromInt.Invoke(new object[] { 3 }) };

            return Array.Empty<object>();
        }

        private static object MakeList(Type listType, Type element)
        {
            object item;
            if (element == typeof(string)) item = "round-trip";
            else if (element.GetConstructor(Type.EmptyTypes) != null) item = Activator.CreateInstance(element);
            else return null;

            var list = (IList)Activator.CreateInstance(listType);
            list.Add(item);
            return list;
        }

        // Most-derived first: a leaf may HIDE the base's Init with one of the same shape (three of
        // the settings operations do), and calling the base's would skip whatever the leaf added.
        private static MethodInfo Init(Type type, params Type[] parameters) => type
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.Name == "Init"
                             && method.GetParameters().Select(parameter => parameter.ParameterType)
                                 .SequenceEqual(parameters))
            .OrderByDescending(Depth)
            .FirstOrDefault();

        private static int Depth(MethodInfo method)
        {
            var depth = 0;
            for (var current = method.DeclaringType; current != null; current = current.BaseType) depth++;
            return depth;
        }

        #endregion

        #region Drivers

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryEditObjectOperation_RoundTrips()
        {
            var failures = new List<string>();
            var driven = 0;

            foreach (var type in ConcreteOperations())
            {
                var closed = ClosedBase(type, EditObject);
                if (closed == null) continue;

                var valueType = closed.GetGenericArguments()[0];
                var objectType = closed.GetGenericArguments()[1];
                var candidates = Candidates(valueType);

                if (candidates.Count == 0)
                {
                    if (!WithoutCandidates.ContainsKey(type.Name))
                        failures.Add($"{type.Name}: no value candidate for {valueType.Name} - add one " +
                                     "to Candidates, or to WithoutCandidates with a reason");
                    continue;
                }

                driven++;
                failures.AddRange(DriveWithCandidates(type, objectType, valueType, candidates,
                    (operation, fixture, value) =>
                    {
                        var init = Init(type, typeof(ObjectId), valueType);
                        if (init == null) return $"{type.Name}: no Init(ObjectId, {valueType.Name})";
                        init.Invoke(operation, new[] { (object)fixture.Object.ObjectId, value });
                        return null;
                    }));
            }

            Assert.GreaterOrEqual(driven, 10, "the family filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryUpdateValueOperation_RoundTrips()
        {
            var failures = new List<string>();
            var driven = 0;

            foreach (var type in ConcreteOperations())
            {
                var closed = ClosedBase(type, UpdateValue);
                if (closed == null) continue;

                var valueType = closed.GetGenericArguments()[0];
                var candidates = Candidates(valueType);

                if (candidates.Count == 0)
                {
                    if (!WithoutCandidates.ContainsKey(type.Name))
                        failures.Add($"{type.Name}: no value candidate for {valueType.Name} - add one " +
                                     "to Candidates, or to WithoutCandidates with a reason");
                    continue;
                }

                driven++;
                failures.AddRange(DriveWithCandidates(type, null, valueType, candidates,
                    (operation, _, value) =>
                    {
                        // A leaf may hide the base's Init with its own single-argument one - both
                        // shapes take exactly the value, so either is found by the same lookup.
                        var init = Init(type, valueType);
                        if (init == null) return $"{type.Name}: no Init({valueType.Name})";
                        init.Invoke(operation, new[] { value });
                        return null;
                    }));
            }

            Assert.GreaterOrEqual(driven, 10, "the family filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        // A KEYFRAME FAMILY NEEDS NO SEEDING FOR ITS ADD, and that is what let this one be driven at
        // all: `InitAdd` builds the keyframe itself through the leaf's own `BuildNewKeyframe`, so
        // the fixture supplies nothing. Remove and Move then seed themselves - the Add commits, and
        // the frame it left behind is what the other two act on.
        //
        // All three are checked per operation because they are three different bodies with three
        // different caches: Add remembers nothing, Remove caches the keyframe it took (or Undo has
        // nothing to put back), and Move is a Remove and an Insert whose Undo has to run them in the
        // opposite order.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryKeyframeOperation_RoundTripsAddRemoveAndMove()
        {
            var failures = new List<string>();
            var driven = 0;

            foreach (var type in ConcreteOperations())
            {
                var closed = ClosedBase(type, Keyframe);
                if (closed == null) continue;

                var objectType = closed.GetGenericArguments()[0];
                driven++;

                failures.AddRange(DriveKeyframeAdd(type, objectType));
                failures.AddRange(DriveKeyframeRemove(type, objectType));
                failures.AddRange(DriveKeyframeMove(type, objectType));
            }

            Assert.GreaterOrEqual(driven, 13, "the family filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        /// <summary> Reads the keyframe standing at <paramref name="frame"/> out of the operation's
        /// own track, copies it and moves its Ease - the smallest edit that is a real value edit for
        /// every keyframe family, whatever payload it carries. Null on failure, with the reason.
        /// </summary>
        private static object BuildEditedKeyframe(LevelEditorOperation operation, Fixture fixture,
            int frame, out string reason)
        {
            reason = null;

            var accessor = operation.GetType()
                .GetMethod("GetKeyframes", BindingFlags.Instance | BindingFlags.NonPublic);

            if (accessor == null)
            {
                reason = "no protected GetKeyframes(TObject) to read the seeded keyframe back from";
                return null;
            }

            if (accessor.Invoke(operation, new object[] { fixture.Object }) is not IList list)
            {
                reason = "GetKeyframes did not answer with a list";
                return null;
            }

            var seeded = list.Cast<IFrame>().FirstOrDefault(keyframe => keyframe.Frame == frame);
            if (seeded == null)
            {
                reason = $"the twin seeded nothing at frame {frame}";
                return null;
            }

            var copy = seeded.GetType().GetMethod("Copy", Type.EmptyTypes)?.Invoke(seeded, null);
            if (copy == null)
            {
                reason = $"{seeded.GetType().Name} has no Copy()";
                return null;
            }

            var ease = copy.GetType().GetProperty("Ease");
            if (ease == null || ease.PropertyType != typeof(EaseType))
            {
                reason = $"{copy.GetType().Name} carries no Ease to move";
                return null;
            }

            var current = (EaseType)ease.GetValue(copy);
            var moved = Enum.GetValues(typeof(EaseType)).Cast<EaseType>().First(value => value != current);
            ease.SetValue(copy, moved);

            return copy;
        }

        private static IEnumerable<string> DriveKeyframeAdd(Type type, Type objectType)
        {
            var fixture = Build(objectType);
            var operation = New(type, fixture);

            var init = InitNamed(type, "InitAdd", typeof(ObjectId), typeof(int));
            if (init == null) return new[] { $"{type.Name}: no InitAdd(ObjectId, int)" };

            init.Invoke(operation, new object[] { fixture.Object.ObjectId, KeyframeFrame });

            var failure = RoundTrip(operation, fixture);
            return failure == null ? Array.Empty<string>() : new[] { $"add: {failure}" };
        }

        private static IEnumerable<string> DriveKeyframeRemove(Type type, Type objectType)
        {
            var fixture = Build(objectType);
            var seeded = SeedKeyframe(type, fixture, KeyframeFrame);
            if (seeded != null) return new[] { seeded };

            var operation = New(type, fixture);
            var init = InitNamed(type, "InitRemove", typeof(ObjectId), typeof(int));
            if (init == null) return new[] { $"{type.Name}: no InitRemove(ObjectId, int)" };

            init.Invoke(operation, new object[] { fixture.Object.ObjectId, KeyframeFrame });

            var failure = RoundTrip(operation, fixture);
            return failure == null ? Array.Empty<string>() : new[] { $"remove: {failure}" };
        }

        private static IEnumerable<string> DriveKeyframeMove(Type type, Type objectType)
        {
            var fixture = Build(objectType);
            var seeded = SeedKeyframe(type, fixture, KeyframeFrame);
            if (seeded != null) return new[] { seeded };

            var operation = New(type, fixture);
            var init = InitNamed(type, "InitMove", typeof(ObjectId), typeof(int), typeof(int));
            if (init == null) return new[] { $"{type.Name}: no InitMove(ObjectId, int, int)" };

            init.Invoke(operation, new object[] { fixture.Object.ObjectId, KeyframeFrame, KeyframeFrame + 5 });

            var failure = RoundTrip(operation, fixture);
            return failure == null ? Array.Empty<string>() : new[] { $"move: {failure}" };
        }

        /// <summary> Commits one Add so Remove and Move have something to act on, using the same
        /// operation type rather than reaching into the object's own list - the track a leaf owns is
        /// behind a protected accessor, and a second way of finding it is a second thing to keep in
        /// step. Returns a failure message, or null. </summary>
        private static string SeedKeyframe(Type type, Fixture fixture, int frame)
        {
            var operation = New(type, fixture);
            var init = InitNamed(type, "InitAdd", typeof(ObjectId), typeof(int));

            if (init == null) return $"{type.Name}: no InitAdd(ObjectId, int) to seed with";

            init.Invoke(operation, new object[] { fixture.Object.ObjectId, frame });

            var levelState = default(LevelState);
            operation.Redo(fixture.Level, fixture.Meta, ref levelState);

            return null;
        }

        /// <summary> The Init-shaped lookup for a family whose entry points are not called Init. </summary>
        private static MethodInfo InitNamed(Type type, string name, params Type[] parameters) => type
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.Name == name
                && method.GetParameters().Select(parameter => parameter.ParameterType)
                    .SequenceEqual(parameters))
            .OrderByDescending(Depth)
            .FirstOrDefault();

        /// <summary> A frame inside every fixture object's own span, so a keyframe placed there is
        /// legal data. </summary>
        private const int KeyframeFrame = 3;

        // THE VALUE FAMILY IS SEEDED BY ITS OWN STRUCTURAL TWIN, AND THE PAIRING IS BY NAME - which
        // is the project's own stated convention ("one keyframe field = one OpKeyXxx/OpKeyXxxValue
        // pair", GameEditor's CLAUDE.md) rather than a guess. Pairing by GENERIC ARGUMENTS was tried
        // first and is ambiguous exactly where it matters: AnchorMin and AnchorMax close over the
        // same three types, so the lookup seeded one track and the operation then edited the other,
        // which surfaced as an index-out-of-range from deep inside the base rather than as anything
        // readable. The three types are still compared - as a CONSISTENCY check on the pair, which
        // is what that comparison is actually good for.
        //
        // THE REPLACEMENT IS THE SEEDED KEYFRAME ITSELF, COPIED, WITH ITS EASE MOVED - and every
        // other way of building one was tried first and is wrong here. A default-constructed
        // keyframe is what the structural twin already seeded (it builds from the object's own
        // current value, and the fixture object holds defaults), so Redo overwrote a keyframe with
        // its own equal and RoundTrip correctly reported that it proved nothing; and two of the
        // thirteen cannot be constructed at all, their TKeyframe being an INTERFACE - `IColor4X4Key`
        // and `IFontSizeKey` are polymorphic keyframe families, so which concrete class a track
        // holds is a content decision the track already made. Reading the seeded instance back
        // answers both: the concrete type comes from the list, and `Ease` is a field EVERY keyframe
        // family here carries, so one uniform edit is a real value edit for all thirteen.
        //
        // The list is reached through the operation's own protected `GetKeyframes` rather than by
        // naming the object's property, for the reason SeedKeyframe already gives: the track a leaf
        // owns is that leaf's own answer, and a second way of finding it is a second thing to keep
        // in step.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryKeyframeValueOperation_RoundTrips()
        {
            var failures = new List<string>();
            var structural = ConcreteOperations()
                .Select(type => (type, closed: ClosedBase(type, Keyframe)))
                .Where(pair => pair.closed != null)
                .ToList();

            var driven = 0;

            foreach (var type in ConcreteOperations())
            {
                var closed = ClosedBase(type, KeyframeValue);
                if (closed == null) continue;

                var arguments = closed.GetGenericArguments();
                var objectType = arguments[0];
                var keyframeType = arguments[1];

                const string valueSuffix = "Value";

                if (!type.Name.EndsWith(valueSuffix, StringComparison.Ordinal))
                {
                    failures.Add($"{type.Name} does not end in '{valueSuffix}' - the naming pair " +
                        "this lookup rests on is broken");
                    continue;
                }

                var twinName = type.Name[..^valueSuffix.Length];
                var match = structural.FirstOrDefault(candidate => candidate.type.Name == twinName);
                var twin = match.type;

                if (twin == null)
                {
                    failures.Add($"{type.Name}: no structural operation called {twinName}");
                    continue;
                }

                if (!match.closed.GetGenericArguments().SequenceEqual(arguments))
                {
                    failures.Add($"{type.Name} and {twinName} are named as a pair but close over " +
                        "different types");
                    continue;
                }

                driven++;

                var fixture = Build(objectType);
                var seeded = SeedKeyframe(twin, fixture, KeyframeFrame);
                if (seeded != null)
                {
                    failures.Add(seeded);
                    continue;
                }

                var operation = New(type, fixture);
                var init = InitNamed(type, "Init", typeof(ObjectId), typeof(int), keyframeType);

                if (init == null)
                {
                    failures.Add($"{type.Name}: no Init(ObjectId, int, {keyframeType.Name})");
                    continue;
                }

                var replacement = BuildEditedKeyframe(operation, fixture, KeyframeFrame, out var reason);
                if (replacement == null)
                {
                    failures.Add($"{type.Name}: {reason}");
                    continue;
                }

                init.Invoke(operation, new object[] { fixture.Object.ObjectId, KeyframeFrame, replacement });

                var failure = RoundTrip(operation, fixture);
                if (failure != null) failures.Add(failure);
            }

            Assert.GreaterOrEqual(driven, 13, "the family filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }

        // CREATING AN OBJECT IS THE ONE FAMILY THE PLAIN ROUND TRIP CANNOT JUDGE, and the reason is
        // a design decision rather than a defect: Redo MINTS an id off TargetCounter, and Undo
        // deliberately does NOT wind the counter back. Winding it back would let the next create
        // take the id the undone one is still holding in its cache, and the redo-after-undo that
        // cache exists for would then re-add a collision. So a created-then-undone level is not
        // Equals-identical to what it was - it carries a counter one higher - and asserting
        // otherwise would be asserting a bug into existence.
        //
        // What IS the contract, and what this checks instead: Undo removes exactly what Redo added,
        // and a second Redo re-adds THE SAME object under THE SAME id without minting again.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryCreateObjectOperation_RoundTrips()
        {
            var failures = new List<string>();
            var driven = 0;

            foreach (var type in ConcreteOperations())
            {
                if (ClosedBase(type, CreateObject) == null) continue;

                driven++;
                var fixture = Build(null);
                var operation = New(type, fixture);

                var init = Init(type, typeof(int));
                if (init == null)
                {
                    failures.Add($"{type.Name}: no Init(int)");
                    continue;
                }

                init.Invoke(operation, new object[] { Frame });
                var levelState = default(LevelState);

                operation.Redo(fixture.Level, fixture.Meta, ref levelState);

                var minted = fixture.Scope.Objects.Keys.ToList();
                var counterAfterMint = fixture.Scope.ObjectIdCounter;

                if (minted.Count != 1)
                {
                    failures.Add($"{type.Name}: Redo created {minted.Count} objects, expected 1");
                    continue;
                }

                var created = fixture.Scope.Objects[minted[0]].Copy();

                operation.Undo(fixture.Level, fixture.Meta, ref levelState);

                if (fixture.Scope.Objects.Count != 0)
                    failures.Add($"{type.Name}: Undo left {fixture.Scope.Objects.Count} object(s) behind");

                operation.Redo(fixture.Level, fixture.Meta, ref levelState);

                if (!fixture.Scope.Objects.Keys.OrderBy(id => id.value).SequenceEqual(minted))
                    failures.Add($"{type.Name}: a second Redo minted a different id - the cache " +
                                 "that makes redo-after-undo re-add the SAME object is not holding");

                if (fixture.Scope.ObjectIdCounter != counterAfterMint)
                    failures.Add($"{type.Name}: a second Redo advanced the id counter to " +
                                 $"{fixture.Scope.ObjectIdCounter}, so it minted again instead of replaying");

                if (fixture.Scope.Objects.TryGetValue(minted[0], out var again) && !created.Equals(again))
                    failures.Add($"{type.Name}: a second Redo re-added a DIFFERENT object");
            }

            Assert.GreaterOrEqual(driven, 5, "the family filter matched almost nothing");
            Assert.IsEmpty(failures, Report(failures));
        }


        /// <summary> Walks the candidates until one moves the level, then round trips it. </summary>
        private static IEnumerable<string> DriveWithCandidates(Type type, Type objectType, Type valueType,
            IReadOnlyList<object> candidates, Func<LevelEditorOperation, Fixture, object, string> initialise)
        {
            string lastFailure = null;

            foreach (var candidate in candidates)
            {
                var fixture = Build(objectType);
                var operation = New(type, fixture);

                var initFailure = initialise(operation, fixture, candidate);
                if (initFailure != null) return new[] { initFailure };

                var failure = RoundTrip(operation, fixture);
                if (failure == null) return Array.Empty<string>();

                // "changed nothing" is the candidate's fault; anything else is the operation's and
                // is reported immediately rather than hidden by the next candidate passing.
                if (!failure.Contains("changed nothing", StringComparison.Ordinal)) return new[] { failure };
                lastFailure = failure;
            }

            return new[]
            {
                $"{type.Name}: no candidate for {valueType.Name} changed the level ({lastFailure})",
            };
        }

        #endregion

        // THE ACCOUNTING, and the reason the drivers above are allowed to be partial. Every concrete
        // operation belongs to a family; a family is either driven here or named in `Excused` with
        // the reason it is not. A new operation in a driven family is covered the day it is written;
        // a new family is uncovered and says so.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryOperationFamily_IsDrivenOrExcused()
        {
            var operations = ConcreteOperations();
            var drivenNames = Driven.Select(definition => definition.Name).ToHashSet();
            var unaccounted = new List<string>();

            foreach (var group in operations.GroupBy(FamilyOf).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                if (drivenNames.Contains(group.Key)) continue;
                if (Excused.ContainsKey(group.Key)) continue;

                unaccounted.Add($"{group.Key} ({group.Count()} operation(s), e.g. " +
                                $"{group.OrderBy(type => type.Name, StringComparer.Ordinal).First().Name}): " +
                                "drive it above or add it to Excused with a reason");
            }

            Assert.GreaterOrEqual(operations.Count, 150, "the reflection filter matched almost nothing");
            Assert.IsEmpty(unaccounted, Report(unaccounted));
        }

        // An entry that no longer names a family is a reason nobody can act on, and the list is the
        // only record of what is left to do - so it is kept honest from both ends.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryExcuse_StillNamesAFamilyThatExists()
        {
            var families = ConcreteOperations().Select(FamilyOf).ToHashSet();
            var stale = Excused.Keys.Where(name => !families.Contains(name)).ToList();

            CollectionAssert.IsEmpty(stale,
                "Excused names families that no longer exist - remove the entries: " + string.Join(", ", stale));
        }
    }
}