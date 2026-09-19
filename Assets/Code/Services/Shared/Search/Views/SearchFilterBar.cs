using System;
using System.Collections.Generic;
using BH.Services.Shared.Search.Models;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.Shared.Search.Views
{
    // Three filter groups, and they are three because they answer three different questions rather
    // than because they looked tidy split up. They sit in the order those questions are asked:
    //
    // - KIND ("what am I looking for") is a plain two-state toggle per chip. Every kind starts ON, so
    //   an author narrows by switching things OFF, which is how they think about a list they can
    //   already see - "not the effects" rather than "rects and shapes and texts and prefabs".
    // - ORIGIN ("whose is it") is the same two-state toggle, for the same reason: a picker opens on
    //   both tiers and the author narrows to one of them.
    // - TAGS ("what state is it in") are three-state: OFF, REQUIRE, EXCLUDE. Two would make "hide what
    //   is inactive" unreachable, and that is the more common of the two questions.
    //
    // THE CHIPS ARE BUILT PER OPENING, not in the constructor, and that is what replaced the old
    // SetDomainsVisible: a surface says which chips its question even has (Configure), instead of the
    // bar drawing every chip it knows while each surface hides what does not apply. A tag no provider
    // ever sets is then simply not offered anywhere - a filter that can only ever return nothing
    // teaches the author that the search is broken.
    //
    // A DOMAIN GROUP USED TO LIVE HERE and is gone with the prefixes it wrote: which half of the
    // editor is being searched is now which button opened the palette.
    //
    // THE ORIGIN GROUP HIDES ITSELF BELOW TWO CHIPS, which is what lets every picker ask for it
    // without every picker showing it: a prefab is always the level's and an ease always the game's,
    // so one chip there would be a control that can only ever empty the list - the same rule that
    // keeps a tag no provider sets off every surface, and the same call a Selection-only timeline
    // makes when it draws no tool buttons at all.

    /// <summary> Content-kind and tag filters as one row of buttons, built per opening. </summary>
    public class SearchFilterBar : VisualElement
    {
        public const string UssClassName = "search-filters";
        public const string ChipUssClassName = "search-filter";
        public const string RequireUssClassName = "search-filter--require";
        public const string ExcludeUssClassName = "search-filter--exclude";
        public const string GroupUssClassName = "search-filter-group";

        private enum State
        {
            Off,
            Require,
            Exclude
        }

        private readonly struct KindChip
        {
            public readonly SearchContentKind Kind;
            public readonly Button Button;

            public KindChip(SearchContentKind kind, Button button)
            {
                Kind = kind;
                Button = button;
            }
        }

        private readonly struct OriginChip
        {
            public readonly SearchOrigin Origin;
            public readonly Button Button;

            public OriginChip(SearchOrigin origin, Button button)
            {
                Origin = origin;
                Button = button;
            }
        }

        private readonly struct TagChip
        {
            public readonly SearchTag Tag;
            public readonly Button Button;

            public TagChip(SearchTag tag, Button button)
            {
                Tag = tag;
                Button = button;
            }
        }

        // The order kinds are offered in, which is the order the object types are declared in plus the
        // one thing that is not an object. Read from here rather than from Enum.GetValues so a member
        // added to the enum for another purpose does not silently become a chip.
        private static readonly SearchContentKind[] KindOrder =
        {
            SearchContentKind.Rect,
            SearchContentKind.Shape,
            SearchContentKind.Text,
            SearchContentKind.Effect,
            SearchContentKind.Prefab,
            SearchContentKind.AudioTrack,
        };

        // The game's own tier first, which is the order every resource domain collects in.
        private static readonly SearchOrigin[] OriginOrder =
        {
            SearchOrigin.Game,
            SearchOrigin.Level,
        };

        // Only tags a provider actually sets. Unused, HasOverrides, Opaque and Transparent are
        // declared facts nothing answers yet, and a chip for one is a button that empties the list.
        // The ORDER, and only the order. A tag's caption is its own enum key, exactly like the kind
        // and origin chips beside it - spelling one here as well is what left this row half English
        // while its neighbours translated.
        private static readonly SearchTag[] TagOrder =
        {
            SearchTag.InFrame,
            SearchTag.Inactive,
            SearchTag.Placement,
            SearchTag.Disabled,
        };

        private readonly List<KindChip> _kinds = new();
        private readonly List<OriginChip> _origins = new();
        private readonly List<TagChip> _tags = new();
        private readonly Dictionary<SearchTag, State> _states = new();

        private readonly VisualElement _kindGroup;
        private readonly VisualElement _originGroup;
        private readonly VisualElement _tagGroup;

        private SearchContentKindMask _kindMask = SearchContentKindMask.All;
        private SearchOriginMask _originMask = SearchOriginMask.All;

        /// <summary>Raised whenever a filter changes, so the owner can re-run its query.</summary>
        public event Action Changed;

        private ILocalizedText _text;

        /// <summary> Hands the bar the resolver its chips are named through. Called before
        /// <see cref="Configure"/>; without it a chip falls back to its enum member. </summary>
        public void SetLocalization(ILocalizedText text) => _text = text;

        public SearchFilterBar()
        {
            AddToClassList(UssClassName);

            _kindGroup = AddGroup();
            _originGroup = AddGroup();
            _tagGroup = AddGroup();
        }

        /// <summary>
        /// Rebuilds the bar for one opening: which kinds may be filtered on, which origins and which
        /// tags. Any argument may be None, which hides that group; all None hides the bar itself.
        /// </summary>
        public void Configure(SearchContentKindMask kindChips, SearchTag tagChips,
            SearchOriginMask originChips)
        {
            BuildKinds(kindChips);
            BuildOrigins(originChips);
            BuildTags(tagChips);

            var anything = _kinds.Count > 0 || _origins.Count > 0 || _tags.Count > 0;
            style.display = anything ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private VisualElement AddGroup()
        {
            var group = new VisualElement { pickingMode = PickingMode.Ignore };
            group.AddToClassList(GroupUssClassName);
            base.Add(group);
            return group;
        }

        private void BuildKinds(SearchContentKindMask offered)
        {
            _kinds.Clear();
            _kindGroup.Clear();

            var none = offered == SearchContentKindMask.None;
            _kindGroup.style.display = none ? DisplayStyle.None : DisplayStyle.Flex;
            _kindMask = none ? SearchContentKindMask.All : offered;

            if (none) return;

            for (var i = 0; i < KindOrder.Length; i++)
            {
                var kind = KindOrder[i];
                if (!offered.Accepts(kind)) continue;

                var button = NewChip(NameOf(kind));
                button.clicked += () => ToggleKind(kind);

                _kinds.Add(new KindChip(kind, button));
                _kindGroup.Add(button);
            }

            RefreshKinds();
        }

        // Counted before anything is built, since one chip is not a narrower version of two - it is a
        // control with nothing to answer, and hiding it is why a domain may declare its single tier
        // honestly (see ISearchProvider.OfferedOrigins) instead of pretending it has none.
        private void BuildOrigins(SearchOriginMask offered)
        {
            _origins.Clear();
            _originGroup.Clear();
            _originMask = SearchOriginMask.All;

            var count = 0;
            for (var i = 0; i < OriginOrder.Length; i++)
            {
                if (offered.Accepts(OriginOrder[i])) count++;
            }

            var none = count < 2;
            _originGroup.style.display = none ? DisplayStyle.None : DisplayStyle.Flex;

            if (none) return;

            _originMask = offered;

            for (var i = 0; i < OriginOrder.Length; i++)
            {
                var origin = OriginOrder[i];
                if (!offered.Accepts(origin)) continue;

                var button = NewChip(NameOf(origin));
                button.clicked += () => ToggleOrigin(origin);

                _origins.Add(new OriginChip(origin, button));
                _originGroup.Add(button);
            }

            RefreshOrigins();
        }

        private void BuildTags(SearchTag offered)
        {
            _tags.Clear();
            _states.Clear();
            _tagGroup.Clear();

            var none = offered == SearchTag.None;
            _tagGroup.style.display = none ? DisplayStyle.None : DisplayStyle.Flex;

            if (none) return;

            for (var i = 0; i < TagOrder.Length; i++)
            {
                var tag = TagOrder[i];
                if ((offered & tag) == SearchTag.None) continue;

                var button = NewChip(NameOf(tag));
                button.clicked += () => CycleTag(tag);

                _tags.Add(new TagChip(tag, button));
                _states[tag] = State.Off;
                _tagGroup.Add(button);
            }

            RefreshTags();
        }

        // A chip is named by its enum member's own key, so a value added to either enum names
        // itself. The fallback is the member name, which is what shows before SetLocalization.
        private string NameOf<TEnum>(TEnum value) where TEnum : struct, System.Enum
            => _text == null ? value.ToString() : _text.GetOr(EnumKeys.Key(value), value.ToString());

        private static Button NewChip(string label)
        {
            var button = new Button { text = label };
            button.AddToClassList("btn1");
            button.AddToClassList(ChipUssClassName);
            return button;
        }

        // Turning the last one off turns every one back on rather than leaving nothing selected: an
        // empty mask matches no entry at all, which reads as the search being broken rather than as a
        // filter having been applied. Same call the origin pair made before it was removed.
        private void ToggleKind(SearchContentKind kind)
        {
            var next = _kindMask ^ kind.ToMask();
            _kindMask = next == SearchContentKindMask.None ? OfferedKinds() : next;

            RefreshKinds();
            Changed?.Invoke();
        }

        private SearchContentKindMask OfferedKinds()
        {
            var mask = SearchContentKindMask.None;
            for (var i = 0; i < _kinds.Count; i++) mask |= _kinds[i].Kind.ToMask();
            return mask;
        }

        private void RefreshKinds()
        {
            for (var i = 0; i < _kinds.Count; i++)
            {
                var chip = _kinds[i];
                chip.Button.EnableInClassList(RequireUssClassName, _kindMask.Accepts(chip.Kind));
            }
        }

        // ToggleKind's rule, and deliberately the same one: turning the last tier off turns both back
        // on, since an empty mask matches nothing and reads as the picker being broken.
        private void ToggleOrigin(SearchOrigin origin)
        {
            var next = _originMask ^ origin.ToMask();
            _originMask = next == SearchOriginMask.None ? OfferedOrigins() : next;

            RefreshOrigins();
            Changed?.Invoke();
        }

        private SearchOriginMask OfferedOrigins()
        {
            var mask = SearchOriginMask.None;
            for (var i = 0; i < _origins.Count; i++) mask |= _origins[i].Origin.ToMask();
            return mask;
        }

        private void RefreshOrigins()
        {
            for (var i = 0; i < _origins.Count; i++)
            {
                var chip = _origins[i];
                chip.Button.EnableInClassList(RequireUssClassName, _originMask.Accepts(chip.Origin));
            }
        }

        private void CycleTag(SearchTag tag)
        {
            _states[tag] = _states[tag] switch
            {
                State.Off => State.Require,
                State.Require => State.Exclude,
                _ => State.Off,
            };

            RefreshTags();
            Changed?.Invoke();
        }

        // Set AFTER Reset, never instead of it: Reset is what clears the previous opening, and a
        // default that survives it would be indistinguishable from a chip the author left on.
        // Silently ignores a tag this opening does not offer - the caller asks by domain, the bar
        // knows which chips it built.

        /// <summary> Puts one tag chip into REQUIRE without raising <see cref="Changed"/> - the
        /// surface is about to run its first query anyway. </summary>
        public void Require(SearchTag tag)
        {
            if (!_states.ContainsKey(tag)) return;

            _states[tag] = State.Require;
            RefreshTags();
        }
        /// <summary> Everything back to its default - what opening the surface fresh should show. </summary>
        public void Reset()
        {
            for (var i = 0; i < _tags.Count; i++) _states[_tags[i].Tag] = State.Off;
            _kindMask = _kinds.Count > 0 ? OfferedKinds() : SearchContentKindMask.All;
            _originMask = _origins.Count > 0 ? OfferedOrigins() : SearchOriginMask.All;

            RefreshTags();
            RefreshKinds();
            RefreshOrigins();
        }

        private void RefreshTags()
        {
            for (var i = 0; i < _tags.Count; i++)
            {
                var chip = _tags[i];
                var state = _states[chip.Tag];

                chip.Button.EnableInClassList(RequireUssClassName, state == State.Require);
                chip.Button.EnableInClassList(ExcludeUssClassName, state == State.Exclude);
            }
        }

        /// <summary> The query with this bar's filters folded on top of whatever it already carries. </summary>
        public SearchQuery Apply(SearchQuery query)
        {
            var required = query.RequiredTags;
            var excluded = query.ExcludedTags;

            for (var i = 0; i < _tags.Count; i++)
            {
                var chip = _tags[i];
                switch (_states[chip.Tag])
                {
                    case State.Require: required |= chip.Tag; break;
                    case State.Exclude: excluded |= chip.Tag; break;
                }
            }

            query = query.WithTags(required, excluded);

            // A bar with no chips of an axis must not narrow that axis - a picker's own domain
            // already decided what it is offering, and writing a mask there would drop every entry
            // with no answer to it: every resource for the kind axis, every object for the origin one.
            if (_origins.Count > 0) query = query.WithOrigins(_originMask);

            return _kinds.Count == 0 ? query : query.WithKinds(_kindMask);
        }
    }
}