# CLAUDE.md - Assets/Code/Services/Shared/Steam

Read `Assets/Code/Services/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`Steam/` HOLDS THE TWO SEAMS** `Specifics.Steam` installs into on startup, and nothing else.
  - `SteamWorkshopSourceProvider` - `Provider` (a level source) and `CollectionProvider` (a collection
    source), each a `Func<string, uint, GeneralSettings, ...>`. **It cannot move**: `Services/Root/RootScope.cs`
    reads it while building the container, and `Specifics` sits ABOVE `Services`, so this is the one
    channel by which that layer answers downwards. It hands back a source rather than a path because
    Steam answers per item and answers asynchronously; a string would have forced the caller to invent
    a root Steam never named. Same shape as `BuildSpecResolver.EditorResolver`.
  - `SteamWorkshopPublisher` - the upload half: `Publisher` (request, progress, token -> result) and
    `OpenItemPage`, plus the request/result types both sides share. `IsAvailable` is
    `Publisher != null`, and every caller asks it first: a build with no Steam never offers the
    publish controls. The request carries CONTENT KINDS and a GENERATION rather than tags, since tags
    are a Steam vocabulary and belong to `Specifics.Shared`'s `WorkshopTags`.
  **The pure half moved UP, to `Specifics.Shared/Steam/`** - `SteamWorkshopPath`,
  `SteamInstallLocations`, `SteamLibraryFolders` and `SteamWorkshopMerge`, with their three test
  fixtures. They are still pure and still tested; they simply stopped being this assembly's
  business. `BuildSpec.NoSteamAppId` is what stayed behind when they went: a serialized field's own
  default cannot be owned by a layer above the field. See `Assets/Code/Specifics/CLAUDE.md`.
