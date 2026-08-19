using BH.SDK.Models.Enums.Controls.Modes;

namespace BH.Services.Shared.Controls
{
    // Taking damage is three stages (see AvatarController's own header), and the cursor has to answer
    // all three, because the one thing the player cannot do during the middle one is steer: the avatar
    // is being shoved away and ignores every input until the window closes. A cursor left drawn there
    // is a target the avatar is visibly refusing to chase.
    //
    //   1. the hit          - a cursor the player is HOLDING is left alone (they are still pointing at
    //                         where they want to be, and will get there once control returns); one they
    //                         are not holding is hidden, since it is only sitting wherever it was left.
    //   2. the knockback    - grabbing the cursor at any point ends the suppression immediately: an
    //                         explicit gesture always outranks a state this type inferred.
    //   3. control returns  - a cursor hidden by stage 1 comes back under the avatar, wherever the
    //                         knockback carried it, rather than back where the hit found it.
    //
    // Only POINTER devices take part. A mouse and a finger have a real "let go" state, so the question
    // "is the player holding the cursor" has an answer; a stick and a tilt report a position every frame
    // forever, and there is no letting go of one - on those the stick IS the cursor, so hiding it would
    // mean lying about where the avatar is being steered rather than tidying an abandoned target away.
    //
    // Split out of ControlService rather than living in it because everything here is decidable from
    // four bools, while the service itself needs a camera, a panel and a loaded level to exist at all -
    // this is the half that can be tested (Services.Shared.Tests/CursorDamageGateTests).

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
