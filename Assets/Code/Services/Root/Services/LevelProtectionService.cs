using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.Services.Root.Services
{
    // THE PASSPHRASE CACHE, AND IT NEVER TOUCHES A DISK. A protected level asks for its passphrase
    // on every open and holds it for the session, which is the whole reason this exists: without it
    // the editor's autosave would have to ask again every few minutes, and playing a level would ask
    // once for the menu and once more for the editor.
    //
    // WHAT IS NOT HERE IS THE POINT:
    //  - nothing serializes it, so it is in no settings file and no save;
    //  - nothing logs it, so it is in no bug report and no console;
    //  - it is char[] rather than string, so it can be ZEROED - a string is immutable and lives
    //    wherever the GC last left it until something else overwrites that memory.
    //
    // That last one is a real limit rather than a guarantee: a passphrase typed into a UI Toolkit
    // TextField already exists as a string this class never sees. Zeroing what it holds is the half
    // it can actually do, and doing the possible half is not made pointless by the impossible one.
    //
    // Its lifetime is the SESSION, not a level: cleared when the app quits and when the scope goes
    // away, never on a level change - moving between the menu and the editor is exactly the case it
    // exists for.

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
