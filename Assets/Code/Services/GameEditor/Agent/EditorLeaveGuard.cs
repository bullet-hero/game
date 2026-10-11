using System;
using BH.SDK.Agent;
using BH.Services.GameEditor.Services;
using BH.Services.Root.Services;
using BH.Services.Shared.Agent;
using VContainer.Unity;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> Refuses an MCP navigation away from the editor while the author drags or scrubs, or while
    /// the open level has unsaved changes. </summary>
    public sealed class EditorLeaveGuard : IStartable, IDisposable
    {
        private readonly AppNavigationService _navigation;
        private readonly UserActivityMonitor _activity;
        private readonly LevelDirtyService _dirty;
        private IDisposable _guard;

        public EditorLeaveGuard(AppNavigationService navigation, UserActivityMonitor activity,
            LevelDirtyService dirty)
        {
            _navigation = navigation;
            _activity = activity;
            _dirty = dirty;
        }

        public void Start() => _guard = _navigation.AddLeaveGuard(Check);

        public void Dispose()
        {
            _guard?.Dispose();
            _guard = null;
        }

        private void Check()
        {
            if (_activity.IsWriteBlocked)
                throw new AgentException(AgentErrorCode.UserBusy,
                    "The author is dragging or scrubbing; retry in a moment.");

            if (_dirty.IsDirty)
                throw new AgentException(AgentErrorCode.UnsavedChanges,
                    "The open level has unsaved changes: save it with level_save, or ask the author.");
        }
    }
}
