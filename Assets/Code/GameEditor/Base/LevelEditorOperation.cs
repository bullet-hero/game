using System;
using BH.Core;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.SettingGroups;

namespace BH.GameEditor.Base
{
    public abstract class LevelEditorOperation : IDisposable
    {
        public LevelStateBuilder StateBuilder { get; internal set; }
        public PrefabMaterializer PrefabMaterializer { get; internal set; }

        // The author's own preferences, held by reference: UserSettings.Pull fills the live instance, so the
        // pointer survives a settings change. Construction-time, never cleared by Reset.

        /// <summary> The editor half of UserSettings. Read by the creations for what a new object
        /// measures (see Base/SizeSeed). </summary>
        public GameEditorSettings Settings { get; internal set; }

        // The object dictionary this operation reads/writes: level.Game, or a Prefab template in Prefab Mode.
        // Pinned once by EditorExtensions.Execute before the FIRST Redo and replayed as pinned; null =
        // level.Game.
        public IObjectScope TargetScope { get; set; }

        // Owner of TargetScope's ObjectId namespace (level.Settings or the Prefab), set alongside it. Read
        // only by CreateObjectOperation, the one base that mints ids.
        public IObjectIdCounter TargetCounter { get; set; }

        // Opaque selection-restore payload (ObjectId[] or KeyId[], see EditorExtensions.ExecuteAndSelect):
        // folds an operation's automatic selection change into its own undo step without this layer knowing
        // the UI types. Never inspected here; null = nothing to apply.
        public object SelectionSnapshotBefore { get; set; }
        public object SelectionSnapshotAfter { get; set; }

        internal void Construct(LevelStateBuilder builder, PrefabMaterializer prefabMaterializer,
            GameEditorSettings settings)
        {
            StateBuilder = builder;
            PrefabMaterializer = prefabMaterializer;
            Settings = settings;
        }

        public abstract string OperationNameKey { get; }

        /// <summary> Free text the History tab shows after the name; copied onto the node like the
        /// name. Null for every operation but an AI batch. </summary>
        public virtual string OperationCaption => null;

        // The name says WHAT KIND of edit, this says WHICH. Called ONCE after the first Redo and copied onto
        // the OperationNode (a pooled operation is Reset on eviction); after Redo because a creation has no
        // id before it. Null means the name says everything.

        /// <summary> Ids, tracks, frames and values behind this edit, in numbers rather than in a
        /// sentence - see <see cref="OperationDetails"/>. Null when the name says it all. </summary>
        public virtual string Describe(Level level) => null;

        // OperationGraph.Capacity counts NODES: one delete-everything is a node holding 50k cloned objects.
        // Count EXCLUSIVE ownership only (an over-count evicts a reachable branch for no memory back). Read
        // on every Add, so O(1): a stored Count, never a walk.

        /// <summary> How many level objects this operation holds outside the level, for its own
        /// undo. Zero for everything that caches only ids and values. </summary>
        public virtual int RetainedObjects => 0;

        // Read by LevelEditor.Execute right after the first Redo: a refusal is retracted from the history
        // instead of leaving a step that undoes nothing.

        /// <summary> True when the last Redo changed nothing because the operation declined. </summary>
        public virtual bool WasRefused => false;

        public virtual void Reset()
        {
        }

        public virtual void Dispose()
        {
            Reset();
        }

        public abstract void Redo(Level level, LevelMeta meta, ref LevelState levelState);
        public abstract void Undo(Level level, LevelMeta meta, ref LevelState levelState);
    }
}