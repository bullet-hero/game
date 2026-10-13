using System;
using System.Collections.Generic;
using BH.Core.Services;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Utils;

namespace BH.GameEditor.Agent
{
    /// <summary> Names an object in a step: an id the level already has, or a <c>$ref</c> a creation in the
    /// same batch will give. </summary>
    public readonly struct AgentObjectRef
    {
        /// <summary> What a ref starts with. </summary>
        public const char RefPrefix = '$';

        /// <summary> The ref name including its prefix, or null when this names an id. </summary>
        public readonly string Ref;

        /// <summary> The object id, when <see cref="Ref"/> is null. </summary>
        public readonly int Id;

        public AgentObjectRef(string reference, int id)
        {
            Ref = reference;
            Id = id;
        }

        public static AgentObjectRef OfRef(string reference) => new(reference, 0);
        public static AgentObjectRef OfId(int id) => new(null, id);

        public bool IsRef => Ref != null;

        public override string ToString() => IsRef ? Ref : Id.ToString();
    }

    /// <summary> What the steps of one batch share: where they write, what earlier steps created, and what
    /// they want to tell the author. The caller owns it, so it outlives the batch operation. </summary>
    public sealed class AgentStepContext
    {
        private readonly Dictionary<string, ObjectId> _refs = new();
        private readonly List<int> _warningSteps = new();
        private readonly Dictionary<string, AudioId> _audioRefs = new();
        private readonly Dictionary<string, PrefabId> _prefabRefs = new();
        private readonly Dictionary<string, ShapeId> _shapeRefs = new();
        private readonly Dictionary<string, ThemeId> _themeRefs = new();
        private readonly List<string> _warnings = new();
        private readonly List<string> _hints = new();
        private readonly HashSet<ObjectId> _touched = new();
        private readonly HashSet<ObjectId> _laneMoved = new();

        public AgentStepContext(OperationPool pool)
        {
            Pool = pool;
        }

        public OperationPool Pool { get; }

        /// <summary> The length in seconds of a loaded audio resource's clip, or null; absent outside the
        /// game, where no clip is ever loaded. </summary>
        public Func<SDK.Models.Primitives.Resources.AudioResourceId, float?> ClipLength { get; set; }

        /// <summary> The game's preset effects, id and name: an effect object may point at one directly, no
        /// import needed. Empty outside the game. </summary>
        public IReadOnlyList<KeyValuePair<EffectId, string>> GameEffects { get; set; }
            = Array.Empty<KeyValuePair<EffectId, string>>();

        /// <summary> The game's preset themes, id and name: a theme key may select one directly. </summary>
        public IReadOnlyList<KeyValuePair<ThemeId, string>> GameThemes { get; set; }
            = Array.Empty<KeyValuePair<ThemeId, string>>();

        /// <summary> The game's preset themes' palettes, what a new level theme may start from. </summary>
        public IReadOnlyDictionary<ThemeId, SDK.Models.Values.Color4Value[]> GameThemeMatrices { get; set; }
            = new Dictionary<ThemeId, SDK.Models.Values.Color4Value[]>();

        /// <summary> The game's preset sounds, id and name: an audio track may play one directly. </summary>
        public IReadOnlyList<KeyValuePair<AudioResourceId, string>> GameAudios { get; set; }
            = Array.Empty<KeyValuePair<AudioResourceId, string>>();

        /// <summary> The game's preset fonts, id and name: a text may use one directly. </summary>
        public IReadOnlyList<KeyValuePair<FontResourceId, string>> GameFonts { get; set; }
            = Array.Empty<KeyValuePair<FontResourceId, string>>();

        /// <summary> A preset's name as the AI reads it: the asset name without the ordinal its folder sorts
        /// by ("5_bong_001" is "bong_001"). </summary>
        public static string PresetName(string assetName)
        {
            if (string.IsNullOrEmpty(assetName)) return assetName;
            var digits = 0;
            while (digits < assetName.Length && char.IsDigit(assetName[digits])) digits++;
            return digits > 0 && digits < assetName.Length - 1 && assetName[digits] == '_'
                ? assetName.Substring(digits + 1)
                : assetName;
        }

