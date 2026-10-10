using BH.SDK.Agent;
using BH.Services.Shared.Agent;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> Reads a request's params; a malformed one is <c>invalid_params</c>, never an exception that
    /// escapes as <c>internal</c>. </summary>
    public static class AgentRequest
    {
        /// <summary> The params as <typeparamref name="T"/>; absent params are a default request. </summary>
        public static T Read<T>(JToken parameters) where T : new()
        {
            try
            {
                return parameters == null || parameters.Type == JTokenType.Null ? new T() : parameters.ToObject<T>();
            }
            catch (JsonException exception)
            {
                throw new AgentException(AgentErrorCode.InvalidParams, $"{typeof(T).Name}: {exception.Message}");
            }
        }
    }
}
