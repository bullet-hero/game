using System;
using System.Collections.Generic;

namespace BH.Services.Shared.Steam.Discord
{
    /// <summary> One Rich Presence button: a label and the page it opens. </summary>
    public readonly struct DiscordButton : IEquatable<DiscordButton>
    {
        /// <summary> Text on the button, already localized and within Discord's limit. </summary>
        public readonly string Label;

        /// <summary> Page the button opens. </summary>
        public readonly string Url;

        public DiscordButton(string label, string url)
        {
            Label = label;
            Url = url;
        }

        public bool Equals(DiscordButton other) => Label == other.Label && Url == other.Url;
        public override bool Equals(object obj) => obj is DiscordButton other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Label, Url);
    }

    // WHAT CROSSES THE SEAM IS FINISHED TEXT, not game state. Everything this project decides - which
    // screen says what, which level may be named, how long a field may be - is decided on the tested
    // side of the seam by `DiscordPresenceComposer`, so the native side is left with one job: copy
    // these fields into a Discord `Activity`. Value equality is part of the contract, because the
    // native side drops an update equal to the last one it sent - Discord rate-limits activity
    // updates, and a restart-heavy run would otherwise spend the budget repeating itself.

    /// <summary> A Rich Presence as Discord will show it: localized, clamped, ready to send. </summary>
    public sealed class DiscordActivityText : IEquatable<DiscordActivityText>
    {
        /// <summary> First line under the game name, or null to omit it. </summary>
        public string Details { get; }

        /// <summary> Second line, or null to omit it. </summary>
        public string State { get; }

        /// <summary> Key of an art asset uploaded to the Discord application. </summary>
        public string LargeImageKey { get; }

        /// <summary> Tooltip of the large image. </summary>
        public string LargeText { get; }

        /// <summary> Unix seconds the elapsed timer counts from; 0 shows no timer. </summary>
        public long StartUnixSeconds { get; }

        /// <summary> At most <see cref="DiscordPresenceComposer.MaxButtons"/> buttons, in order. </summary>
        public IReadOnlyList<DiscordButton> Buttons { get; }

        public DiscordActivityText(string details, string state, string largeImageKey, string largeText,
            long startUnixSeconds, IReadOnlyList<DiscordButton> buttons)
        {
            Details = details;
            State = state;
            LargeImageKey = largeImageKey;
            LargeText = largeText;
            StartUnixSeconds = startUnixSeconds;
            Buttons = buttons ?? Array.Empty<DiscordButton>();
        }

        public bool Equals(DiscordActivityText other)
        {
            if (ReferenceEquals(this, other)) return true;
            if (other == null) return false;
            if (Details != other.Details || State != other.State || LargeImageKey != other.LargeImageKey
                || LargeText != other.LargeText || StartUnixSeconds != other.StartUnixSeconds
                || Buttons.Count != other.Buttons.Count)
                return false;

            for (var i = 0; i < Buttons.Count; i++)
                if (!Buttons[i].Equals(other.Buttons[i])) return false;

            return true;
        }

        public override bool Equals(object obj) => obj is DiscordActivityText other && Equals(other);

        public override int GetHashCode()
        {
            var hash = HashCode.Combine(Details, State, LargeImageKey, LargeText, StartUnixSeconds);
            foreach (var button in Buttons) hash = HashCode.Combine(hash, button);
            return hash;
        }
    }
}
