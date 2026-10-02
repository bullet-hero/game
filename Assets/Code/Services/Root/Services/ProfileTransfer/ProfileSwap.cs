using System;
using System.Collections.Generic;
using System.IO;

namespace BH.Services.Root.Services.ProfileTransfer
{
    /// <summary> One path a profile import replaces: what is live there now moves aside, and
    /// <see cref="Replacement"/> (a file or a folder) takes its place. A null replacement only
    /// removes; a live path that does not exist yet is only placed. </summary>
    public readonly struct ProfileMove
    {
        public ProfileMove(string live, string replacement)
        {
            Live = live;
            Replacement = replacement;
        }

        /// <summary> The path in the profile, a file or a folder. </summary>
        public string Live { get; }

        /// <summary> What takes its place, from the import's staging folder. </summary>
        public string Replacement { get; }
    }

    // THE ONLY PLACE A PROFILE IMPORT TOUCHES THE PLAYER'S FILES, and it does so by RENAMES alone.
    // Everything before it - unpacking, validating, merging, the backup - happens in
    // profile-backups/staging/, on the same volume as the live data, so each step here is a
    // Directory.Move or a File.Move: either it happened or it did not, and nothing is ever half-copied.
    // temporaryCachePath would have been the obvious place for staging and is wrong for exactly this
    // reason - on a desktop it is another drive, where a move silently becomes a copy.
    //
    // A JOURNAL LINE IS WRITTEN BEFORE EACH STEP, so a process that dies in the middle leaves a record
    // of how far it got. An exception rolls back in reverse on the spot; a process that never got to
    // catch it is rolled back by RecoverIfInterrupted at the next boot, BEFORE settings.json is read -
    // that file can be one of the paths in flight. A journal that reached its commit line is not rolled
    // back but finished: the new profile is complete, only the stash is left to delete.
    //
    // Plain text, not a model: it lives for seconds, is read by nothing but this class, and has no
    // reason to carry a generation.

    /// <summary> Replaces profile paths by rename, journalled, rolled back on failure. </summary>
    public static class ProfileSwap
    {
        private const string JournalFileName = "journal.txt";
        private const string StashDirectoryName = "old";

        private const string MovedAside = "M";
        private const string Placed = "P";
        private const string Committed = "C";
        private const char Separator = '|';

        /// <summary> Applies every move, or none of them. Throws after rolling back. </summary>
        public static void Apply(IReadOnlyList<ProfileMove> moves, string stagingDirectory)
        {
            if (moves == null) throw new ArgumentNullException(nameof(moves));
            if (string.IsNullOrEmpty(stagingDirectory)) throw new ArgumentNullException(nameof(stagingDirectory));

            var journal = Path.Combine(stagingDirectory, JournalFileName);
            var stash = Path.Combine(stagingDirectory, StashDirectoryName);
            Directory.CreateDirectory(stash);
            File.WriteAllText(journal, string.Empty);

            var done = new List<string>();

            try
            {
                for (var i = 0; i < moves.Count; i++)
                {
                    var move = moves[i];

                    if (Exists(move.Live))
                    {
                        var aside = Path.Combine(stash, i.ToString());
                        Record(journal, done, MovedAside + Separator + move.Live + Separator + aside);
                        MovePath(move.Live, aside);
                    }

                    if (move.Replacement == null || !Exists(move.Replacement)) continue;

                    Record(journal, done, Placed + Separator + move.Live);
                    var parent = Path.GetDirectoryName(move.Live);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    MovePath(move.Replacement, move.Live);
                }

                File.AppendAllText(journal, Committed + Environment.NewLine);
            }
            catch
            {
                Rollback(done);
                TryDelete(journal);
                TryDelete(stash);
                throw;
            }

            TryDelete(stash);
            TryDelete(journal);
        }

        /// <summary> Finishes or undoes a swap a dead process left behind. Returns whether there was
        /// one. Call before anything reads the profile. </summary>
        public static bool RecoverIfInterrupted(string stagingDirectory)
        {
            var journal = Path.Combine(stagingDirectory, JournalFileName);
            if (!File.Exists(journal)) return false;

            var lines = new List<string>(File.ReadAllLines(journal));
            var committed = lines.Contains(Committed);

            if (!committed)
            {
                lines.Remove(string.Empty);
                Rollback(lines);
            }

            TryDelete(Path.Combine(stagingDirectory, StashDirectoryName));
            TryDelete(journal);
            return true;
        }

        private static void Record(string journal, List<string> done, string line)
        {
            File.AppendAllText(journal, line + Environment.NewLine);
            done.Add(line);
        }

        // Newest first: a path is placed after its predecessor moved aside, so undoing means removing
        // what was placed before putting the original back.
        private static void Rollback(IReadOnlyList<string> lines)
        {
            for (var i = lines.Count - 1; i >= 0; i--)
            {
                var parts = lines[i].Split(Separator);
                if (parts.Length < 2) continue;

                try
                {
                    if (parts[0] == Placed)
                    {
                        TryDelete(parts[1]);
                    }
                    else if (parts[0] == MovedAside && parts.Length >= 3 && Exists(parts[2]))
                    {
                        TryDelete(parts[1]);
                        MovePath(parts[2], parts[1]);
                    }
                }
                catch (Exception)
                {
                    // Keep undoing the rest: one path that cannot be restored is no reason to leave
                    // every other one in its swapped state. The stash still holds it.
                }
            }
        }

        private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

        private static void MovePath(string from, string to)
        {
            if (Directory.Exists(from)) Directory.Move(from, to);
            else File.Move(from, to);
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
                else if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