        /// <summary> Whether <paramref name="text"/> names the preset, with its ordinal or without. </summary>
        public static bool IsPresetNamed(string assetName, string text)
            => string.Equals(assetName, text, StringComparison.OrdinalIgnoreCase)
               || string.Equals(PresetName(assetName), text, StringComparison.OrdinalIgnoreCase);

        /// <summary> Registers a level shape's mesh as it is defined; null outside the game, where a shape is
        /// data only. </summary>
        public RegistryManager Registry { get; set; }

        /// <summary> The object dictionary the batch writes to; set when the batch first runs. </summary>
        public IObjectScope Scope { get; private set; }

        public IObjectIdCounter Counter { get; private set; }

        /// <summary> The level's framerate. </summary>
        public int Framerate { get; private set; }

        /// <summary> How many creations the whole batch holds, so each one checks the id budget for the rest.
        /// </summary>
        public int PlannedCreates { get; set; }

        /// <summary> How many of them have been applied. </summary>
        public int AppliedCreates { get; set; }

        /// <summary> The step that failed, or -1. </summary>
        public int FailureIndex { get; private set; } = -1;

        /// <summary> Why it failed, or null. </summary>
        public string FailureReason { get; private set; }

        /// <summary> Each declared ref to the id its creation minted. </summary>
        public IReadOnlyDictionary<string, ObjectId> Created => _refs;

        /// <summary> Each declared ref of an audio track to the id its creation minted. </summary>
        public IReadOnlyDictionary<string, AudioId> CreatedAudio => _audioRefs;

        /// <summary> Each declared ref of a pack to the template it made. </summary>
        public IReadOnlyDictionary<string, PrefabId> CreatedPrefabs => _prefabRefs;

        /// <summary> Each declared ref of a <c>shapedef</c> to the level shape it names. </summary>
        public IReadOnlyDictionary<string, ShapeId> CreatedShapes => _shapeRefs;

        /// <summary> Each declared ref of a <c>theme</c> to the level theme it made. </summary>
        public IReadOnlyDictionary<string, ThemeId> CreatedThemes => _themeRefs;

        /// <summary> Clamps and legal oddities worth a sentence; never a failure. </summary>
        public IReadOnlyList<string> Warnings => _warnings;

        /// <summary> Every object a step wrote to, for the checks that run once the batch has
        /// landed. </summary>
        public IReadOnlyCollection<ObjectId> Touched => _touched;

        /// <summary> The <c>AgentHintKey</c>s the batch earned, each once. </summary>
        public IReadOnlyList<string> Hints => _hints;

        public void Bind(IObjectScope scope, IObjectIdCounter counter, int framerate)
        {
            Scope = scope;
            Counter = counter;
            Framerate = framerate;
        }

        public void Fail(int index, string reason)
        {
            FailureIndex = index;
            FailureReason = reason;
        }

        public void Warn(string message)
        {
            _warnings.Add(message);
            _warningSteps.Add(CurrentStep);
        }

        /// <summary> The step being prepared, -1 between steps; each warning remembers it. </summary>
        public int CurrentStep { get; set; } = -1;

        /// <summary> The step each of <see cref="Warnings"/> came from, -1 for a verdict on the whole batch.
        /// </summary>
        public IReadOnlyList<int> WarningSteps => _warningSteps;

        public void Touch(ObjectId id) => _touched.Add(id);

        /// <summary> Objects whose layer, parent or span a step set: the lanes the batch must keep apart.
        /// Creations count through <see cref="Created"/>. </summary>
        public IReadOnlyCollection<ObjectId> LaneMoved => _laneMoved;

        public void MarkLane(ObjectId id) => _laneMoved.Add(id);

        /// <summary> Level shapes a <c>delete</c> may have left drawn by nothing, each with its step; judged
        /// once the whole batch has run, so a later <c>shapedelete</c> is not warned about. </summary>
        public Dictionary<ShapeId, int> LeftShapes { get; } = new();

        public void Hint(string key)
        {
            if (!_hints.Contains(key)) _hints.Add(key);
        }

