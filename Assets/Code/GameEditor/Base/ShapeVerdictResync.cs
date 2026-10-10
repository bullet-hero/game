using BH.Core;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // The Auto shader verdict is resolved once and CACHED (an object's pool is fixed for life), so an edit
    // that can flip it must call this; forgetting is silent. Callers pass level.Game, never a template. No
    // Revert: Undo restores the model and resyncs, as in SpanStateResync.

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

        // For edits no per-object hook sees: a ThemeRef colour is judged against EVERY theme and a texture's
        // opacity can flip objects the author never selected. Rare enough to walk the whole scope.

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
