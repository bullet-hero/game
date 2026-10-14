# Machine-local settings

`Services.Shared`'s `LocalSettingsService` owns `local.json` at the persistent-data root: preferences
that are true ONLY ON THIS MACHINE. The first tenant is the manual ffmpeg path (and the video-export
parameters beside it, which are this machine's habits rather than the player's).

- **Not `settings.json`.** That file is `UserSettings`, an SDK model under a generation (Rule 11) that
  travels with a profile. A field there would be a model bump AND would carry a path to a machine where
  it points at nothing.
- **Not an SDK model at all**: no generation, no migrator. A section a build cannot read falls back to
  its defaults and is overwritten on the next write - losing a remembered ffmpeg path costs one click,
  refusing to start over it would cost the whole feature.
- **In no `ProfileCategory`**, so profile transfer never sees it.
- **Sections, not a type.** The file is an object of named sections (`ffmpeg`, `video-export`,
  `cloud` - the cloud sync's record of what each side last held, `CLOUD_SAVES.md`), each
  feature owns the type of its own, deserialized on read (`Get<T>(section, fallback)` /
  `Set<T>(section, value)`). That is what lets the service sit in `Services.Shared` while the types it
  stores live in the screen assemblies above it.
