using System.Runtime.CompilerServices;

// The same seam Core, Shared, Services.Root and Services.Shared already open: an operation's
// collaborators (StateBuilder, PrefabMaterializer, Settings) are injected through an INTERNAL
// setter, because production code hands them over through OperationPool and nothing else has any
// business writing them. A test driving one operation directly needs exactly that, and the
// alternative - making the setters public - would widen a seam for everybody to narrow it for one.
[assembly: InternalsVisibleTo("GameEditor.Tests")]
