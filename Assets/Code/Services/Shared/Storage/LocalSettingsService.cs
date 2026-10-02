using System;
using System.IO;
using BH.Core.Services;
using BH.Core.Utils;
using BH.Shared.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using VContainer;

namespace BH.Services.Shared.Storage
{
    // WHAT BELONGS IN local.json, and the rule is the whole point of the file: something true ONLY ON
    // THIS MACHINE. An ffmpeg path is the first tenant - it names a file on this disk and is
    // meaningless anywhere else, so it must never travel with a profile, and the export parameters
    // beside it are this machine's habits rather than the player's. Three things follow:
    //
    //   NOT settings.json. That file is UserSettings, an SDK model under a generation (Rule 11), and
    //     it travels with a profile. A field there would be a bump AND would carry a path to a
    //     machine where it points at nothing.
    //   NOT an SDK model at all. No generation, no migrator: a section a build cannot read falls back
    //     to its defaults and is overwritten on the next write. Losing a remembered ffmpeg path costs
    //     one click; refusing to start over it would cost the whole feature.
    //   NOT in any ProfileCategory, so profile transfer never sees it.
    //
    // SECTIONS, NOT A TYPE. The file is an object of named sections and each feature owns the type of
    // its own (`ffmpeg`, `video-export`), deserialized on read. That is what lets this sit in
    // Services.Shared while the types it stores live in the screen assemblies above it.

    /// <summary> <c>local.json</c> - machine-local preferences, one named section per feature. </summary>
    public sealed class LocalSettingsService
    {
        /// <summary> Beside <c>settings.json</c>, at the persistent-data root. </summary>
        public const string FileName = "local.json";

        private readonly object _gate = new();
        private readonly string _path;
        private JObject _root;

        // MARKED, because VContainer otherwise picks the constructor with the most parameters - the
        // test-only path overload, which asks the container for a string nothing registers.
        [Inject]
        public LocalSettingsService() : this(PathUtils.GetPath(BasePathType.PersistentData, FileName))
        {
        }

        /// <summary> A store over an explicit file, for tests. </summary>
        public LocalSettingsService(string path) => _path = path;

        /// <summary> The section <paramref name="section"/> as <typeparamref name="T"/>, or
        /// <paramref name="fallback"/> when it is missing or unreadable. Never throws. </summary>
        public T Get<T>(string section, T fallback)
        {
            lock (_gate)
            {
                var token = Root[section];
                if (token == null || token.Type == JTokenType.Null) return fallback;

                try
                {
                    // A key the section does not have yet takes the FALLBACK's value, not the type's
                    // default: a section written before a member existed would otherwise turn that
                    // member off (or to its first enum value) for everyone who ran the older build.
                    if (token is JObject stored && fallback != null &&
                        JToken.FromObject(fallback) is JObject merged)
                    {
                        merged.Merge(stored, new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace });
                        return merged.ToObject<T>();
                    }

                    return token.ToObject<T>();
                }
                catch (Exception e)
                {
                    BHLogger.LogWarning($"{FileName}: section '{section}' unreadable, using defaults ({e.Message})",
                        null, nameof(LocalSettingsService));
                    return fallback;
                }
            }
        }

        /// <summary> Replaces the section and writes the file atomically. A failed write is logged
        /// and returns false; the in-memory value is kept either way. </summary>
        public bool Set<T>(string section, T value)
        {
            lock (_gate)
            {
                Root[section] = value == null ? JValue.CreateNull() : JToken.FromObject(value);

                try
                {
                    FileLoaderService.WriteTextAtomic(_path, Root.ToString(Formatting.Indented));
                    return true;
                }
                catch (Exception e)
                {
                    BHLogger.LogError($"{FileName}: write failed ({e.Message})", null, nameof(LocalSettingsService));
                    return false;
                }
            }
        }

        private JObject Root => _root ??= Load();

        private JObject Load()
        {
            try
            {
                if (!File.Exists(_path)) return new JObject();
                return JObject.Parse(File.ReadAllText(_path));
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"{FileName}: unreadable, starting empty ({e.Message})", null,
                    nameof(LocalSettingsService));
                return new JObject();
            }
        }
    }
}
