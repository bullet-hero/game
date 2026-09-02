namespace BH.Services.Shared.Build
{
    // WHICH spec this run uses, and the only place the Editor's answer and the player's answer meet.
    //
    // In a PLAYER there is one answer and it is the serialized field: `BuildSpecSceneProcessor`
    // rewrote it on the temporary scene copy from the build's own symbols, so by the time anything
    // runs it is already correct. The whole editor branch below compiles to nothing there.
    //
    // In the EDITOR that field is whatever an author last saved into the scene, which is a different
    // question from "what am I building for" and drifts from it silently - the scene shipped
    // `Spec_ANDROID_FREE` while every desktop session ran as Windows/Independent, so Play mode showed
    // the wrong store's links and `BuildSpecService` logged a mismatch nobody could act on. So the
    // Editor RESOLVES instead, from the active build target and the active Build Profile's symbols.
    //
    // A STATIC DELEGATE rather than a service, because the resolution lives in `Services.Editor` and
    // the direction of that reference is fixed: an Editor-only assembly may reference this one, and
    // this one may never reference it. The delegate is what lets the answer travel the legal way.
    // It is deliberately NOT a registration in the container - `RootScope` needs the spec while it is
    // still building the container, before anything could be resolved out of it.
    //
    // It resolves and never WRITES: the scene on disk is not touched, which is the same invariant
    // `BuildSpecSceneProcessor` keeps at build time and the reason the manual
    // `Tools/Build/Assign Active Build Spec` command it replaced is gone.

    /// <summary> The <see cref="BuildSpec"/> this run must use. </summary>
    public static class BuildSpecResolver
    {
#if UNITY_EDITOR
        /// <summary> Installed by <c>Services.Editor</c> on every domain load. Null only for as long
        /// as that load has not happened, and never in a player. </summary>
        public static System.Func<BuildSpec> EditorResolver;
#endif

        // The assigned spec is a PARAMETER rather than something this reaches for, because the only
        // thing that knows it is the scope holding the serialized field, and reaching for it from
        // here would mean naming `Services.Root` from `Services.Shared` - backwards.

        /// <summary> The spec to use: in a player, the one the build assigned; in the Editor, the one
        /// the active build target selects, falling back to <paramref name="assigned"/> when it
        /// selects none. </summary>
        public static BuildSpec Resolve(BuildSpec assigned)
        {
#if UNITY_EDITOR
            var resolver = EditorResolver;
            if (resolver != null)
            {
                // Unity's own null check, not a reference one: a spec asset deleted since the
                // resolver last ran reads as null here and must fall through to the field.
                var resolved = resolver();
                if (resolved != null) return resolved;
            }
#endif
            return assigned;
        }
    }
}
