using System.Collections.Generic;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Resources;
using BH.SDK.Services.Content;
using BH.SDK.Utils;
using BH.Services.Root.Services;

namespace BH.Services.GameEditor.Services.Share
{
    /// <summary> What kind of thing is being shared. </summary>
    public enum ShareSubjectKind
    {
        /// <summary> The level open in the editor. </summary>
        Level,

        /// <summary> A whole collection. </summary>
        Collection,

        /// <summary> One theme, shape, effect or prefab, with everything it needs. </summary>
        Resource,
    }

    // WHAT LEAVES THE DEVICE, as opposed to HOW (IShareDestination). The level is not carried here - there
    // is exactly one open at a time, and a destination reads it from GameData at the moment it grades or
    // writes, so a subject made before an edit never shares a stale copy.
    //
    // A RESOURCE carries its SOURCE rather than itself: the resources it lives among (the closure is
    // collected from them), the credits recorded for them, and the store its media files are read from -
    // the same four things CollectionsService.CopyInto takes, since sharing one is copying it into a
    // collection that exists only in memory.

    /// <summary> One thing a share destination can send somewhere. Immutable. </summary>
    public sealed class ShareSubject
    {
        public ShareSubjectKind Kind { get; }

        /// <summary> The collection shared, or the one a shared resource lives in; null for a resource of the
        /// personal library and for the level. </summary>
        public CollectionEntry Collection { get; }

        /// <summary> What a resource is shared from. Null unless <see cref="Kind"/> is Resource. </summary>
        public LevelResources Source { get; }

        /// <summary> The credits recorded for <see cref="Source"/>; may be null. </summary>
        public List<ResourceMeta> Credits { get; }

        /// <summary> Where the source's media files are read from; may be null. </summary>
        public IContentStore Store { get; }

        /// <summary> The resource shared. Default unless <see cref="Kind"/> is Resource. </summary>
        public ResourceRef Reference { get; }

        /// <summary> What the subject is called, for a title and a suggested file name. </summary>
        public string Name { get; }

        private ShareSubject(ShareSubjectKind kind, CollectionEntry collection, LevelResources source,
            List<ResourceMeta> credits, IContentStore store, ResourceRef reference, string name)
        {
            Kind = kind;
            Collection = collection;
            Source = source;
            Credits = credits;
            Store = store;
            Reference = reference;
            Name = name ?? string.Empty;
        }

        /// <summary> The level open in the editor. </summary>
        public static ShareSubject Level(string name) =>
            new(ShareSubjectKind.Level, null, null, null, null, default, name);

        /// <summary> A whole collection. </summary>
        public static ShareSubject Of(CollectionEntry collection, string name) =>
            new(ShareSubjectKind.Collection, collection, null, null, null, default, name);

        /// <summary> One resource and its closure, read from <paramref name="source"/>. </summary>
        public static ShareSubject Resource(string name, ResourceRef reference, LevelResources source,
            List<ResourceMeta> credits, IContentStore store, CollectionEntry owner) =>
            new(ShareSubjectKind.Resource, owner, source, credits, store, reference, name);
    }
}
