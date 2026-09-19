using System.Collections.Generic;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models
{
    // ONE FRAME IS ONE OPEN TEMPLATE, and the stack of them (PrefabModeStack) is what used to be
    // missing: Prefab Mode refused to open a template while another one was open, because Exit had
    // nowhere to return to but the level, and returning there from a nested session silently lost
    // whichever outer template was being edited.
    //
    // A class rather than a struct: Selection is mutated while the frame already sits in the stack,
    // every time the selection moves inside this template.

    /// <summary> One open Prefab Mode session - the template being edited, the placement it was
    /// entered through (when there was one) and where the author was inside it. </summary>
    public class PrefabModeFrame
    {
        public PrefabId PrefabId { get; }

        public Prefab Prefab { get; }

        /// <summary> The placement this session was entered through - null when it was opened
        /// straight off the resource list, which every consumer already tolerates. </summary>
        public PrefabObject Placement { get; }

        /// <summary> What was selected in this template, so descending into a nested one and coming
        /// back does not make the author find their objects again. Empty when nothing was selected.
        /// Owned by this frame and mutated in place - see PrefabModeService.ReportSelection. </summary>
        public HashSet<ObjectId> Selection { get; } = new();

        public PrefabModeFrame(PrefabId prefabId, Prefab prefab, PrefabObject placement)
        {
            PrefabId = prefabId;
            Prefab = prefab;
            Placement = placement;
        }
    }
}
