using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Services.Share
{
    // HOW SOMETHING LEAVES THE DEVICE: an archive, an Afterbeat folder, the Steam Workshop. Each is a class
    // of its own because each asks different questions and checks different things - a Workshop upload is
    // graded against the Workshop's licence rules, an archive against the looser rules of sharing by hand,
    // an Afterbeat export against what the conversion loses. A single "Check" button graded one profile
    // chosen from a dropdown, which answered a question the destination never asked.
    //
    // AVAILABILITY IS A CAPABILITY, never a platform name: a destination this build or device cannot use
    // does not exist for the author, rather than being listed and greyed. A destination the game does not
    // offer YET has no class at all - there is nothing to hide.

    /// <summary> One way of sending a <see cref="ShareSubject"/> somewhere. </summary>
    public interface IShareDestination
    {
        /// <summary> Stable id, used to remember the last choice. </summary>
        string Id { get; }

        /// <summary> Key of the destination's name. </summary>
        string NameKey { get; }

        /// <summary> Key of the one line saying what it does. </summary>
        string DescriptionKey { get; }

        /// <summary> Key of the button that runs it ("Export", "Publish"). </summary>
        string RunKey { get; }

        /// <summary> Whether this build, on this device, can use it at all. </summary>
        bool IsAvailable { get; }

        /// <summary> Whether it can send this subject. </summary>
        bool Supports(ShareSubject subject);

        /// <summary> Draws this destination's own controls into <paramref name="host"/> and starts its check. </summary>
        IShareSession Open(ShareSubject subject, VisualElement host);
    }

    // THE CHECK RUNS BY ITSELF - on opening and on every change of the destination's own controls - and
    // its answer is CanRun. There is no button for it: a check the author has to remember to press is a
    // check that is skipped, and running blocked on errors needs its result anyway.

    /// <summary> One destination opened for one subject. Disposing clears the host. </summary>
    public interface IShareSession : IDisposable
    {
        /// <summary> Raised when <see cref="CanRun"/> may have changed. </summary>
        IObservable<Unit> Changed { get; }

        /// <summary> Whether the check passed and the controls hold everything a run needs. </summary>
        bool CanRun { get; }

        /// <summary> Sends the subject. The caller holds the busy slot; progress and the outcome are
        /// written to <paramref name="status"/> and the log. </summary>
        UniTask Run(Label status, VisualElement outcome, CancellationToken token);
    }

    /// <summary> Every destination the game has, in the order the picker lists them. </summary>
    public sealed class ShareDestinationRegistry
    {
        /// <summary> All of them, available or not. </summary>
        public IReadOnlyList<IShareDestination> All { get; }

        public ShareDestinationRegistry(ArchiveShareDestination archive, AfterbeatShareDestination afterbeat,
            SteamWorkshopShareDestination steam)
        {
            All = new IShareDestination[] { archive, steam, afterbeat };
        }

        /// <summary> The destinations this build can use for this subject. </summary>
        public List<IShareDestination> For(ShareSubject subject) =>
            All.Where(destination => destination.IsAvailable && destination.Supports(subject)).ToList();

        /// <summary> Position in <see cref="All"/>, which is what a search payload carries. </summary>
        public int IndexOf(IShareDestination destination)
        {
            for (var i = 0; i < All.Count; i++)
                if (ReferenceEquals(All[i], destination)) return i;
            return -1;
        }
    }
}
