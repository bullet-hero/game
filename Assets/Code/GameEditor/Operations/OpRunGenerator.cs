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
    // One operation for EVERY Content/Modifier generator. It runs ONCE, on the first Redo; later Redo/Undo
    // replay the GeneratorChangeLog its context journaled (a rerun would mint fresh ObjectIds). LevelState is
    // rebuilt wholesale: RemoveLevel BEFORE the model changes (it reads Resources), AddLevel after.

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

        public override bool WasRefused => !HasChanges;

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
                // Belt and braces: the UI already disables a LevelScope generator in Prefab Mode
                // (GeneratorsView); an empty journal keeps the undo stack consistent.
                BHLogger.LogError<OpRunGenerator>(
                    $"{_generator.NameKey} needs level scope but ran against a Prefab template - skipped");
                _log = new GeneratorChangeLog();
                return;
            }

            // The one bulk create that cannot count itself first: what a run produces is decided inside it,
            // so a whole scope's budget is reserved (BulkRunReserve); near the end of the id space the run is
            // refused.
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

        // TargetScope/TargetCounter are pinned before the first Redo, so Prefab Mode works for free; the
        // level case combines Level.Game with Level.Settings (a Prefab is its own scope AND counter).
        private GeneratorContext CreateContext(Level level)
        {
            var scope = TargetScope ?? level.Game;
            if (scope == level.Game)
                return new GeneratorContext(level, FrameSpan.FromBounds(_startFrame, _endFrame), _parent, _layer, _seed,
                    _selection,
                    _groupName, _splitLayers);

            if (_generator.Requirements.HasFlag(GeneratorRequirements.LevelScope)) return null;

            var counter = TargetCounter ?? (IObjectIdCounter)level.Settings;
            return new GeneratorContext(scope, counter, level.Settings, level.Resources,
                FrameSpan.FromBounds(_startFrame, _endFrame), _parent, _layer, _seed, _selection, _groupName,
                _splitLayers);
        }
    }
}