using System;
using BH.Core;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;

namespace BH.GameEditor.Base
{
    public abstract class LevelEditorOperation : IDisposable
    {
        public LevelStateBuilder StateBuilder { get; internal set; }
        public PrefabMaterializer PrefabMaterializer { get; internal set; }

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

        internal void Construct(LevelStateBuilder builder, PrefabMaterializer prefabMaterializer)
        {
            StateBuilder = builder;
            PrefabMaterializer = prefabMaterializer;
        }

        public virtual bool AffectLevelData => true; // TODO implement it like it should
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