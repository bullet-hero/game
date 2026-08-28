using System;
using BH.SDK.Models.Primitives;

namespace BH.Services.Shared.Statistics
{
    // WHY THIS INTERFACE EXISTS AT ALL: the level browser lives in this assembly and the statistics
    // service lives in Services.Root, which sits ABOVE it - so the browser cannot name the service
    // that has the numbers. One read-only interface, implemented up there and handed down, inverts
    // that without an asmdef change. The same shape ISearchLimits already uses for one number.
    //
    // IT IS ALSO THE MECHANISM FOR "THE EDITOR SHOWS NO STATISTICS". The browser is shared by the
    // menu and the editor, and the difference between them is that the menu hands it a source and
    // the editor does not. With none, nothing is drawn and no statistics file is opened at all -
    // the option is the absence of a call rather than a flag someone has to remember to set.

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
