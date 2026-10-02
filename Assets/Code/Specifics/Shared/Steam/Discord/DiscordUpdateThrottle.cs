namespace BH.Specifics.Shared.Steam.Discord
{
    // DISCORD ALLOWS FIVE ACTIVITY UPDATES PER TWENTY SECONDS, and a client over that budget silently
    // drops the rest - the presence then shows a state the player left long ago. One send per
    // `MinInterval` stays inside the budget whatever the game does; the caller keeps only the LATEST
    // pending presence and sends it when the throttle opens, so a burst collapses into its last word.

    /// <summary> Spaces Rich Presence updates far enough apart for Discord to accept every one. </summary>
    public sealed class DiscordUpdateThrottle
    {
        /// <summary> Seconds between two sends: Discord's 20-second window divided by its 5 updates. </summary>
        public const double MinInterval = 4.0;

        private bool _hasSent;
        private double _lastSentAt;

        /// <summary> When the next <see cref="TryAcquire"/> succeeds; any time before the first. </summary>
        public double NextAllowedAt => _hasSent ? _lastSentAt + MinInterval : double.MinValue;

        /// <summary> True, and the send is recorded, when <paramref name="nowSeconds"/> is at least
        /// <see cref="MinInterval"/> after the last send or nothing was sent yet. </summary>
        public bool TryAcquire(double nowSeconds)
        {
            if (_hasSent && nowSeconds < _lastSentAt + MinInterval) return false;

            _hasSent = true;
            _lastSentAt = nowSeconds;
            return true;
        }
    }
}
