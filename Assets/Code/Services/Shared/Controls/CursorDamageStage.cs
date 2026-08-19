namespace BH.Services.Shared.Controls
{
    /// <summary>
    /// What <see cref="CursorDamageGate"/> says the cursor should do this frame.
    /// </summary>
    public enum CursorDamageStage
    {
        /// <summary>Nothing to do - resolve the cursor the ordinary way.</summary>
        Pass = 0,

        /// <summary>The cursor is suppressed: not drawn, not steered with.</summary>
        Hidden = 1,

        /// <summary>Stage 3 - the cursor comes back this frame, under the avatar.</summary>
        Restore = 2,
    }
}
