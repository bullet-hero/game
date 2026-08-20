using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views.Search
{
    // Two filter groups, and they are two because they answer two different questions rather than
    // because they looked tidy split up:
    //
    // - KIND ("what am I looking for") is a plain two-state toggle per chip. Every kind starts ON, so
    //   an author narrows by switching things OFF, which is how they think about a list they can
    //   already see - "not the effects" rather than "rects and shapes and texts and prefabs".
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
    // editor is being searched is now which button opened the palette. So is an ORIGIN group - see
    // SearchEntry on why game-defined against user-defined stopped being an axis at all.

    /// <summary> Content-kind and tag filters as one row of buttons, built per opening. </summary>
    public class SearchFilterBar : VisualElement
    {
        public const string UssClassName = "search-filters";
        public const string ChipUssClassName = "search-filter";
        public const string RequireUssClassName = "search-filter--require";
        public const string ExcludeUssClassName = "search-filter--exclude";
        public const string GroupUssClassName = "search-filter-group";

        private enum State { Off, Require, Exclude }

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

        // Only tags a provider actually sets. Unused, HasOverrides, Opaque and Transparent are
        // declared facts nothing answers yet, and a chip for one is a button that empties the list.
        private static readonly (SearchTag Tag, string Label)[] TagOrder =
        {
            (SearchTag.InFrame, "In Frame"),
            (SearchTag.Inactive, "Inactive"),
            (SearchTag.Placement, "Placement"),
            (SearchTag.Disabled, "Disabled"),
        };

        private readonly List<KindChip> _kinds = new();
        private readonly List<TagChip> _tags = new();
        private readonly Dictionary<SearchTag, State> _states = new();

        private readonly VisualElement _kindGroup;
        private readonly VisualElement _tagGroup;

        private SearchContentKindMask _kindMask = SearchContentKindMask.All;

        /// <summary>Raised whenever a filter changes, so the owner can re-run its query.</summary>
        public event Action Changed;

        public SearchFilterBar()
        {
            AddToClassList(UssClassName);

            _kindGroup = AddGroup();
            _tagGroup = AddGroup();
        }

        /// <summary>
        /// Rebuilds the bar for one opening: which kinds may be filtered on, and which tags. Either
        /// argument may be None, which hides that group; both None hides the bar itself.
        /// </summary>
        public void Configure(SearchContentKindMask kindChips, SearchTag tagChips)
        {
            BuildKinds(kindChips);
            BuildTags(tagChips);

            var anything = _kinds.Count > 0 || _tags.Count > 0;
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

                var button = NewChip(kind.GetLabel());
                button.clicked += () => ToggleKind(kind);

                _kinds.Add(new KindChip(kind, button));
                _kindGroup.Add(button);
            }

            RefreshKinds();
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
                var entry = TagOrder[i];
                if ((offered & entry.Tag) == SearchTag.None) continue;

                var tag = entry.Tag;
                var button = NewChip(entry.Label);
                button.clicked += () => CycleTag(tag);

                _tags.Add(new TagChip(tag, button));
                _states[tag] = State.Off;
                _tagGroup.Add(button);
            }

            RefreshTags();
        }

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

        /// <summary> Everything back to its default - what opening the surface fresh should show. </summary>
        public void Reset()
        {
            for (var i = 0; i < _tags.Count; i++) _states[_tags[i].Tag] = State.Off;
            _kindMask = _kinds.Count > 0 ? OfferedKinds() : SearchContentKindMask.All;

            RefreshTags();
            RefreshKinds();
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

            // A bar with no kind chips must not narrow the kinds - a picker's own domain already
            // decided what it is offering, and writing a mask there would drop every entry whose kind
            // is None, which is every resource in the project.
            return _kinds.Count == 0 ? query : query.WithKinds(_kindMask);
        }
    }
}
