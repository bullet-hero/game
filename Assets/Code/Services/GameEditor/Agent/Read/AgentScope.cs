using BH.SDK.Agent.Messages;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> The <c>scope</c> every result states: where its object ids live. </summary>
    public static class AgentScope
    {
        public const string Level = "level";

        public static string Of(GameData gameData)
            => gameData.ActivePrefabId.HasValue ? "prefab:" + gameData.ActivePrefabId.Value.value : Level;

        /// <summary> Fills in the revision, session and scope every result carries. </summary>
        public static T Stamp<T>(GameData gameData, EditorAgentSession session, T result) where T : AgentResultBase
        {
            result.Revision = session.Revision;
            result.SessionId = session.SessionId;
            result.Scope = Of(gameData);
            return result;
        }
    }
}
