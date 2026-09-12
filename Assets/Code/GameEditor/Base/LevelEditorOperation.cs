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