using System;
using System.Collections.Generic;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Utils;
using BH.Shared.Logging;

namespace BH.Services.Shared.Keybindings
{
    // Turns the sparse override map plus the catalog into the one table everything else reads. Pure
    // and engine-free apart from the Key values it produces, so the whole matching policy is
    // testable with no keyboard, no settings file and no editor running.
    //
    // Every failure degrades toward the SHIPPED DEFAULT rather than toward unbound, and the
    // direction matters: a settings.json written by a newer build, hand-edited wrong, or carrying a
    // key this Unity version no longer names must not be able to disarm the editor. The one thing
    // that DOES produce an unbound shortcut is an explicitly empty override, because that is the
    // player saying so.
    //
    // A Press entry cannot take a modifiers-only binding and a Hold entry can - the catalog knows
    // which is which, the SDK's grammar does not, which is why ShortcutSyntax accepts the wider
    // shape and the rejection happens here.

    /// <summary> Resolves the player's overrides against the shipped catalog. </summary>
    public static class ShortcutResolver
    {
        /// <summary> Every catalog id mapped to the bindings that actually answer for it. </summary>
        public static Dictionary<string, ShortcutBinding[]> Resolve(KeybindingsSettings settings)
        {
            var entries = ShortcutCatalog.Entries;
            var resolved = new Dictionary<string, ShortcutBinding[]>(entries.Count);

            var buffer = new List<ShortcutBinding>(2);
            foreach (var entry in entries)
            {
                resolved[entry.Id] = ResolveEntry(entry, settings?.GetOverride(entry.Id), buffer);
            }

            return resolved;
        }

        /// <summary> One entry, so a settings screen can preview a value it has not saved yet. </summary>
        public static ShortcutBinding[] ResolveEntry(in ShortcutEntry entry, string authored)
            => ResolveEntry(entry, authored, new List<ShortcutBinding>(2));

        private static ShortcutBinding[] ResolveEntry(in ShortcutEntry entry, string authored,
            List<ShortcutBinding> buffer)
        {
            // Absent means "never touched", which is the ordinary case and takes the default.
            if (authored == null) return Parse(entry, entry.DefaultBinding, buffer, isDefault: true);

            // Present and empty means the player cleared it. Not a failure, and not a fallback.
            if (authored.Length == 0) return Array.Empty<ShortcutBinding>();

            var overridden = Parse(entry, authored, buffer, isDefault: false);
            if (overridden.Length > 0) return overridden;

            BHLogger.LogWarning($"Keybinding '{authored}' for '{entry.Id}' resolved to nothing, " +
                             $"falling back to '{entry.DefaultBinding}'");
            return Parse(entry, entry.DefaultBinding, buffer, isDefault: true);
        }

        private static ShortcutBinding[] Parse(in ShortcutEntry entry, string value,
            List<ShortcutBinding> buffer, bool isDefault)
        {
            buffer.Clear();

            foreach (var alternate in ShortcutSyntax.SplitAlternates(value))
            {
                if (!ShortcutBinding.TryParse(alternate, out var binding)) continue;

                // A Press cannot be a bare modifier: it would fire the moment Ctrl went down, before
                // whatever the author was actually reaching for.
                if (binding.IsModifierOnly && entry.Kind != ShortcutKind.Hold) continue;
                if (!binding.IsBound) continue;
                if (buffer.Contains(binding)) continue;

                buffer.Add(binding);
            }

            // A default that fails to parse is a bug in the catalog rather than in anyone's file, so
            // it is worth saying loudly instead of degrading silently one more step.
            if (isDefault && buffer.Count == 0 && !string.IsNullOrEmpty(value))
                BHLogger.LogError($"Default keybinding '{value}' for '{entry.Id}' does not resolve");

            return buffer.Count == 0 ? Array.Empty<ShortcutBinding>() : buffer.ToArray();
        }
    }
}
