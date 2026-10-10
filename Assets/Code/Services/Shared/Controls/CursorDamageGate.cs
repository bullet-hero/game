using BH.SDK.Models.Enums.Controls.Modes;

namespace BH.Services.Shared.Controls
{
    // The cursor answers all three damage stages (AvatarController): a held cursor is left alone, a released
    // one hidden and returned UNDER the avatar, and a grab ends the suppression. Pointer devices only. Split
    // from ControlService because it is decidable from four bools. CONTROLS_HISTORY.md section 15

    /// <summary>
    /// Decides whether the in-world cursor is suppressed while the avatar is taking damage.
    /// </summary>
    public struct CursorDamageGate
    {
        private bool _inDamage;
        private bool _hidden;

        /// <summary>Whether the cursor is currently suppressed by a damage window.</summary>
        public bool Hidden => _hidden;

        /// <summary>Drops every bit of window state. Paired with a control session reset.</summary>
        public void Reset()
        {
            _inDamage = false;
            _hidden = false;
        }

        /// <summary>
        /// One frame of the leading device. <paramref name="isPointer"/> is whether that device points
        /// AT the screen, and <paramref name="hasPayload"/> whether it is mid-gesture this frame.
        /// </summary>
        public CursorDamageStage Step(bool inDamage, ControlMode mode, bool isPointer, bool hasPayload)
        {
            var ended = _inDamage && !inDamage;
            var started = inDamage && !_inDamage;
            _inDamage = inDamage;

            var hasCursorMode = mode != ControlMode.Direction;

            // Stage 1, and the only place the decision is MADE - every branch below merely carries it.
            if (started) _hidden = hasCursorMode && isPointer && !hasPayload;

            if (!_hidden) return CursorDamageStage.Pass;

            // A device with no cursor cannot keep one hidden, so a mode switch or a lead change to a
            // Direction device mid-window ends the suppression instead of outliving what caused it.
            if (!hasCursorMode)
            {
                _hidden = false;
                return CursorDamageStage.Pass;
            }

            // Stage 2 - checked before stage 3 on purpose: a player already steering on the frame the
            // window closes wants their own gesture honoured, not the avatar's position forced on them.
            if (hasPayload)
            {
                _hidden = false;
                return CursorDamageStage.Pass;
            }

            // Stage 3.
            if (ended)
            {
                _hidden = false;
                return CursorDamageStage.Restore;
            }

            return CursorDamageStage.Hidden;
        }
    }
}
