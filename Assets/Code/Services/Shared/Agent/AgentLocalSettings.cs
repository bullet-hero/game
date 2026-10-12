using BH.Services.Shared.Storage;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace BH.Services.Shared.Agent
{
    /// <summary> Where the playhead goes after the AI took it for a capture. </summary>
    public enum PlayheadAfterCapture
    {
        /// <summary> Back to where the author left it. </summary>
        Return,

        /// <summary> Stays where the capture was taken. </summary>
        FollowAi,
    }

    // Machine-local, so it lives in local.json and takes no model generation.

    /// <summary> The <c>mcp</c> section of <c>local.json</c>: how the bridge listens and behaves. </summary>
    public sealed class AgentLocalSettings
    {
        /// <summary> The section name inside <c>local.json</c>. </summary>
        public const string Section = "mcp";

        /// <summary> The bridge listens at all. </summary>
        [JsonProperty("Enabled")]
        public bool Enabled { get; set; }

        /// <summary> A fixed loopback port; 0 picks a free one on every start. </summary>
        [JsonProperty("Port")]
        public int Port { get; set; }

        /// <summary> What happens to the playhead after a capture. </summary>
        [JsonProperty("PlayheadAfterCapture")]
        [JsonConverter(typeof(StringEnumConverter))]
        public PlayheadAfterCapture PlayheadAfterCapture { get; set; } = PlayheadAfterCapture.FollowAi;

        /// <summary> Select and ping what an AI batch created or changed. </summary>
        [JsonProperty("RevealAiEdits")]
        public bool RevealAiEdits { get; set; } = true;

        /// <summary> The longest delay between two operations, in seconds. </summary>
        public const float MaxOperationDelay = 5f;

        /// <summary> Seconds between two AI operations, so the author can follow them; 0 applies each at
        /// once. The transport and the playhead are never delayed (<see cref="AgentPacing"/>). </summary>
        [JsonProperty("OperationDelay")]
        public float OperationDelay { get; set; } = 0.1f;

        /// <summary> The largest side of any image the AI is given, in pixels. </summary>
        [JsonProperty("MaxImageSide")]
        public int MaxImageSide { get; set; } = 768;

        /// <summary> The stored section, or the defaults when there is none. </summary>
        public static AgentLocalSettings Read(LocalSettingsService store) => store.Get(Section, new AgentLocalSettings());

        /// <summary> A copy, so a caller cannot change the bridge's own state by reference. </summary>
        public AgentLocalSettings Clone() => (AgentLocalSettings)MemberwiseClone();
    }
}
