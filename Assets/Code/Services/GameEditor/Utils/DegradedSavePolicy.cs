namespace BH.Services.GameEditor.Utils
{
    // Degrade plus save destroys the original, so a degraded level is backed up ONCE PER OPENED LEVEL, not
    // per save (by the second save nothing is left to preserve). Saving is never blocked. Out of
    // EditorService, which cannot be built in EditMode.

    /// <summary> Whether the open level still owes a backup before it is written over. </summary>
    public sealed class DegradedSavePolicy
    {
        private bool _owed;

        /// <summary> Whether the open level lost something on the way in. </summary>
        public bool OpenedDegraded { get; private set; }

        /// <summary> Whether a backup is still owed - true only between a degraded open and the first save. </summary>
        public bool BackupOwed => _owed;

        /// <summary> Records what a load found. A clean load clears the mark, which is what stops one
        /// level's degradation following the next level opened after it. </summary>
        public void OnLevelOpened(bool degraded)
        {
            OpenedDegraded = degraded;
            _owed = degraded;
        }

        /// <summary> A level created by this build lost nothing, by construction. </summary>
        public void OnLevelCreated() => OnLevelOpened(false);

        /// <summary> True exactly once after a degraded open: the caller takes the backup and nobody
        /// takes another. It stays "opened degraded" afterwards - that is a fact about the session,
        /// while the debt is a fact about the next write. </summary>
        public bool TryTakeBackupDebt()
        {
            if (!_owed) return false;
            _owed = false;
            return true;
        }
    }
}
