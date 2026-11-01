using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace BH.Shared.Collections
{
    /// <summary>
    /// A pool of VisualElements for the timeline drawers; "releasing" is `display: none`, not a detach.
    /// Free elements stay attached only up to <see cref="MaxAttachedFree"/> (see AGENTS.md for why).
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
        /// Takes every free element out of the panel; what a timeline calls when it stops being visible.
        /// </summary>
        public void DetachAllFree()
        {
            // Bounded by the count taken up front, and stops at the first refusal: TryDetach puts an
            // unparented element back, which a `while (Count > 0)` loop would spin on forever.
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

        // A never-parented element has no container to return to, so this answers false and does not
        // re-queue it: where it goes is the CALLER's decision (both put it back in _attachedFree).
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
