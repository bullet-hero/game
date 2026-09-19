using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Generators;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations
{
    // One operation for EVERY Content/Modifier generator, present and future. A generator can create,
    // edit and delete objects, add resources and rewrite level-global tracks in a single run, so
    // there is no per-field operation to route it through - the same reasoning that made
    // OpLevelFixRules a whole-aggregate swap. The difference is that a generator run knows exactly
    // what it touched: GeneratorContext journals every mutation into a GeneratorChangeLog, so undo
    // costs what the run cost, not what the level weighs (see the SDK's GeneratorChangeLog header).
    //
    // The generator runs ONCE, on the first Redo. Every later Redo/Undo replays that journal instead
    // of re-running it - re-running would mint fresh ObjectIds on each redo, so anything holding an
    // id from before (selection, an inspector, another operation in the undo stack) would silently
    // point at nothing.
    //
    // LevelState is rebuilt wholesale around the change, exactly like OpLevelFixRules: a generator
    // may touch objects, resources, audio and camera/post-processing tracks in one go, and there is
    // no incremental path that covers all of those. RemoveLevel has to run BEFORE the model changes
    // (it reads the level's current Resources to decide what leaves LevelState) and AddLevel after.

    /// <summary> Runs one Content/Modifier generator as a single undoable step. </summary>
    public class OpRunGenerator : LevelEditorOperation
    {
        public override string OperationNameKey => "op_run_generator";

        private IScopeGenerator _generator;
        private object _parameters;
        private int _startFrame;
        private int _endFrame;
        private ObjectId _parent;
        private int _layer;
        private uint _seed;
        private ObjectId[] _selection;
        private string _groupName;
        private bool _splitLayers;

        private GeneratorChangeLog _log;
        private ObjectId[] _createdIds = Array.Empty<ObjectId>();

        /// <summary> Objects the run created, valid right after Execute - a caller selects these so
        /// the author can immediately move what they just generated. </summary>
        public IReadOnlyList<ObjectId> CreatedIds => _createdIds;

        /// <summary> Whether the run actually produced anything, valid right after Execute. A
        /// generator refusing its inputs (see Requirements) leaves an empty journal rather than
        /// throwing, so a caller checks this before selecting/reporting. </summary>
        public bool HasChanges => _log is { Count: > 0 };

        /// <summary> groupName non-empty wraps everything the run creates in one container object of
        /// that name, splitLayers gives each created object its own layer (both are
        /// GeneratorContext features) - part of the run, so they land in this same undo step. </summary>
        public void Init(IScopeGenerator generator, object parameters, int startFrame, int endFrame,
            ObjectId parent, int layer, uint seed, ObjectId[] selection = null, string groupName = null,
            bool splitLayers = false)
        {
            _generator = generator ?? throw new ArgumentNullException(nameof(generator));
            _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
            _startFrame = startFrame;
            _endFrame = endFrame;
            _parent = parent;
            _layer = layer;
            _seed = seed;
            _selection = selection ?? Array.Empty<ObjectId>();
            _groupName = groupName;
            _splitLayers = splitLayers;
        }

        public override void Reset()
        {
            _generator = null;
            _parameters = null;
            _startFrame = FrameRules.NoFrame;
            _endFrame = FrameRules.NoFrame;
            _parent = ObjectId.Null;
            _layer = 0;
            _seed = 0;
            _selection = Array.Empty<ObjectId>();
            _groupName = null;
            _splitLayers = false;

            _log = null;
            _createdIds = Array.Empty<ObjectId>();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            StateBuilder.RemoveLevel(level, ref levelState);

            if (_log == null) RunOnce(level);
            else _log.Reapply();

            StateBuilder.AddLevel(level, ref levelState);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            StateBuilder.RemoveLevel(level, ref levelState);
            _log?.Revert();
            StateBuilder.AddLevel(level, ref levelState);
        }

        private void RunOnce(Level level)
        {
            var context = CreateContext(level);
            if (context == null)
            {
                // Belt and braces - the UI already disables a LevelScope generator in Prefab Mode
                // (see Services.GameEditor's GeneratorsView). Landing here means something bypassed
                // that check, and an empty journal keeps the undo stack consistent instead of
                // half-applying a run that can't work.
                BHLogger.LogError<OpRunGenerator>(
                    $"{_generator.NameKey} needs level scope but ran against a Prefab template - skipped");
                _log = new GeneratorChangeLog();
                return;
            }

            // THE ONE BULK CREATE THAT CANNOT COUNT ITSELF FIRST. A paste knows how many objects it
            // copies and a materialize knows its template's size, but what a generator produces is
            // decided inside the run - so the reservation is for a whole scope's object budget,
            // which is the most any single run may legitimately add. Until a counter is within that
            // budget of the end of the id space this costs nothing, and once it is, refusing the run
            // outright is the only way to be sure it does not commit half of itself.
            if (!ObjectIdBudget.TryReserve(context.Counter, ObjectIdBudget.BulkRunReserve,
                    $"Running generator {_generator.NameKey}"))
            {
                _log = new GeneratorChangeLog();
                return;
            }

            var result = _generator.Run(context, _parameters);
            _log = result.Log;
            _createdIds = result.CreatedIds;
        }

        // TargetScope/TargetCounter are pinned by Services.GameEditor's EditorExtensions.Execute
        // before this first Redo (see LevelEditorOperation.TargetScope's own doc comment), which is
        // what makes Prefab Mode work here for free: the context simply carries whichever scope was
        // active. The level case has to combine Level.Game with Level.Settings explicitly - unlike a
        // Prefab, which is its own scope AND its own id counter.
        private GeneratorContext CreateContext(Level level)
        {
            var scope = TargetScope ?? level.Game;
            if (scope == level.Game)
                return new GeneratorContext(level, FrameSpan.FromBounds(_startFrame, _endFrame), _parent, _layer, _seed, _selection,
                    _groupName, _splitLayers);

            if (_generator.Requirements.HasFlag(GeneratorRequirements.LevelScope)) return null;

            var counter = TargetCounter ?? (IObjectIdCounter)level.Settings;
            return new GeneratorContext(scope, counter, level.Settings, level.Resources,
                FrameSpan.FromBounds(_startFrame, _endFrame), _parent, _layer, _seed, _selection, _groupName, _splitLayers);
        }
    }
}
