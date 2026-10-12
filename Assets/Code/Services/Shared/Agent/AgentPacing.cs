using System;
using System.Collections.Generic;
using BH.SDK.Agent;

namespace BH.Services.Shared.Agent
{
    // Only what the author SEES change is paced: a read changes nothing, and the transport and the playhead
    // (play, pause, seek, a capture, music.play) must answer at once or a capture lands on the wrong frame.

    /// <summary> Which bridge calls wait <see cref="AgentLocalSettings.OperationDelay"/> after the previous
    /// such call, and for how long, so the author can follow the AI's edits one by one. </summary>
    public static class AgentPacing
    {
        private static readonly HashSet<string> Paced = new(StringComparer.Ordinal)
        {
            AgentProtocol.Methods.AppNavigate,
            AgentProtocol.Methods.LevelOpen,
            AgentProtocol.Methods.LevelCreate,
            AgentProtocol.Methods.LevelSave,
            AgentProtocol.Methods.EditBatch,
            AgentProtocol.Methods.PrefabModeEnter,
            AgentProtocol.Methods.PrefabModeExit,
            AgentProtocol.Methods.GeneratorRun,
            AgentProtocol.Methods.ResourceImport,
            AgentProtocol.Methods.RawSet,
            AgentProtocol.Methods.CommandRun,
            AgentProtocol.Methods.ValidateFix,
            AgentProtocol.Methods.HistoryUndo,
            AgentProtocol.Methods.HistoryRedo,
            AgentProtocol.Methods.SelectionSet,
            AgentProtocol.Methods.BeatgridApply,
            AgentProtocol.Methods.ContextWrite,
        };

        /// <summary> True for a call that changes what the author sees, the transport and playhead aside.
        /// </summary>
        public static bool IsPaced(string method) => method != null && Paced.Contains(method);

        /// <summary> Seconds still to wait at <paramref name="now"/> when the previous paced call ended at
        /// <paramref name="lastEnd"/>; zero for no delay or no previous call (a negative end). A delay past
        /// <see cref="AgentLocalSettings.MaxOperationDelay"/> waits that long. </summary>
        public static double Remaining(double delay, double lastEnd, double now)
        {
            // Written as "not above zero" so a NaN from a hand-edited local.json waits nothing.
            if (!(delay > 0) || lastEnd < 0) return 0;
            return Math.Max(0, lastEnd + Math.Min(delay, AgentLocalSettings.MaxOperationDelay) - now);
        }
    }
}
