using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace BH.Shared.Collections
{
    /// <summary>
    /// A pool of VisualElements for the timeline drawers.
    ///
    /// The cheap path is unchanged: an element is added to the hierarchy once, inside the factory,
    /// and "releasing" it is `display: none` rather than a detach. Add/Remove in UI Toolkit is
    /// expensive (hierarchy rebuild, style and layout invalidation) and toggling `display` is not,
    /// so that is what an ordinary scroll, zoom or edit pays.
    ///
    /// WHAT `display: none` DOES NOT DO IS LEAVE THE PANEL, and that is why this pool has a cap.
    /// UI Toolkit's per-frame `UpdatePanels` walk visits every element in the panel, hidden subtrees
    /// included: 18 211 hidden elements were measured at 3.98 ms of that walk and 4.57 ms of main
    /// thread (`Docs/Plans/UI_PANEL_COST_PLAN.md`). An uncapped pool therefore made one dense
    /// moment - a level whose objects were all unfolded at once - a cost paid for the rest of the
    /// session, long after the elements had been given back. So free elements are kept attached
    /// only up to <see cref="MaxAttachedFree"/>; everything past it is detached and comes back
    /// through one Add, paid by a peak that exceeded the cap and by nothing else.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public sealed class TimelineElementPool<T> where T : VisualElement
    {
        /// <summary> How many free elements a pool keeps attached when its caller asked for no
        /// particular number. Comfortably above what a viewport holds of any one drawer's
        /// elements, so the ordinary case never detaches anything at all. </summary>
        public const int DefaultMaxAttachedFree = 32;

        private readonly Func<T> _create; // factory: create the element AND add it to the view's container
        private readonly Stack<T> _attachedFree = new(); // released, display:none, still in the tree
        private readonly Stack<T> _detachedFree = new(); // released and taken out of the tree

        // Learned from the first element that passes through Detach, since the factory is what
        // parents them and this class deliberately does not know which container that was.
        private VisualElement _container;

        private int _totalCreated;

        /// <summary> How many free elements this pool keeps in the hierarchy before detaching the
        /// rest. </summary>
        public int MaxAttachedFree { get; }

        /// <summary> Free elements, however they are stored. </summary>
        public int FreeCount => _attachedFree.Count + _detachedFree.Count;

        /// <summary> Free elements still sitting in the panel. </summary>
        public int AttachedFreeCount => _attachedFree.Count;

        /// <summary> Free elements taken out of the panel. </summary>
        public int DetachedFreeCount => _detachedFree.Count;

        public int TotalCreated => _totalCreated;

        public TimelineElementPool(Func<T> create, int warmupCount = 0, int maxAttachedFree = 0)
        {
            _create = create;
            MaxAttachedFree = maxAttachedFree > 0
                ? maxAttachedFree
                : Math.Max(warmupCount, DefaultMaxAttachedFree);

            for (var i = 0; i < warmupCount; i++)
                Release(CreateNew());
        }

        public T Rent()
        {
            var element = RentFree() ?? CreateNew();
            element.style.display = DisplayStyle.Flex;
            return element;
        }

        public void Release(T element)
        {
            element.style.display = DisplayStyle.None;

            if (_attachedFree.Count >= MaxAttachedFree && TryDetach(element)) return;

            _attachedFree.Push(element);
        }

        /// <summary>
        /// Takes every free element out of the panel. What a timeline calls when it stops being
        /// visible: a hidden tab used to go on costing the `UpdatePanels` walk exactly what it cost
        /// while it was open.
        /// </summary>
        public void DetachAllFree()
        {
            // Bounded by the count taken up front, and it gives up the moment one element cannot be
            // detached: TryDetach putting an unparented element back would otherwise be handing it
            // straight back to a `while (Count > 0)` loop, which is an infinite one on the main
            // thread - and every element in one pool shares the container, so the first refusal is
            // the answer for all of them.
            var count = _attachedFree.Count;
            for (var i = 0; i < count; i++)
            {
                var element = _attachedFree.Pop();
                if (TryDetach(element)) continue;

                _attachedFree.Push(element);
                return;
            }
        }

        private T RentFree()
        {
            if (_attachedFree.Count > 0) return _attachedFree.Pop();
            if (_detachedFree.Count == 0) return null;

            var element = _detachedFree.Pop();
            _container.Add(element);
            return element;
        }

        // An element that was never parented has no container to come back to, so it cannot be
        // detached at all - a pool whose factory does not add to a tree (a test, or a drawer that
        // parents later) keeps working exactly as it did. It answers false rather than putting the
        // element anywhere: where it goes instead is the CALLER's decision, and both callers put it
        // back in _attachedFree - which is why this must not do that itself.
        private bool TryDetach(T element)
        {
            _container ??= element.parent;
            if (_container == null) return false;

            element.RemoveFromHierarchy();
            _detachedFree.Push(element);
            return true;
        }

        private T CreateNew()
        {
            _totalCreated++;
            return _create();
        }
    }
}