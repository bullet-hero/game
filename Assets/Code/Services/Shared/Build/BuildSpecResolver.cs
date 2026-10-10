namespace BH.Services.Shared.Build
{
    // The only place the Editor's answer and the player's answer meet; resolves and never WRITES the scene.
    // A STATIC DELEGATE, not a container service: RootScope needs the spec before the container exists, and
    // `Services.Editor` may reference this assembly but never the reverse. Why: BUILD_SPECIFICATIONS.md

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
