using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;

namespace BH.Shared.Collections
{
    // Deliberately a CLASS with Managed in its name, unlike every Native* sibling in this folder.
    // It owns T[] pages and their GCHandles, so it is incompatible with DOTS in everything except
    // the raw pointers PagedSlotView hands out; the name and the reference semantics say so instead
    // of letting it pass for one of the unmanaged neighbours.
    //
    // Managed pages are the point, not a concession. UniText's zero-copy entry point is
    // SetText(char[], start, length), which RETAINS the array ("must remain valid until the next
    // text assignment"), while its span overload copies into a per-component scratch buffer first.
    // So a consumer needs a real T[] to hand over, and needs it to outlive the call.
    //
    // Growth adds a page and never touches the existing ones. That is the invariant the whole type
    // exists for: a flat array that reallocates leaves every retained pointer and every retained
    // ReadOnlyMemory pointing at a dropped allocation, which is exactly the class of bug that makes
    // the per-frame buffers elsewhere in the player need an explicit rebind after every resize.
    // Pinning is a formality here rather than a cost - Unity's Boehm collector does not move
    // objects in Mono or IL2CPP - but it states the contract the pointers depend on.

    /// <summary>
    /// A grow-only buffer of fixed-size slots laid out across pinned managed pages that never move,
    /// readable from a job through <see cref="View"/> and from managed code through
    /// <see cref="GetPage"/>.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public class PagedBufferManaged<T> : IDisposable where T : unmanaged
    {
        private readonly List<T[]> _pages = new();
        private readonly List<GCHandle> _handles = new();
        private NativeArray<IntPtr> _pagePointers;

        private readonly int _slotsPerPage;
        private readonly int _logSlotsPerPage;

        /// <summary> Elements per slot. Every slot occupies this much whether or not it is full. </summary>
        public int SlotLength { get; }

        /// <summary> Elements per page - slot length times slots per page. </summary>
        public int PageLength { get; }

        /// <summary> Pages allocated so far. </summary>
        public int PageCount => _pages.Count;

        /// <summary> How many slots the allocated pages cover. Only ever grows. </summary>
        public int SlotCapacity => _pages.Count << _logSlotsPerPage;

        /// <param name="slotLength">Elements in one slot, at least one.</param>
        /// <param name="slotsPerPage">Slots in one page, a power of two of at least one.</param>
        /// <param name="initialSlots">Slots to preallocate; rounded up to whole pages.</param>
        public PagedBufferManaged(int slotLength, int slotsPerPage, int initialSlots = 0)
        {
            if (slotLength < 1)
                throw new ArgumentOutOfRangeException(nameof(slotLength), slotLength, "Slot length must be positive.");
            if (slotsPerPage < 1 || (slotsPerPage & (slotsPerPage - 1)) != 0)
                throw new ArgumentOutOfRangeException(nameof(slotsPerPage), slotsPerPage, "Slots per page must be a power of two.");

            SlotLength = slotLength;
            _slotsPerPage = slotsPerPage;
            _logSlotsPerPage = Log2(slotsPerPage);
            PageLength = slotLength * slotsPerPage;

            _pagePointers = new NativeArray<IntPtr>(0, Allocator.Persistent);
            EnsureSlots(initialSlots);
        }

        /// <summary> Allocates pages until at least <paramref name="slotCount"/> slots exist.
        /// Existing pages are never copied, freed or moved, so anything already holding one of their
        /// addresses stays valid. </summary>
        public void EnsureSlots(int slotCount)
        {
            if (slotCount <= SlotCapacity) return;

            while (SlotCapacity < slotCount)
            {
                var page = new T[PageLength];
                _pages.Add(page);
                _handles.Add(GCHandle.Alloc(page, GCHandleType.Pinned));
            }
            RebuildPagePointers();
        }

        /// <summary> The page holding a slot, for handing to a managed consumer alongside
        /// <see cref="GetOffsetInPage"/>. </summary>
        public T[] GetPage(int slotIndex) => _pages[slotIndex >> _logSlotsPerPage];

        /// <summary> Where a slot starts inside its own page. </summary>
        public int GetOffsetInPage(int slotIndex) => (slotIndex & (_slotsPerPage - 1)) * SlotLength;

        // Rebuilt on growth rather than handed out once, so the array it wraps is always the live
        // one - hence the "take a fresh copy per schedule" note on PagedSlotView.

        /// <summary> The job-side addressing struct over the current pages. </summary>
        public PagedSlotView<T> View => new(_pagePointers, SlotLength, _logSlotsPerPage);

        private void RebuildPagePointers()
        {
            if (_pagePointers.IsCreated) _pagePointers.Dispose();
            _pagePointers = new NativeArray<IntPtr>(_handles.Count, Allocator.Persistent);
            for (var pageIndex = 0; pageIndex < _handles.Count; pageIndex++)
                _pagePointers[pageIndex] = _handles[pageIndex].AddrOfPinnedObject();
        }

        private static int Log2(int value)
        {
            var log = 0;
            while ((value >>= 1) != 0) log++;
            return log;
        }

        public void Dispose()
        {
            foreach (var handle in _handles)
                if (handle.IsAllocated) handle.Free();
            _handles.Clear();
            _pages.Clear();

            if (_pagePointers.IsCreated) _pagePointers.Dispose();
        }
    }
}
