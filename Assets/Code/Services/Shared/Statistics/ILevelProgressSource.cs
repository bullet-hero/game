using System;
using BH.SDK.Models.Primitives;

namespace BH.Services.Shared.Statistics
{
    // Inverts browser -> service (the service is in Services.Root, above) with no asmdef change. The editor
    // hands the browser NO source: nothing is drawn and no statistics file is opened.

    /// <summary> Where a level list gets its progress. </summary>
    public interface ILevelProgressSource
    {
        /// <summary> The badge for a level, if there is anything to show. Synchronous and cheap by
        /// contract: a list asks this per row, per keystroke, so it may only answer from what is
        /// already in memory and must never touch a disk. </summary>
        bool TryGetBadge(LevelId levelId, out LevelProgressBadge badge);

        /// <summary> Fires when a badge changed, so a list already on screen can redraw that row.
        /// Carries the level rather than a signal, since a browser holding hundreds of rows should
        /// not rebuild all of them because one run ended. </summary>
        IObservable<LevelId> BadgeUpdated { get; }
    }
}
