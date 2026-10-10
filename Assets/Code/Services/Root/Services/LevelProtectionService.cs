using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.Services.Root.Services
{
    // The passphrase cache: never touches a disk, never serialized, never logged, and held as char[] so
    // it can be ZEROED (a string typed into a TextField still exists outside this class - half the job).
    // Its lifetime is the SESSION, not a level: it must survive menu <-> editor swaps.

    /// <summary> Passphrases this session has been told, in RAM only. </summary>
    public class LevelProtectionService : IDisposable
    {
        private readonly Dictionary<LevelId, char[]> _byLevel = new();

        /// <summary> The passphrase for this level, or null when none has been given. </summary>
        public char[] Get(LevelId levelId) =>
            _byLevel.TryGetValue(levelId, out var passphrase) ? passphrase : null;

        /// <summary> Whether this session already knows how to open this level. </summary>
        public bool Has(LevelId levelId) => Get(levelId) != null;

        // A COPY IS TAKEN, never the caller's array: whoever typed it is free to clear their own
        // buffer immediately afterwards, which is exactly what they should do.

        /// <summary> Remembers a passphrase for this level. An empty one forgets instead, so
        /// "the author cleared the field" cannot be stored as a passphrase of length zero. </summary>
        public void Set(LevelId levelId, char[] passphrase)
        {
            Forget(levelId);
            if (passphrase == null || passphrase.Length == 0) return;

            var copy = new char[passphrase.Length];
            Array.Copy(passphrase, copy, passphrase.Length);
            _byLevel[levelId] = copy;
        }

        /// <summary> Remembers a passphrase typed into a text field. </summary>
        public void Set(LevelId levelId, string passphrase) =>
            Set(levelId, string.IsNullOrEmpty(passphrase) ? null : passphrase.ToCharArray());

        /// <summary> Forgets one level's passphrase, wiping what it held. </summary>
        public void Forget(LevelId levelId)
        {
            if (!_byLevel.TryGetValue(levelId, out var passphrase)) return;

            Array.Clear(passphrase, 0, passphrase.Length);
            _byLevel.Remove(levelId);
        }

        /// <summary> Forgets everything, wiping every buffer. </summary>
        public void Clear()
        {
            foreach (var passphrase in _byLevel.Values)
                Array.Clear(passphrase, 0, passphrase.Length);

            _byLevel.Clear();
        }

        public void Dispose() => Clear();
    }
}
