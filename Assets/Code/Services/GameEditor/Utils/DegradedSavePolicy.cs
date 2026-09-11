namespace BH.Services.GameEditor.Utils
{
    // DEGRADE PLUS SAVE DESTROYS THE ORIGINAL. A level read with substitutions lost whatever this
    // build did not understand, and an ordinary save then writes back what is left - turning "a file
    // this build reads badly" into "a file nobody can read fully again". The answer is Minecraft's:
    // back the file up, then let the save through. Saving is never blocked, because a format that
    // opens but cannot be saved is a read-only viewer.
    //
    // ONCE PER OPENED LEVEL, NOT ONCE PER SAVE, and that is the whole of what this type decides. The
    // backup preserves the file as it was on disk BEFORE this session wrote over it; by the second
    // save there is nothing left to preserve, and a backup per save would push the real one out of
    // the rotation by count.
    //
    // Extracted from EditorService for the reason ClipboardDomainPolicy was: that service takes the
    // whole editor graph and cannot be constructed in EditMode, and this rule is small enough that
    // "it is obviously right" is exactly how it would get broken.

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
