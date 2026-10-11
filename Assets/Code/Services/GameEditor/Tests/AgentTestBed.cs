using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Controls;
using BH.Core.Models.Groups;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Agent;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.Services.GameEditor.Agent;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // A real LevelState needs the game's registries, so a test brings only the native groups its verb
    // writes; model-only verbs run over the default one.

    /// <summary> Runs batches through the real operations over a level, or over a template as the scope. </summary>
    internal sealed class AgentTestBed : IDisposable
    {
        public readonly OperationPool Pool;
        public readonly OperationBuffer Buffer;
        public readonly LevelEditor Editor;
        public readonly Level Level = new();
        public readonly LevelMeta Meta = new();
        public readonly Prefab Scope;
        public LevelState State;

        public AgentStepContext Context;
        public ParsedBatch Parsed;

        private bool _audioState;
        private bool _cameraState;

        public AgentTestBed(bool templateScope = false)
        {
            var builder = new LevelStateBuilder(null, null, null, null);
            Pool = new OperationPool(ScriptableObject.CreateInstance<LevelEditorSettings>(), builder,
                new PrefabMaterializer(builder, ScriptableObject.CreateInstance<ResourceSettings>()),
                new GameEditorSettings());
            Buffer = new OperationBuffer(Pool, new GameEditorSettings(), PlatformKind.Desktop);
            Editor = new LevelEditor(Buffer, Pool);

            Level.Settings.Fps = 60;
            Level.Settings.FrameDuration = 600;
            if (templateScope) Scope = AddTemplate();
        }

        /// <summary> A template in the level's resources; empty unless the caller fills it. </summary>
        public Prefab AddTemplate()
        {
            var template = new Prefab
            {
                PrefabId = PrefabId.NewGuid(),
                ObjectIdCounter = 1,
                Root = { Span = new FrameSpan(FrameRules.MinFrame, 600) },
            };
            Level.Resources.Prefabs.Add(template.PrefabId, template);
            return template;
        }

        public void WithAudioState()
        {
            State.Ids = new IdsGroup(8, 8, 8);
            State.Audio = new AudioGroup(8, 64);
            _audioState = true;
        }

        public void WithCameraState()
        {
            State.Camera = new CameraGroup(16);
            _cameraState = true;
        }

        public bool Run(string ops)
        {
            Parsed = AgentBatchParser.ParseJson("{\"expectedRevision\":0,\"ops\":" + ops + "}", 60, Meta);
            Context = new AgentStepContext(Pool) { PlannedCreates = Parsed.Creates };
            var batch = Pool.Get<OpAgentBatch>();
            batch.Init("test", Pool, Context, Parsed.Steps);
            if (Scope != null)
            {
                batch.TargetScope = Scope;
                batch.TargetCounter = Scope;
            }

            return Editor.Execute(batch, Level, Meta, ref State);
        }

        /// <summary> Runs steps built by hand (a handler's own steps, not an <c>edit.batch</c>) as one batch.
        /// </summary>
        public bool RunSteps(List<IAgentStep> steps)
        {
            Parsed = null;
            Context = new AgentStepContext(Pool);
            var batch = Pool.Get<OpAgentBatch>();
            batch.Init("test", Pool, Context, steps);
            if (Scope != null)
            {
                batch.TargetScope = Scope;
                batch.TargetCounter = Scope;
            }

            return Editor.Execute(batch, Level, Meta, ref State);
        }

        public void Undo() => Editor.Undo(Level, Meta, ref State);
        public void Redo() => Editor.Redo(Level, Meta, ref State);

        public void Dispose()
        {
            if (_audioState)
            {
                State.Audio.Dispose();
                State.Ids.Dispose();
            }

            if (_cameraState) State.Camera.Dispose();
            Editor.Dispose();
            Buffer.Dispose();
            Pool.Dispose();
        }
    }
}
