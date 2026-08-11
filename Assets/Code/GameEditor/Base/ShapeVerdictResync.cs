using BH.Core;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // The Auto shader verdict (ShapeInstances.Shaders) is resolved from authored data and then
    // CACHED, because the pool an object renders from is fixed for its whole lifetime and cannot be
    // chosen per frame. Everything a level loads with is therefore correct for free - and every
    // later edit is not, until something says so. That is what this is.
    //
    // Its failure mode is the reason it is a shared helper rather than a line copied into each
    // operation: an edit that should have called this and didn't produces no error, no log and no
    // exception. The object simply keeps rendering down the path it was loaded on, so an authored
    // fade stays solid until the level is reloaded - which is precisely the "Auto never changes how
    // a level looks" contract, broken silently. Any new operation touching a ShapeObject's Colors,
    // UVs, TextureResourceId or ShaderType belongs on this list.
    //
    // Nothing is remembered between calls and there is no Revert: the verdict is a pure function of
    // the model, so Undo restores the model and resyncs again, exactly like Redo does. Same shape as
    // SpanStateResync next door, and for the same reason.
    //
    // Callers pass level.Game, never a Prefab template, and the operation bases gate on that before
    // calling in. ObjectId numbering is scope-relative - every IObjectScope mints from 1 - so a
    // template-inner id can collide with an unrelated level object's id, and a resync run against
    // the template would then overwrite that object's verdict from an entirely different object's
    // data. A template edit reaches the canvas through PrefabMaterializer.Resync, which re-adds
    // every materialized copy via StateBuilder.AddObject and resolves the verdict there.

    /// <summary> Brings ShapeInstances.Shaders back in line after an edit that can change it. </summary>
    public static class ShapeVerdictResync
    {
        /// <summary> Recomputes one object's verdict. Ignores anything that is not a ShapeObject,
        /// so a caller shared between object types does not have to type-test first. </summary>
        public static void Resync(IObjectScope scope, ObjectId objectId, ref LevelState levelState)
        {
            if (scope?.Objects == null) return;
            if (!levelState.Initialized) return;
            if (!scope.Objects.TryGetValue(objectId, out var obj)) return;
            if (obj is not ShapeObject shapeObject) return;

            levelState.ShapeInstances.ResolveShader(shapeObject, levelState.Themes.Matrices);
        }

        // For the edits no per-object hook can see. A ThemeRef colour is decided against EVERY
        // reachable theme, so editing one theme can flip objects the author never selected, and a
        // texture resource changing can do the same through its opacity. Both are rare enough that
        // walking the scope costs nothing next to how badly a missed flip reads.

        /// <summary> Recomputes every shape's verdict in the scope. </summary>
        public static void ResyncAll(IObjectScope scope, ref LevelState levelState)
        {
            if (scope?.Objects == null) return;
            if (!levelState.Initialized) return;

            foreach (var obj in scope.Objects.Values)
            {
                if (obj is not ShapeObject shapeObject) continue;
                levelState.ShapeInstances.ResolveShader(shapeObject, levelState.Themes.Matrices);
            }
        }
    }
}
