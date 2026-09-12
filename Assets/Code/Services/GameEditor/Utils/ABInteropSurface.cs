using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // THE AFTERBEAT INTEROP IS HIDDEN OFF-PLATFORM RATHER THAN GREYED, and that is a reversal of what
    // this used to do. Every surface here was offered everywhere and refused itself on a phone -
    // a disabled button beside "Not available on this platform" - on the theory that a feature the
    // author knows about is better than one that silently is not there. It reads as a promise the
    // build cannot keep: the rows cost space on the one screen size that has none, they are the
    // first thing a new author asks about, and the answer is that this whole interop reads and
    // writes real `System.IO` paths (see ABFolderService's own header) and will not exist on
    // Android or iOS until it is rewritten against IContentStore.
    //
    // ONE HELPER RATHER THAN A LINE PER VIEW, because four panels ask the same question - the level
    // export, the theme pair, the prefab pair and the Create Level preset - and four copies of a
    // display write is how one of them ends up answering differently after an edit.
    //
    // `ABFolderService.IsSupported` is the answer, never a platform test: what decides this is
    // whether a picked location is a real path, which is FileSystemService.CanUseRawPaths and is
    // already false on Android, iOS and WebGL alike.

    /// <summary> Shows or hides the UI that exists only for the Afterbeat interop. </summary>
    public static class ABInteropSurface
    {
        /// <summary> Displays <paramref name="elements"/> only where the interop is supported.
        /// Nulls are skipped, so a panel may pass an element its own UXML no longer carries. </summary>
        public static void Gate(bool supported, params VisualElement[] elements)
        {
            var display = supported ? DisplayStyle.Flex : DisplayStyle.None;

            foreach (var element in elements)
                if (element != null)
                    element.style.display = display;
        }
    }
}
