using System;
using Unity.Collections;

namespace BH.Shared.Collections
{
    // The job-side half of PagedBufferManaged<T>. It carries one pointer per PAGE rather than one
    // per slot, so the array stays a handful of entries no matter how many slots exist, and it is
    // blittable, so it crosses into Burst without the managed buffer following it.
    //
    // The address is arithmetic, not a lookup, which is the whole reason slots are fixed size:
    // Execute(slotIndex) reaches exactly one slot, so two indexes can never overlap and the
    // parallel-for needs no safety attribute for the pointer writes. Take a fresh copy of
    // PagedBufferManaged.View for every schedule - growing the buffer rebuilds the page array, and
    // a view captured before that points at a disposed one.

    /// <summary>
    /// Fixed-size-slot addressing over a PagedBufferManaged's pinned pages, as an unmanaged struct
    /// a job can hold.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public readonly struct PagedSlotView<T> where T : unmanaged
    {
        /// <summary> Base address of every page, in page order. Never written by a job. </summary>
        [ReadOnly] public readonly NativeArray<IntPtr> Pages;

        /// <summary> Elements per slot - every slot is this long, occupied or not. </summary>
        public readonly int SlotLength;

        /// <summary> log2(slots per page), so the page index is a shift. </summary>
        public readonly int LogSlotsPerPage;

        /// <summary> (slots per page) - 1, so the in-page slot is a mask. </summary>
        public readonly int SlotMask;

        public PagedSlotView(NativeArray<IntPtr> pages, int slotLength, int logSlotsPerPage)
        {
            Pages = pages;
            SlotLength = slotLength;
            LogSlotsPerPage = logSlotsPerPage;
            SlotMask = (1 << logSlotsPerPage) - 1;
        }

        /// <summary> How many slots the pages currently cover. </summary>
        public int SlotCapacity => Pages.Length << LogSlotsPerPage;

        /// <summary> Start of the given slot. The returned memory is valid for SlotLength elements
        /// and stays valid until the owning buffer is disposed - pages never move. </summary>
        public unsafe T* GetSlot(int slotIndex)
        {
            var page = slotIndex >> LogSlotsPerPage;
            var inPage = (slotIndex & SlotMask) * SlotLength;
            return (T*)Pages[page].ToPointer() + inPage;
        }
    }
}
