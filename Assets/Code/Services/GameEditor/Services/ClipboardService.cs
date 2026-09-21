using System;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Audio;
using BH.GameEditor.Services;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Clipboard;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Shared.Localization;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using VContainer.Unity;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Wires the Copy/Paste/Duplicate keybindings and the toolbar's own buttons to whichever
    /// timeline is currently active. Each timeline gets its own buffer, all of them living in one
    /// <see cref="ClipboardData"/> - see <see cref="ClipboardDomainPolicy"/> for why routing is by
    /// active tab rather than by a Delete-style priority chain.
    ///
    /// Buffers are session state, not level state: <see cref="PlayerService.LevelInitialized"/>
    /// clears them, because every id, resource reference and frame number in them is answered by the
    /// level that was open when they were filled.
    /// </summary>
    public class ClipboardService : IInitializable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly EditorPanelsService _panels;
        private readonly SelectionService _objectSelection;
        private readonly KeySelectionService _keySelection;
        private readonly AudioSelectionService _audioSelection;
        private readonly PrefabModeService _prefabModeService;
        private readonly PrefabTimelineView _prefabTimeline;
        private readonly PlayerService _playerService;
        private readonly PlayData _playData;
        private readonly GameData _gameData;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly ExpansionService _expansions;
        private readonly ScreenPanel _panel;
        private readonly UserLogger _logger;
        private readonly ILocalizedText _text;

        private readonly ClipboardData _buffer = new();

        // Rebuilt per paste rather than borrowed from LevelTimelineView, which holds the same set
        // for its own rebuild: a service reaching into a view's private state answers nothing when
        // that view has never drawn, and a paste is reachable from a shortcut with the timeline tab
        // closed. The walk is capped by LevelRules.MaxObjectDepth per object - see
        // TimelineCollapseRules on why it is not memoized.
        private readonly HashSet<ObjectId> _hiddenLayerOwners = new();
        private readonly Subject<Unit> _changed = new();
        private readonly Subject<ClipboardReport> _reported = new();
        private readonly CompositeDisposable _disposables = new(4);

        private bool _reportedProblem;

        /// <summary> The live buffer set - read-only to everything but this service. </summary>
        public ClipboardData Buffer => _buffer;

        /// <summary> Fires once per real mutation of any buffer, for status buttons and the modal. </summary>
        public IObservable<Unit> Changed => _changed;

        /// <summary> One human-readable outcome per operation - what the clipboard modal displays. </summary>
        public IObservable<ClipboardReport> Reported => _reported;

        /// <summary> Which domain the active tab PASTES into right now. </summary>
        public ClipboardDomain ActiveDomain => EditorInputRoles.ResolveClipboardDomain(_panels.BottomTab.Value);

        // A copy has a source and the selection is it, so this is resolved from every selection at
        // once with the active tab only breaking the tie - see EditorInputRoles.ResolveCopyDomain
        // for why the two shortcuts are routed differently at all.

        /// <summary> Which domain a Copy or a Duplicate acts on right now. </summary>
        public ClipboardDomain CopyDomain => EditorInputRoles.ResolveCopyDomain(ActiveDomain,
            HasSelectedKeys(false), HasSelectedKeys(true), _prefabModeService.IsActive,
            _objectSelection.SelectedCount > 0, _audioSelection.SelectedCount > 0);

        public ClipboardService(KeybindingsService keybindings, EditorPanelsService panels,
            SelectionService objectSelection, KeySelectionService keySelection,
            AudioSelectionService audioSelection, PrefabModeService prefabModeService,
            PrefabTimelineView prefabTimeline, PlayerService playerService, PlayData playData,
            GameData gameData, LevelEditor editor, OperationPool operationPool,
            ExpansionService expansions, ScreenPanel panel, UserLogger logger, ILocalizedText text)
        {
            _keybindings = keybindings;
            _panels = panels;
            _objectSelection = objectSelection;
            _keySelection = keySelection;
            _audioSelection = audioSelection;
            _prefabModeService = prefabModeService;
            _prefabTimeline = prefabTimeline;
            _playerService = playerService;
            _playData = playData;
            _gameData = gameData;
            _editor = editor;
            _operationPool = operationPool;
            _expansions = expansions;
            _panel = panel;
            _logger = logger;
            _text = text;
        }

        public void Initialize()
        {
            _keybindings.On(ShortcutId.EditorCopy).Subscribe(_ => OnCopyPerformed()).AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorPaste).Subscribe(_ => OnPastePerformed()).AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorDuplicate).Subscribe(_ => OnDuplicatePerformed()).AddTo(_disposables);
            _playerService.LevelInitialized.Subscribe(_ => ClearBuffers()).AddTo(_disposables);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _changed.Dispose();
            _reported.Dispose();
        }

        // One place turns an outcome into a sentence, so the modal and the editor console can never
        // disagree about what happened. Only problems reach UserLogger: an ordinary Ctrl+C succeeding
        // is not console-worthy, but it IS what the modal exists to show.
        //
        // Within ONE operation a problem outranks the summary that follows it: a paste that placed
        // most of its keyframes and skipped three is a partial success, and "Pasted into Local."
        // arriving last would bury the only half the author needs to act on.
        private void Report(string text, bool isError)
        {
            if (isError)
            {
                _logger.Warn(text);
                _reportedProblem = true;
            }

            _reported.OnNext(new ClipboardReport(text, isError));
        }

        private void BeginOperation() => _reportedProblem = false;

        private void ReportOutcome(string text, bool isError)
        {
            if (_reportedProblem) return;
            Report(text, isError);
        }

        // The clipboard shortcuts are polled against the keyboard rather than routed through UI
        // Toolkit focus - without this guard, copying a few characters out of an object's Name field
        // would copy the object too, and pasting into it would paste objects behind the field the
        // author is typing in.
        private void OnCopyPerformed()
        {
            if (!CanReachLevel(EditorShortcut.Copy)) return;
            Copy();
        }

        private void OnPastePerformed()
        {
            if (!CanReachLevel(EditorShortcut.Paste)) return;
            Paste();
        }

        private void OnDuplicatePerformed()
        {
            if (!CanReachLevel(EditorShortcut.Duplicate)) return;
            Duplicate();
        }

        private bool CanReachLevel(EditorShortcut shortcut)
        {
            if (_gameData.Level == null) return false;
            return EditorInputRoles.ResolveShortcut(shortcut, UIFocusUtils.IsEditingText(_panel.Root));
        }

        #region Public surface

        /// <summary> Whether anything selected anywhere is worth copying. </summary>
        public bool CanCopy => CopyDomain != ClipboardDomain.None;

        /// <summary> Whether the active timeline's own buffer holds something to paste. </summary>
        public bool CanPaste => ClipboardDomainPolicy.HasContent(_buffer, ActiveDomain);

        /// <summary> Whether any buffer at all holds something - what the modal's Clear/Copy act on. </summary>
        public bool HasAnyContent => _buffer.Content != ClipboardContent.None;

        public bool Copy()
        {
            BeginOperation();
            var domain = CopyDomain;
            var copied = domain switch
            {
                ClipboardDomain.Objects => CopyObjects(),
                ClipboardDomain.PrefabObjects => CopyPrefabObjects(),
                ClipboardDomain.LocalKeys => CopyLocalKeys(),
                ClipboardDomain.EventKeys => CopyEventKeys(),
                ClipboardDomain.AudioTracks => CopyAudioTracks(),
                _ => false,
            };

            if (copied)
            {
                _changed.OnNext(Unit.Default);
                ReportOutcome(_text.Get("editor_clipboard_copied", Describe(domain), Name(domain)), false);
            }
            else
            {
                ReportOutcome(domain == ClipboardDomain.None
                    ? _text.Get("editor_clipboard_copy-nothing-selected")
                    : _text.Get("editor_clipboard_copy-nothing", Name(domain)), true);
            }

            return copied;
        }

        public bool Paste()
        {
            BeginOperation();
            var domain = ActiveDomain;
            var pasted = domain switch
            {
                ClipboardDomain.Objects => PasteObjects(_buffer.Objects, domain),
                ClipboardDomain.PrefabObjects => PasteObjects(_buffer.PrefabObjects, domain),
                ClipboardDomain.LocalKeys => PasteLocalKeys(_buffer.KeyObjects, _buffer.KeyTracks),
                ClipboardDomain.EventKeys => PasteEventKeys(_buffer),
                ClipboardDomain.AudioTracks => PasteAudioTracks(_buffer.AudioTracks),
                _ => false,
            };

            if (pasted) ReportOutcome(_text.Get("editor_clipboard_pasted", Name(domain)), false);
            else if (!CanPaste) ReportOutcome(_text.Get("editor_clipboard_buffer-empty", Name(domain)), true);
            else ReportOutcome(_text.Get("editor_clipboard_paste-failed", Name(domain)), true);
            return pasted;
        }

        // The tab's own name, and the count phrase beside it, both come from the table: a report
        // reads as one sentence, so half of it in English would be worse than none of it.
        private string Name(ClipboardDomain domain) => _text.Get(domain switch
        {
            ClipboardDomain.Objects => "editor_clipboard_domain_level",
            ClipboardDomain.PrefabObjects => "editor_clipboard_domain_prefab",
            ClipboardDomain.LocalKeys => "editor_clipboard_domain_local",
            ClipboardDomain.AudioTracks => "editor_clipboard_domain_audio",
            ClipboardDomain.EventKeys => "editor_clipboard_domain_events",
            _ => "editor_clipboard_domain_none",
        });

        // Counted through Smart Format rather than by "n" plus a noun: Russian needs three forms of
        // every one of these nouns, which no amount of string concatenation gets right.
        private string Describe(ClipboardDomain domain)
            => _text.Get(domain switch
            {
                ClipboardDomain.Objects or ClipboardDomain.PrefabObjects
                    => "editor_clipboard_count_object",
                ClipboardDomain.AudioTracks => "editor_clipboard_count_track",
                _ => "editor_clipboard_count_keyframe",
            }, ClipboardDomainPolicy.CountOf(_buffer, domain));

        // Duplicate deliberately does NOT write to any buffer: it is a copy and a paste of the same
        // snapshot, and clobbering what the author copied earlier is exactly the surprise every
        // other editor avoids by keeping the two apart.
        public bool Duplicate()
        {
            BeginOperation();
            var domain = CopyDomain;
            var duplicated = DuplicateImpl(domain);

            if (duplicated) ReportOutcome(_text.Get("editor_clipboard_duplicated", Name(domain)), false);
            else
                ReportOutcome(domain == ClipboardDomain.None
                    ? _text.Get("editor_clipboard_duplicate-nothing-selected")
                    : _text.Get("editor_clipboard_duplicate-nothing", Name(domain)), true);
            return duplicated;
        }

        private bool DuplicateImpl(ClipboardDomain domain)
        {
            switch (domain)
            {
                case ClipboardDomain.Objects:
                    return PasteObjects(CollectSelectedObjects(keepParents: true), domain);
                case ClipboardDomain.PrefabObjects:
                    return PasteObjects(CollectSelectedPrefabObjects(keepParents: true), domain);
                case ClipboardDomain.AudioTracks:
                    return PasteAudioTracks(CollectSelectedAudioTracks());
                case ClipboardDomain.LocalKeys:
                {
                    var scratch = new ClipboardData();
                    return CollectSelectedKeys(scratch, false)
                           && PasteLocalKeys(scratch.KeyObjects, scratch.KeyTracks);
                }
                case ClipboardDomain.EventKeys:
                {
                    var scratch = new ClipboardData();
                    return CollectSelectedKeys(scratch, true) && PasteEventKeys(scratch);
                }
                default:
                    return false;
            }
        }

        // There is deliberately NO "paste every buffer at once". An import used to also apply itself,
        // and that took a decision away from the author: where each section lands depends on the
        // playhead and the active scope, so it wrote into the level at whatever moment a button in a
        // settings-shaped modal was pressed - and inside Prefab Mode half the sections could not
        // legally land at all (one group pins one IObjectScope, see EditorExtensions.PinScope).
        // Deserializing fills the buffers; Ctrl+V on the timeline the author chose does the rest.

        /// <summary> Empties every buffer at once - the modal's only destructive action. </summary>
        public void ClearAll()
        {
            BeginOperation();
            var hadContent = ClearBuffers();
            ReportOutcome(_text.Get(hadContent
                ? "editor_clipboard_cleared"
                : "editor_clipboard_already-empty"), false);
        }

        // The silent form, so the level-reload clear does not report an outcome nobody asked for.
        private bool ClearBuffers()
        {
            if (_buffer.Content == ClipboardContent.None) return false;

            _buffer.Reset();
            _changed.OnNext(Unit.Default);
            return true;
        }

        /// <summary> Replaces every buffer with an imported set - see ClipboardView's paste. </summary>
        public void ReplaceAll(ClipboardData imported)
        {
            _buffer.Reset();
            if (imported != null)
            {
                foreach (var pair in imported.Objects) _buffer.Objects[pair.Key] = pair.Value;
                foreach (var pair in imported.PrefabObjects) _buffer.PrefabObjects[pair.Key] = pair.Value;
                foreach (var pair in imported.KeyObjects) _buffer.KeyObjects[pair.Key] = pair.Value;
                foreach (var pair in imported.KeyTracks) _buffer.KeyTracks[pair.Key] = pair.Value;
                foreach (var pair in imported.AudioTracks) _buffer.AudioTracks[pair.Key] = pair.Value;
                _buffer.GameKeys = imported.GameKeys;
                _buffer.CameraKeys = imported.CameraKeys;
                _buffer.PostProcessingKeys = imported.PostProcessingKeys;
                _buffer.PlayerKeys = imported.PlayerKeys;
                _buffer.Content = imported.Content;
            }

            _changed.OnNext(Unit.Default);
        }

        #endregion

        #region Objects (Level / Prefab timelines)

        private bool CopyObjects()
        {
            var collected = CollectSelectedObjects();
            if (collected == null) return false;

            _buffer.Objects.Clear();
            foreach (var pair in collected) _buffer.Objects.Add(pair.Key, pair.Value);
            _buffer.Content |= ClipboardContent.Objects;
            return true;
        }

        private bool CopyPrefabObjects()
        {
            var collected = CollectSelectedPrefabObjects();
            if (collected == null) return false;

            _buffer.PrefabObjects.Clear();
            foreach (var pair in collected) _buffer.PrefabObjects.Add(pair.Key, pair.Value);
            _buffer.Content |= ClipboardContent.PrefabObjects;
            return true;
        }

        // keepParents is what separates the two callers. A COPY fills a buffer that may be pasted
        // anywhere - another scope, a template, an imported clipboard whose ids belong to a level
        // that is not even open - so its roots go in parentless. A DUPLICATE is the same object
        // beside itself and has to stay in the hierarchy the author is looking at; a copy torn out
        // to the top level reads a different transform, layer and lifetime than the original. See
        // ObjectSubtreeUtils.CollectKeepingParents for the whole statement of it.
        private Dictionary<ObjectId, RectObject> CollectSelectedObjects(bool keepParents = false)
        {
            if (_objectSelection.SelectedCount == 0) return null;

            using var ids = _objectSelection.SelectedIds.ToNativeArray(Allocator.Temp);
            var roots = new List<ObjectId>(ids.Length);
            foreach (var id in ids) roots.Add(id);

            var collected = Collect(roots, keepParents);
            return collected.Count == 0 ? null : collected;
        }

        // The template's ROOT is skipped rather than refused: it is a FIELD of the template and
        // never an entry in Objects, so Collect would drop it anyway - filtering here is what keeps
        // "the root plus two objects" a copy of the two rather than an empty buffer.
        private Dictionary<ObjectId, RectObject> CollectSelectedPrefabObjects(bool keepParents = false)
        {
            if (!_prefabModeService.IsActive) return null;
            if (_objectSelection.SelectedCount == 0) return null;

            var roots = new List<ObjectId>(_objectSelection.SelectedCount);
            foreach (var objectId in _objectSelection.SelectedIds)
                if (objectId != ObjectId.PrefabRoot)
                    roots.Add(objectId);
            if (roots.Count == 0) return null;

            var collected = Collect(roots, keepParents);
            return collected.Count == 0 ? null : collected;
        }

        private Dictionary<ObjectId, RectObject> Collect(IEnumerable<ObjectId> roots, bool keepParents)
            => keepParents
                ? ObjectSubtreeUtils.CollectKeepingParents(_gameData.ActiveObjectScope, roots)
                : ObjectSubtreeUtils.Collect(_gameData.ActiveObjectScope, roots);

        // The Null here is the FALLBACK parent, not an override: it is what a root with no parent
        // reference of its own takes. Parenting to whatever happens to be SELECTED is what this
        // refuses, the same call a generator run makes and for the same reason - a copy that
        // silently inherits a transform, a layer and a lifetime from an unrelated object reads as
        // the paste having produced the wrong thing. A duplicate's roots carry their own parent
        // instead (CollectSelectedObjects' keepParents), and that is not an unrelated object: it is
        // the one the original hangs off. Where it lands in TIME is the playhead's business, and
        // that is the one thing the author did point at.
        private bool PasteObjects(IReadOnlyDictionary<ObjectId, RectObject> source, ClipboardDomain domain)
        {
            if (source == null || source.Count == 0) return false;

            var targetFrame = EditorFrameUtils.GetActiveFrame(_panels, _prefabModeService, _playData);

            // A LANE HIDDEN BY A FOLD COUNTS AS FREE, exactly as it does for a create - the paste
            // used to answer about the whole scope, so a folded subtree was a block of occupied
            // lanes the author cannot see and the copy climbed over all of them. ExpansionService
            // .Timeline already resolves off GameData.ActivePrefabId, so Prefab Mode gets the
            // template's own fold state with no branch here.
            TimelineCollapseRules.CollectHidden(_gameData.ActiveObjectScope,
                _expansions.Timeline, _hiddenLayerOwners);

            var operation = _operationPool.Get<OpLevelPasteObjects>();
            operation.Init(source, targetFrame, ObjectId.Null, _hiddenLayerOwners);

            // Prefab Mode never shares SelectionService (see PrefabTimelineView's header comment),
            // so the two halves select through different mechanisms - the level's through the undo
            // step itself, the template's through the prefab timeline's own local highlight. The
            // domain is an ARGUMENT rather than ActiveDomain because a Duplicate resolves it from
            // the selection: it can be PrefabObjects while another tab is the active one.
            if (domain == ClipboardDomain.PrefabObjects)
            {
                _editor.Execute(operation, _gameData);

                var pastedRoots = CollectCreatedRoots(operation);
                if (pastedRoots.Count > 0) _prefabTimeline.SelectObject(pastedRoots[0]);
                return pastedRoots.Count > 0;
            }

            List<ObjectId> roots = null;
            _editor.ExecuteAndSelect(operation, _gameData, _objectSelection,
                () => roots = CollectCreatedRoots(operation));
            return roots is { Count: > 0 };
        }


        // "Root" here means root OF THIS PASTE, and asking whether the parent is set at all is not
        // that test any more: a duplicate keeps each root under the parent it was copied from, so
        // every object it created has a valid parent and the old form returned nothing - an empty
        // selection AND a "nothing to duplicate" report over an edit that had already landed.
        private static List<ObjectId> CollectCreatedRoots(OpLevelPasteObjects operation)
        {
            var roots = new List<ObjectId>();
            if (operation.Created is not { } objects) return roots;

            var created = new HashSet<ObjectId>();
            for (var i = 0; i < objects.Count; i++) created.Add(objects[i].ObjectId);

            for (var i = 0; i < objects.Count; i++)
            {
                // Roots alone: selecting a whole subtree would make the next drag move every child
                // by its parent's delta on top of its own.
                if (created.Contains(objects[i].ParentObjectId)) continue;
                roots.Add(objects[i].ObjectId);
            }

            return roots;
        }

        #endregion

        #region Keyframes (Local / Events timelines)

        private bool HasSelectedKeys(bool eventKeys)
        {
            if (_keySelection.SelectedCount == 0) return false;
            foreach (var key in _keySelection.SelectedKeys)
            {
                if (key.IsEventKey == eventKeys) return true;
            }

            return false;
        }

        private bool CopyLocalKeys()
        {
            _buffer.KeyObjects.Clear();
            _buffer.KeyTracks.Clear();
            _buffer.Content &= ~(ClipboardContent.ObjectKeys | ClipboardContent.AudioKeys);

            return CollectSelectedKeys(_buffer, false);
        }

        private bool CopyEventKeys()
        {
            _buffer.GameKeys.Reset();
            _buffer.CameraKeys.Reset();
            _buffer.PostProcessingKeys.Reset();
            _buffer.PlayerKeys.Reset();
            _buffer.Content &= ~ClipboardContent.EventKeys;

            return CollectSelectedKeys(_buffer, true);
        }

        // A copied keyframe travels inside a STRIPPED COPY of its owner rather than as a standalone
        // record, because "which track is this" has no representation in the format other than which
        // property of which object the list hangs off. The carrier also keeps the owner's own id, so
        // a paste knows where to put the keyframes back.
        private bool CollectSelectedKeys(ClipboardData target, bool eventKeys)
        {
            if (_keySelection.SelectedCount == 0) return false;

            var scope = _gameData.ActiveObjectScope;
            var collected = false;

            foreach (var key in _keySelection.SelectedKeys)
            {
                if (key.IsEventKey != eventKeys) continue;
                var track = (KeyTrack)key.Track;

                if (key.IsEventKey)
                {
                    var source = EventTracks.Get(track, _gameData.Level.Game.Events,
                        _gameData.Level.Game.CameraEvents, _gameData.Level.Game.PostProcessingEvents,
                        _gameData.Level.Game.PlayerEvents);
                    if (!source.IsValid || source.Find(key.Frame) is not { } keyframe) continue;

                    var destination = EventTracks.Get(track, target.GameKeys, target.CameraKeys,
                        target.PostProcessingKeys, target.PlayerKeys);
                    if (!destination.IsValid) continue;

                    destination.Add(CloneKeyframe(keyframe));
                    target.Content |= ClipboardContent.EventKeys;
                    collected = true;
                    continue;
                }

                if (key.IsAudioKey)
                {
                    if (!_gameData.Level.Audio.Tracks.TryGetValue(key.AsAudioId, out var levelTrack)) continue;

                    var source = LocalTracks.Get(levelTrack, track);
                    if (!source.IsValid || source.Find(key.Frame) is not { } keyframe) continue;

                    var carrier = GetOrCreateCarrier(target.KeyTracks, key.AsAudioId, levelTrack);
                    var destination = LocalTracks.Get(carrier, track);
                    if (!destination.IsValid) continue;

                    destination.Add(CloneKeyframe(keyframe));
                    target.Content |= ClipboardContent.AudioKeys;
                    collected = true;
                    continue;
                }

                if (!scope.Objects.TryGetValue(key.AsObjectId, out var obj)) continue;

                var objectSource = LocalTracks.Get(obj, track);
                if (!objectSource.IsValid || objectSource.Find(key.Frame) is not { } objectKeyframe) continue;

                var objectCarrier = GetOrCreateCarrier(target.KeyObjects, key.AsObjectId, obj);
                var objectDestination = LocalTracks.Get(objectCarrier, track);
                if (!objectDestination.IsValid) continue;

                objectDestination.Add(CloneKeyframe(objectKeyframe));
                target.Content |= ClipboardContent.ObjectKeys;
                collected = true;
            }

            return collected;
        }

        private static RectObject GetOrCreateCarrier(IDictionary<ObjectId, RectObject> carriers,
            ObjectId objectId, RectObject source)
        {
            if (carriers.TryGetValue(objectId, out var existing)) return existing;

            var carrier = source.Copy();
            foreach (var track in LocalTracks.Of(carrier)) track.Clear();
            carriers[objectId] = carrier;
            return carrier;
        }

        private static LevelTrack GetOrCreateCarrier(IDictionary<AudioId, LevelTrack> carriers,
            AudioId audioId, LevelTrack source)
        {
            if (carriers.TryGetValue(audioId, out var existing)) return existing;

            var carrier = source.Copy();
            foreach (var track in LocalTracks.Of(carrier)) track.Clear();
            carriers[audioId] = carrier;
            return carrier;
        }

        private static IFrame CloneKeyframe(IFrame keyframe) => (IFrame)((ICloneable)keyframe).Clone();

        private bool PasteLocalKeys(IReadOnlyDictionary<ObjectId, RectObject> keyObjects,
            IReadOnlyDictionary<AudioId, LevelTrack> keyTracks)
        {
            using var group = _editor.BeginGroup(_operationPool, _gameData, "op_level_paste_keys");
            if (!FillPasteLocalKeys(group, keyObjects, keyTracks)) return false;
            return group.Commit();
        }

        private bool PasteEventKeys(ClipboardData source)
        {
            using var group = _editor.BeginGroup(_operationPool, _gameData, "op_level_paste_keys");
            if (!FillPasteEventKeys(group, source)) return false;
            return group.Commit();
        }

        // A keyframe's Frame is LOCAL to its owner's span, while the playhead is a level-global
        // number, so the target is converted per owner. That also means several owners each align
        // their own earliest keyframe onto the playhead rather than preserving the offsets BETWEEN
        // owners - which is the honest reading of "paste here" when the owners' spans start at
        // different places, and the ordinary case is one owner anyway (LocalTimelineView binds
        // exactly one object or one audio track at a time).
        private bool FillPasteLocalKeys(GroupBuilder group, IReadOnlyDictionary<ObjectId, RectObject> keyObjects,
            IReadOnlyDictionary<AudioId, LevelTrack> keyTracks)
        {
            var scope = _gameData.ActiveObjectScope;
            var globalFrame = _playData.frameLevel;
            var filled = false;
            var skipped = 0;

            if (keyObjects != null)
            {
                foreach (var pair in keyObjects)
                {
                    if (!scope.Objects.TryGetValue(pair.Key, out var target))
                    {
                        skipped++;
                        continue;
                    }

                    var offset = ToLocalFrame(target.Span, globalFrame) - GetMinFrame(LocalTracks.Of(pair.Value));
                    foreach (var track in LocalTracks.Of(pair.Value))
                    {
                        var targetTrack = LocalTracks.Get(target, track.Track);
                        if (!targetTrack.IsValid)
                        {
                            skipped += track.Count;
                            continue;
                        }

                        for (var i = 0; i < track.Count; i++)
                        {
                            var keyframe = track.At(i);
                            var frame = keyframe.Frame + offset;
                            if (!CanPlaceKeyframe(targetTrack, frame, target.Span.FrameDuration))
                            {
                                skipped++;
                                continue;
                            }

                            var structural = (IKeyframeOperation)group.Add(
                                KeyOperationTypes.GetStructural(track.Track, target));
                            structural.InitAdd(pair.Key, frame);

                            var value = (IKeyframeValueOperation)group.Add(
                                KeyOperationTypes.GetValue(track.Track, target));
                            value.Init(pair.Key, frame, (IKeyframe)WithFrame(CloneKeyframe(keyframe), frame));
                            filled = true;
                        }
                    }
                }
            }

            if (keyTracks != null)
            {
                foreach (var pair in keyTracks)
                {
                    if (!_gameData.Level.Audio.Tracks.TryGetValue(pair.Key, out var target))
                    {
                        skipped++;
                        continue;
                    }

                    var offset = ToLocalFrame(target.Span, globalFrame) - GetMinFrame(LocalTracks.Of(pair.Value));
                    foreach (var track in LocalTracks.Of(pair.Value))
                    {
                        var targetTrack = LocalTracks.Get(target, track.Track);
                        if (!targetTrack.IsValid)
                        {
                            skipped += track.Count;
                            continue;
                        }

                        for (var i = 0; i < track.Count; i++)
                        {
                            var keyframe = track.At(i);
                            var frame = keyframe.Frame + offset;
                            if (!CanPlaceKeyframe(targetTrack, frame, target.Span.FrameDuration))
                            {
                                skipped++;
                                continue;
                            }

                            var structural = (IAudioKeyframeOperation)group.Add(
                                AudioKeyOperationTypes.GetStructural(track.Track));
                            structural.InitAdd(pair.Key, frame);

                            var value = (IAudioKeyframeValueOperation)group.Add(
                                AudioKeyOperationTypes.GetValue(track.Track));
                            value.Init(pair.Key, frame, (IKeyframe)WithFrame(CloneKeyframe(keyframe), frame));
                            filled = true;
                        }
                    }
                }
            }

            ReportSkipped(skipped);
            return filled;
        }

        // Event tracks are level-global, so there is one owner, one span - the level's own - and
        // therefore one shared offset across every track, which is what keeps a copied camera move
        // and the post-processing pulse that went with it landing the same distance apart.
        private bool FillPasteEventKeys(GroupBuilder group, ClipboardData source)
        {
            if (source == null) return false;

            var tracks = EventTracks.Of(source.GameKeys, source.CameraKeys,
                source.PostProcessingKeys, source.PlayerKeys);

            var minFrame = int.MaxValue;
            foreach (var track in tracks)
            {
                for (var i = 0; i < track.Count; i++)
                    minFrame = Math.Min(minFrame, track.At(i).Frame);
            }

            if (minFrame == int.MaxValue) return false;

            var offset = _playData.frameLevel - minFrame;
            var frameDuration = _gameData.Level.Settings.FrameDuration;
            var filled = false;
            var skipped = 0;

            foreach (var track in tracks)
            {
                var targetTrack = EventTracks.Get(track.Track, _gameData.Level.Game.Events,
                    _gameData.Level.Game.CameraEvents, _gameData.Level.Game.PostProcessingEvents,
                    _gameData.Level.Game.PlayerEvents);
                if (!targetTrack.IsValid)
                {
                    skipped += track.Count;
                    continue;
                }

                for (var i = 0; i < track.Count; i++)
                {
                    var keyframe = track.At(i);
                    var frame = keyframe.Frame + offset;
                    if (!CanPlaceEventKeyframe(targetTrack, frame, frameDuration))
                    {
                        skipped++;
                        continue;
                    }

                    var structural = (ILevelKeyframeOperation)group.Add(
                        LevelKeyOperationTypes.GetStructural(track.Track));
                    structural.InitAdd(frame);

                    var value = (ILevelKeyframeValueOperation)group.Add(
                        LevelKeyValueOperationTypes.GetValue(track.Track));
                    value.Init(frame, WithFrame(CloneKeyframe(keyframe), frame));
                    filled = true;
                }
            }

            ReportSkipped(skipped);
            return filled;
        }

        private static int GetMinFrame(IEnumerable<LocalTracks.LocalTrack> tracks)
        {
            var min = int.MaxValue;
            foreach (var track in tracks)
            {
                for (var i = 0; i < track.Count; i++)
                    min = Math.Min(min, track.At(i).Frame);
            }

            return min == int.MaxValue ? FrameRules.MinFrame : min;
        }

        private static int ToLocalFrame(FrameSpan span, int globalFrame)
        {
            var clamped = math.max(globalFrame, span.StartFrame);
            return math.clamp(span.ToLocalFrame(clamped), FrameRules.MinFrame, FrameRules.LastFrameOf(span.FrameDuration));
        }

        // Two ways a keyframe cannot land, both silent per keyframe and reported once at the end:
        // outside the owner's own timeline, or on a frame the track already uses (Frame is unique per
        // track - RuleCollectionUnique - so adding a second one would collapse them and drop all but
        // one).
        //
        // The first of those is THIS SURFACE's rule, not the format's. RuleLevelFrame bounds a frame
        // on the left only - a level's end moves, so content past it is legal and waiting - while a
        // paste that silently scattered keys beyond the timeline the author is looking at would be
        // a paste they cannot see. Landing them is the editor's decision to make; validating them
        // is not.
        private static bool CanPlaceKeyframe(LocalTracks.LocalTrack track, int frame, int frameDuration)
            => frame >= FrameRules.MinFrame && frame <= FrameRules.LastFrameOf(frameDuration)
               && track.Find(frame) == null;

        private static bool CanPlaceEventKeyframe(EventTracks.EventTrack track, int frame, int frameDuration)
            => frame >= FrameRules.MinFrame && frame <= FrameRules.LastFrameOf(frameDuration)
               && track.Find(frame) == null;

        private static IFrame WithFrame(IFrame keyframe, int frame)
        {
            keyframe.Frame = frame;
            return keyframe;
        }

        private void ReportSkipped(int skipped)
        {
            if (skipped <= 0) return;
            Report(_text.Get("editor_clipboard_keys-skipped", skipped), true);
        }

        #endregion

        #region Audio tracks (Audio timeline)

        private bool CopyAudioTracks()
        {
            var collected = CollectSelectedAudioTracks();
            if (collected == null) return false;

            _buffer.AudioTracks.Clear();
            foreach (var pair in collected) _buffer.AudioTracks.Add(pair.Key, pair.Value);
            _buffer.Content |= ClipboardContent.AudioTracks;
            return true;
        }

        private Dictionary<AudioId, LevelTrack> CollectSelectedAudioTracks()
        {
            if (_audioSelection.SelectedCount == 0) return null;

            var collected = new Dictionary<AudioId, LevelTrack>();
            foreach (var audioId in _audioSelection.SelectedIds)
            {
                if (!_gameData.Level.Audio.Tracks.TryGetValue(audioId, out var track)) continue;
                collected[audioId] = track.Copy();
            }

            return collected.Count == 0 ? null : collected;
        }

        private bool PasteAudioTracks(IReadOnlyDictionary<AudioId, LevelTrack> source)
        {
            using var group = _editor.BeginGroup(_operationPool, _gameData, "op_level_paste_audio_track");
            if (!FillPasteAudioTracks(group, source)) return false;
            return group.Commit();
        }

        private bool FillPasteAudioTracks(GroupBuilder group, IReadOnlyDictionary<AudioId, LevelTrack> source)
        {
            if (source == null || source.Count == 0) return false;

            var minStart = int.MaxValue;
            foreach (var pair in source) minStart = Math.Min(minStart, pair.Value.Span.StartFrame);

            var offset = _playData.frameLevel - minStart;
            foreach (var pair in source)
                group.Add<OpLevelPasteAudioTrack>().Init(pair.Value, offset);

            return true;
        }

        #endregion
    }
}