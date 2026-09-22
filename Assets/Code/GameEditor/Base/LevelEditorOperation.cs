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

        // THE AUTHOR'S OWN PREFERENCES, held by reference rather than copied: UserSettings.Pull
        // takes a reloaded file's contents INTO the live instances (IMoveable), so this pointer stays
        // valid across a settings change and an operation executed afterwards reads the new number.
        // Construction-time like the two above, and never cleared by Reset.

        /// <summary> The editor half of UserSettings. Read by the creations for what a new object
        /// measures (see Base/SizeSeed). </summary>
        public GameEditorSettings Settings { get; internal set; }

        // Which object dictionary this operation reads/writes - level.Game by default, or a
        // Prefab's own template while editing its content in Prefab Mode. Set once by
        // Services.GameEditor's EditorExtensions.Execute right before the FIRST Redo and never
        // touched again for the rest of this operation's undo/redo lifetime (LevelEditor.Undo/Redo
        // replay against whatever scope was pinned at Execute time, not whatever scope happens to
        // be active later) - see EditObjectOperation/CreateObjectOperation/KeyframeOperation/
        // KeyframeValueOperation, the only bases that read it. Null (unset) falls back to
        // level.Game, so any caller that bypasses EditorExtensions keeps working unmodified.
        public IObjectScope TargetScope { get; set; }

        // The id counter that owns TargetScope's own ObjectId namespace - level.Settings for
        // level.Game, or the Prefab itself (same object as TargetScope) while editing a template.
        // Set alongside TargetScope, same lifetime/fallback rules. Only CreateObjectOperation reads
        // this (the only base that mints brand-new ids).
        public IObjectIdCounter TargetCounter { get; set; }

        // Opaque selection-restore payload - see Services.GameEditor's EditorExtensions.
        // ExecuteAndSelect(Key)/RedoWithSelection/UndoWithSelection. Lets an operation that
        // naturally causes an automatic selection change (e.g. creating a new object/keyframe, or
        // moving a keyframe to a new frame) fold that selection change into its OWN undo step, so
        // Undo restores whatever was selected right before this operation and Redo restores what
        // was selected right after - without THIS layer (engine/UI-agnostic) needing to know about
        // SelectionService/KeySelectionService/KeyId (all Services.GameEditor, an upper layer) at
        // all, symmetric with TargetScope/TargetCounter's own "set once by the UI layer, replayed by
        // LevelEditor" role. Concrete contents are always either ObjectId[] or KeyId[] (see
        // EditorExtensions' ApplySelectionSnapshot) - this layer never inspects them. Most
        // operations never touch these; they simply stay null (a no-op to apply).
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

        // THE NAME SAYS WHAT KIND OF EDIT IT WAS, THIS SAYS WHICH ONE. Called ONCE, right after the
        // first Redo (LevelEditor.Execute), and the result is copied onto the OperationNode - an
        // operation is pooled and Reset the moment it is evicted, so a row reading it on demand
        // would be labelled by an instance rented out to something else entirely, exactly as
        // OperationNameKey already is.
        //
        // AFTER Redo rather than before, because half of what is worth saying does not exist yet:
        // a creation has no object and no id until it has run. A delete is the mirror case and
        // degrades on purpose - OperationDetails.Object answers the bare id once the object is
        // gone, which is still the one number that identifies it.
        //
        // Null means "nothing worth adding", which is the default and is what every operation
        // whose name already says everything keeps.

        /// <summary> Ids, tracks, frames and values behind this edit, in numbers rather than in a
        /// sentence - see <see cref="OperationDetails"/>. Null when the name says it all. </summary>
        public virtual string Describe(Level level) => null;

        // A NODE BUDGET IS NOT A MEMORY BUDGET, and this is the number that closes the gap.
        // OperationGraph.Capacity counts NODES, so one "select everything and delete" on a level of
        // fifty thousand objects is a single node holding fifty thousand cloned RectObjects - the
        // history then costs gigabytes while reporting one five-hundredth of its budget. Reported in
        // OBJECTS rather than bytes because an object's real size is not knowable here (it depends
        // on its keyframe lists, and walking them per Add would cost more than the budget saves) and
        // because objects are what an operation actually caches.
        //
        // EXCLUSIVE OWNERSHIP ONLY. Count what this instance would keep alive if the graph dropped
        // it, never something the level or a clipboard owns as well - an over-count evicts a branch
        // the author could still have reached and buys no memory back, which is worse than the leak
        // it would be guarding against. That is why the paste reports what it MINTED and not the
        // clipboard set it was handed.
        //
        // Read on every Add, so it must stay O(1) - a stored Count, never a walk.

        /// <summary> How many level objects this operation holds outside the level, for its own
        /// undo. Zero for everything that caches only ids and values. </summary>
        public virtual int RetainedObjects => 0;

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