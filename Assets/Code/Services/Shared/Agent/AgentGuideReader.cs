using System.Threading;
using BH.Core.Utils;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Agent
{
    // Read the way every StreamingAssets file is (UnityWebRequest), so the same code compiles and reads on a
    // platform whose StreamingAssets sit inside the package. The pages are rendered by Services.Editor.

    /// <summary> One topic of the AI's guide, rendered from the public docs into StreamingAssets
    /// (<see cref="AgentGuideManifest"/>): the same pages on every screen, the editor's or not. </summary>
    public static class AgentGuideReader
    {
        private const int ReadTimeoutSeconds = 5;

        /// <summary> The topic's page; the index when <paramref name="topic"/> is empty. </summary>
        public static async UniTask<GuideGetResult> Read(string topic, CancellationToken token)
        {
            topic = string.IsNullOrWhiteSpace(topic) ? AgentGuideManifest.Index : topic.Trim();

            if (!AgentGuideManifest.TryGet(topic, out _))
                throw new AgentException(AgentErrorCode.NotFound,
                    $"There is no guide topic \"{topic}\". Topics: {AgentGuideManifest.Names()}.");

            var path = PathUtils.GetPath(BasePathType.StreamingAssets, AgentGuideManifest.FilePath(topic));
            var text = await WebRequestUtils.LoadText(path, ReadTimeoutSeconds, token, logFailures: false);
            if (text == null)
                throw new AgentException(AgentErrorCode.NotFound,
                    $"The guide is not rendered here: {path} is missing. Ask the author to run " +
                    "Tools/MCP/Render Guide in the Unity Editor; a player build renders it by itself.",
                    new AgentErrorData { Reason = "guide not rendered" });

            return new GuideGetResult { Topic = topic, Content = text };
        }
    }
}
