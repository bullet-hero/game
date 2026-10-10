using BH.GameEditor;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Progress;

namespace BH.Services.GameEditor.Agent
{
    // The order is the contract: a client told "locked" does not also hear about a stale revision.

    /// <summary> The checks every write handler outside <c>edit.batch</c> makes before it touches the level.
    /// </summary>
    public static class AgentWriteGuards
    {
        /// <summary> <c>no_level</c>, <c>locked</c>, <c>user_busy</c>, <c>stale</c>, in that order. </summary>
        public static void Check(GameData gameData, LevelEditor editor, IAgentWriteGate gate,
            EditorAgentSession session, int expectedRevision)
        {
            if (!gameData.ValidLevel || gameData.MetaInfo.Meta == null)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            if (editor.IsLocked)
                throw new AgentException(AgentErrorCode.Locked, "The editor is read-only right now.");

            if (gate.IsWriteBlocked)
                throw new AgentException(AgentErrorCode.UserBusy,
                    "The author is dragging or scrubbing; retry in a moment.");

            CheckRevision(session, expectedRevision);
        }

        /// <summary> <c>stale</c> when the level moved since the caller's read. </summary>
        public static void CheckRevision(EditorAgentSession session, int expectedRevision)
        {
            if (expectedRevision == session.Revision) return;

            throw new AgentException(AgentErrorCode.Stale,
                $"The level is at revision {session.Revision}, not {expectedRevision}. " +
                AgentHintTexts.Of(AgentHintKey.StaleRead),
                new AgentErrorData { Revision = session.Revision });
        }

        /// <summary> <c>prefab_mode</c> for a write that belongs to the level as a whole. </summary>
        public static void RefuseInPrefabMode(GameData gameData)
        {
            if (gameData.ActivePrefabId == null) return;

            throw new AgentException(AgentErrorCode.PrefabMode,
                "This edits the level, not a template; call prefab_mode_exit first. " +
                AgentHintTexts.Of(AgentHintKey.PrefabMode));
        }

        /// <summary> <c>busy</c> while a save or an export holds the editor. </summary>
        public static void RefuseWhenBusy(BusyGateService busy)
        {
            if (!busy.IsBusy) return;

            throw new AgentException(AgentErrorCode.Busy, "A save or an export is running; retry in a moment.");
        }
    }
}