        /// <summary> Records what a creation made. False when the name is already taken. </summary>
        public bool TryDefineRef(string name, ObjectId id) => _refs.TryAdd(name, id);

        /// <summary> Records what an audio track creation made. False when the name is already taken. </summary>
        public bool TryDefineAudioRef(string name, AudioId id)
            => !_refs.ContainsKey(name) && _audioRefs.TryAdd(name, id);

        /// <summary> Records the template a pack made, beside the placement ref. </summary>
        public void DefinePrefab(string name, PrefabId id) => _prefabRefs[name] = id;

        /// <summary> Records the level shape a <c>shapedef</c> named. </summary>
        public void DefineShape(string name, ShapeId id) => _shapeRefs[name] = id;

        /// <summary> Records the level theme a <c>theme</c> op made. </summary>
        public void DefineTheme(string name, ThemeId id) => _themeRefs[name] = id;

        public bool TryResolveShapeRef(string name, out ShapeId id) => _shapeRefs.TryGetValue(name, out id);

        public bool TryResolveThemeRef(string name, out ThemeId id) => _themeRefs.TryGetValue(name, out id);

        public bool TryResolvePrefabRef(string name, out PrefabId id) => _prefabRefs.TryGetValue(name, out id);

        public bool IsRefDefined(string name) => _refs.ContainsKey(name) || _audioRefs.ContainsKey(name)
                                                 || _shapeRefs.ContainsKey(name) || _themeRefs.ContainsKey(name);

        /// <summary> An id the level has, or the object a ref named. </summary>
        public bool TryResolve(AgentObjectRef reference, out ObjectId id, out string error)
        {
            error = null;
            if (!reference.IsRef)
            {
                id = new ObjectId(reference.Id);
                return true;
            }

            if (_refs.TryGetValue(reference.Ref, out id)) return true;

            if (_audioRefs.ContainsKey(reference.Ref))
            {
                error = $"{reference.Ref} names an audio track, not an object.";
                return false;
            }

            error = $"{reference.Ref} names no object created earlier in this batch.";
            return false;
        }

        /// <summary> Resolves <paramref name="reference"/> and finds the object it names in the
        /// scope. </summary>
        public bool TryResolveObject(AgentObjectRef reference, out ObjectId id, out RectObject obj,
            out string error)
        {
            obj = null;
            if (!TryResolve(reference, out id, out error)) return false;

            // A template's own root is addressable inside it, as ObjectId.PrefabRoot.
            var isRoot = id == ObjectId.PrefabRoot && Scope is Prefab;
            if ((id.value < ObjectId.MinLevelValue && !isRoot) || !Scope.TryGetObject(id, out obj) || obj == null)
            {
                error = $"object {reference} does not exist.";
                obj = null;
                return false;
            }

            return true;
        }

        /// <summary> An audio track the AI named: an id, or a ref a <c>audiotrack</c> created earlier. </summary>
        public bool TryResolveAudio(AgentObjectRef reference, Level level, out AudioId id, out LevelTrack track,
            out string error)
        {
            track = null;
            error = null;
            id = AudioId.Null;
            if (reference.IsRef)
            {
                if (!_audioRefs.TryGetValue(reference.Ref, out id))
                {
                    error = _refs.ContainsKey(reference.Ref)
                        ? $"{reference.Ref} names an object, not an audio track."
                        : $"{reference.Ref} names no audio track created earlier in this batch.";
                    return false;
                }
            }
            else id = new AudioId(reference.Id);

            if (!level.Audio.Tracks.TryGetValue(id, out track) || track == null)
            {
                error = $"audio track {reference} does not exist.";
                return false;
            }

            return true;
        }

        /// <summary> A global frame as the keyframe frame local to the object's own span. </summary>
        public static int ToLocalFrame(RectObject owner, int globalFrame)
            => owner.Span.ToLocalFrame(globalFrame);

        /// <summary> A local keyframe frame as the global frame the AI reads. </summary>
        public static int ToGlobalFrame(RectObject owner, int localFrame)
            => owner.Span.ToGlobalFrame(localFrame);
    }
}
