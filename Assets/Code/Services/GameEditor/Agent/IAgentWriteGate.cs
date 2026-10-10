namespace BH.Services.GameEditor.Agent
{
    /// <summary> Whether an AI write may land right now. The runner asks this instead of the whole
    /// monitor, so
    /// a test needs no gizmos and no timelines. </summary>
    public interface IAgentWriteGate
    {
        /// <summary> True while the author's own gesture would be torn by a write. </summary>
        bool IsWriteBlocked { get; }
    }
}
