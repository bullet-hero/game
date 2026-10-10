using System.Runtime.CompilerServices;

// Operations get StateBuilder, PrefabMaterializer and Settings through INTERNAL setters (OperationPool is the
// only production writer); tests need the same seam, and public setters would widen it for everybody.
[assembly: InternalsVisibleTo("GameEditor.Tests")]
