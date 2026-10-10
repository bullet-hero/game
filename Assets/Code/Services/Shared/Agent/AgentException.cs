using System;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;

namespace BH.Services.Shared.Agent
{
    /// <summary> A refusal, sent as a JSON-RPC error with an <see cref="AgentErrorCode"/>. </summary>
    public sealed class AgentException : Exception
    {
        /// <summary> One of <see cref="AgentErrorCode"/>. </summary>
        public string Code { get; }

        /// <summary> Extra members of the error's data (revision, index, reason), or null. </summary>
        public AgentErrorData ErrorData { get; }

        public AgentException(string code, string message, AgentErrorData data = null) : base(message)
        {
            Code = code;
            ErrorData = data;
        }

        /// <summary> The wire error for this refusal. </summary>
        public AgentRpcError ToRpcError()
        {
            var data = ErrorData ?? new AgentErrorData();
            data.Code = Code;

            return new AgentRpcError
            {
                Code = Code == AgentErrorCode.InvalidParams
                    ? AgentProtocol.JsonRpcCode.InvalidParams
                    : AgentProtocol.JsonRpcCode.Application,
                Message = Message,
                Data = data,
            };
        }
    }
}
