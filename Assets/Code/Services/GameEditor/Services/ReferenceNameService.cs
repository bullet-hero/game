using System;
using BH.Core;
using BH.Core.Services;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.Services
{
    // One answer to "what is this reference called", for every field that points at one. It replaces
    // Utils/ReferenceLabels, which showed the raw id on the grounds that a name can be missing,
    // duplicated or renamed while the id is what the file stores - which is true, and is exactly the
    // wrong trade for a BUTTON. An id is what a bug report is matched against, not what an author
    // recognises: "Shape (a3f1c0de-...)" says nothing, and the picker beside it lists names.
    //
    // The id is therefore the FALLBACK rather than the value: a resource with no resolvable name
    // still shows one thing that identifies it. Nothing here ever returns an empty string.
    //
    // Every lookup delegates to whichever helper already owns that domain's naming
    // (ShapePreviewUtils, SearchResourceTitles, ThemeDisplayUtils), so a picker cell and the button
    // that opened it cannot disagree about what a thing is called. Each dependency is allowed to be
    // null - GeneratorFormBuilder is constructible without registries in an EditMode test, and a
    // resolver that threw there would take that with it.

    /// <summary> Display names for every id an inspector/generator field can hold. </summary>
    public class ReferenceNameService
    {
        /// <summary> Shown when the field holds no reference - an ordinary authored state for most
        /// of these fields, not an error. English, and the fallback for the key below. </summary>
        public const string NoneFallback = "None";

        private const string NoneKey = "editor_reference_none";

        private readonly GameData _gameData;
        private readonly ILocalizedText _text;
        private readonly GameResources _gameResources;
        private readonly RegistryManager _registries;
        private readonly ResourceManager _resources;

        public ReferenceNameService(GameData gameData, GameResources gameResources,
            RegistryManager registries, ResourceManager resources, ILocalizedText text)
        {
            _text = text;
            _gameData = gameData;
            _gameResources = gameResources;
            _registries = registries;
            _resources = resources;
        }

        // Resolved per call rather than cached: the button this lands on is repainted by its own
        // view on a language change, and a cached field would hand it the previous language.
        private string None => _text == null ? NoneFallback : _text.GetOr(NoneKey, NoneFallback);

        #region Labels

        /// <summary> A picker button's whole text: the field's own name, then what it holds. </summary>
        public string Format(string field, ShapeId id) => $"{field} ({Name(id)})";
        public string Format(string field, TextureResourceId id) => $"{field} ({Name(id)})";
        public string Format(string field, FontResourceId id) => $"{field} ({Name(id)})";
        public string Format(string field, AudioResourceId id) => $"{field} ({Name(id)})";
        public string Format(string field, ThemeId id) => $"{field} ({Name(id)})";
        public string Format(string field, EffectId id) => $"{field} ({Name(id)})";
        public string Format(string field, PrefabId id) => $"{field} ({Name(id)})";
        public string Format(string field, ObjectId id) => $"{field} ({Name(id)})";

        #endregion

        #region Names

        public string Name(ShapeId id)
        {
            if (!id.IsEnabled()) return None;
            return ShapePreviewUtils.TryGetName(_gameResources, _gameData, id, out var name)
                ? name
                : IdText(id.value);
        }

        // The file-backed three carry no Name of their own in the format - their title is their
        // source file's, and SearchResourceTitles already names the unresolvable cases after the id.
        public string Name(TextureResourceId id)
            => !id.IsValid() ? None
                : _registries == null || _resources == null
                    ? IdText(id.value)
                    : SearchResourceTitles.ForTexture(_registries, _resources, id, _text);

        public string Name(FontResourceId id)
            => !id.IsValid() ? None
                : _registries == null || _resources == null
                    ? IdText(id.value)
                    : SearchResourceTitles.ForFont(_registries, _resources, id, _text);

        public string Name(AudioResourceId id)
            => !id.IsValid() ? None
                : _registries == null || _resources == null
                    ? IdText(id.value)
                    : SearchResourceTitles.ForAudio(_registries, _resources, id, _text);

        public string Name(ThemeId id)
        {
            if (!id.IsEnabled()) return None;
            if (_gameData == null || _gameResources == null) return IdText(id.value);

            return ThemeDisplayUtils.TryGetName(_gameData, _gameResources, id, out var name)
                   && !string.IsNullOrEmpty(name)
                ? name
                : IdText(id.value);
        }

        public string Name(EffectId id)
        {
            if (!id.IsEnabled()) return None;

            if (_gameResources != null)
            {
                foreach (var preset in _gameResources.EffectDataPresets)
                {
                    if (preset == null || preset.EffectId != id) continue;
                    return string.IsNullOrEmpty(preset.name) ? IdText(id.value) : preset.name;
                }
            }

            if (_gameData != null && _gameData.ValidLevel
                && _gameData.Level.Resources.Effects.TryGetValue(id, out var effect)
                && !string.IsNullOrEmpty(effect.Name))
                return effect.Name;

            return IdText(id.value);
        }

        // Prefabs have no game-defined tier at all - a template is always the level's own data.
        public string Name(PrefabId id)
        {
            if (!id.IsEnabled()) return None;

            return _gameData != null && _gameData.ValidLevel
                   && _gameData.Level.Resources.Prefabs.TryGetValue(id, out var prefab)
                   && !string.IsNullOrEmpty(prefab.Root.Name)
                ? prefab.Root.Name
                : IdText(id.value);
        }

        // Resolved against the ACTIVE scope, like every other object lookup in this screen: inside
        // Prefab Mode an id names an object of the template being edited, not of the level.
        public string Name(ObjectId id)
        {
            if (!id.IsNotNull()) return None;

            var scope = _gameData?.ActiveObjectScope;
            return scope != null && scope.Objects.TryGetValue(id, out var obj)
                   && !string.IsNullOrEmpty(obj.Name)
                ? obj.Name
                : IdText(id.value);
        }

        #endregion

        private static string IdText(int value) => value.ToString();

        // The whole Guid, never a prefix of it: a truncated one reads as a complete value cut off at
        // the first dash, and two ids can share those eight characters.
        private static string IdText(Guid value) => value.ToString();
    }
}
