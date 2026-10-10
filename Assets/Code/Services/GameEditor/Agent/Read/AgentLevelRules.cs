using System.Collections.Generic;
using BH.Core.Models;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Generators;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.Shared.Agent;
using Newtonsoft.Json;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> The decisions of <c>level.open</c> and <c>level.create</c> that need no editor: which refusal
    /// comes first, which level an id names, and what an empty level is built from. </summary>
    public static class AgentLevelRules
    {
        public const int DefaultFramerate = 60;
        public const int DefaultDurationFrames = 600;

        // Permanent refusals first (the level browser's own order), then the ones saving can clear.

        /// <summary> Why this level may not be opened for the AI, or null. Decided before the load, because a
        /// load disposes the open level first. </summary>
        public static AgentException OpenRefusal(in LevelMetaInfo info, bool writable, bool dirty,
            bool protectedWithoutPassphrase)
        {
            if (info.NewerThanThisBuild)
                return new AgentException(AgentErrorCode.NewerGeneration,
                    "This level was written by a newer build of the game and cannot be opened here.");

            if (!writable)
                return new AgentException(AgentErrorCode.Forbidden,
                    "This level is read-only (shipped or from the Workshop). The author can copy it into their " +
                    "own levels from the level browser; then open the copy.");

            if (dirty)
                return new AgentException(AgentErrorCode.UnsavedChanges,
                    "The open level has unsaved changes and opening replaces it. Call level_save first.");

            if (protectedWithoutPassphrase)
                return new AgentException(AgentErrorCode.Protected,
                    "This level is protected by a passphrase the AI cannot give. The author can open it in the " +
                    "level browser and enter it; then this call works.");

            return null;
        }

        /// <summary> The level an id names: its guid as <c>level.list</c> prints it, in any guid spelling.
        /// </summary>
        public static bool TryFind(IReadOnlyList<LevelMetaInfo> levels, string id, out LevelMetaInfo found)
        {
            found = default;
            if (!System.Guid.TryParse(id, out var guid)) return false;

            foreach (var info in levels)
            {
                if (info.Meta == null || info.Meta.LevelId.value != guid) continue;
                found = info;
                return true;
            }

            return false;
        }

        /// <summary> <see cref="Build"/> for a request given as JSON text. </summary>
        public static GeneratedLevel BuildJson(string requestJson)
            => Build(JsonConvert.DeserializeObject<LevelCreateRequest>(requestJson));

        /// <summary> An empty level from <see cref="EmptyLevelGenerator"/> itself, whatever the Create tab has
        /// selected. </summary>
        /// <exception cref="AgentException"> A value is outside what a level can have. </exception>
        public static GeneratedLevel Build(LevelCreateRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Name))
                throw new AgentException(AgentErrorCode.InvalidParams, "name is required.");

            var framerate = request.Framerate ?? DefaultFramerate;
            if (framerate < FrameRules.MinFramerate || framerate > FrameRules.MaxFramerate)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"framerate {framerate} is outside {FrameRules.MinFramerate}-{FrameRules.MaxFramerate}.");

            var frames = DefaultDurationFrames;
            if (request.Duration != null
                && !TimeAddress.TryParseDuration(request.Duration, framerate, out frames, out var error))
                throw new AgentException(AgentErrorCode.InvalidParams, $"duration: {error}");

            if (frames < FrameRules.MinFrameDuration || frames > FrameRules.MaxFrameDuration)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    $"duration of {frames} frames is outside {FrameRules.MinFrameDuration}-" +
                    $"{FrameRules.MaxFrameDuration}.");

            var parameters = new EmptyLevelGenerator.Parameters
            {
                LevelName = new StringValue(request.Name.Trim()),
                LevelDescription = new StringValue(request.Description ?? string.Empty),
                Framerate = framerate,
                FrameDuration = frames,
                PinScreenAspect = true,
            };

            return new EmptyLevelGenerator().Create(parameters);
        }
    }
}
