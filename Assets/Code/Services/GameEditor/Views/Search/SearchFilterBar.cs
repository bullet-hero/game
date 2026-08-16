using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views.Search
{
    // Every filter the query language accepts, as buttons. Three groups, and they are three because
    // they answer three different questions rather than because they looked tidy split up:
    //
    // - DOMAIN ("what am I looking for") is the prefix, so pressing one WRITES the prefix into the
    //   field instead of filtering behind the author's back. That keeps one source of truth - the
    //   text - and teaches the shortcut at the same time, which is the only way the prefixes ever
    //   get discovered. It is also the only group a locked picker hides, because there the answer is
    //   already decided.
    // - ORIGIN ("who made it") is a two-way toggle pair rather than three-state: there are exactly
    //   two origins, so excluding one is the same as requiring the other and a third state would be
    //   an unreachable duplicate.
    // - TAGS ("what state is it in") are three-state: OFF, REQUIRE, EXCLUDE. Two would make "hide
    //   what is inactive" unreachable, and that is the more common of the two questions.
    //
    // A filter the typed text also sets is UNIONED with it rather than overriding it: the bar and the
    // token are two ways of saying the same thing, and one silently cancelling the other is the kind
    // of behaviour nobody can predict from the screen.

    /// <summary> Domain, origin and tag filters as one row of buttons. </summary>
    public class SearchFilterBar : VisualElement
    {
        public const string UssClassName = "search-filters";
        public const string ChipUssClassName = "search-filter";
        public const string RequireUssClassName = "search-filter--require";
        public const string ExcludeUssClassName = "search-filter--exclude";
        public const string GroupUssClassName = "search-filter-group";

        private enum State { Off, Require, Exclude }

        private readonly struct TagFilter
        {
            public readonly SearchTag Tag;
            public readonly Button Button;

            public TagFilter(SearchTag tag, Button button)
            {
                Tag = tag;
                Button = button;
            }
        }

        private readonly List<TagFilter> _tags = new();
        private readonly Dictionary<SearchTag, State> _states = new();

        private readonly List<Button> _domainButtons = new();
        private readonly VisualElement _domainGroup;

        private Button _gameButton;
        private Button _userButton;
        private SearchOrigin _origins = SearchOrigin.Any;

        /// <summary>Raised whenever a filter changes, so the owner can re-run its query.</summary>
        public event Action Changed;

        /// <summary>Raised when a domain button is pressed - the owner writes the prefix into its field.</summary>
        public event Action<char> PrefixRequested;

        public SearchFilterBar()
        {
            AddToClassList(UssClassName);

            _domainGroup = AddGroup();
            AddDomain(_domainGroup, "All", '\0');
            AddDomain(_domainGroup, "Commands", SearchPrefixes.Command);
            AddDomain(_domainGroup, "Content", SearchPrefixes.Object);
            AddDomain(_domainGroup, "Resources", SearchPrefixes.Resource);

            var originGroup = AddGroup();
            _gameButton = AddOrigin(originGroup, "Game", SearchOrigin.Game);
            _userButton = AddOrigin(originGroup, "Level", SearchOrigin.User);

            var tagGroup = AddGroup();
            AddTag(tagGroup, SearchTag.InFrame, "In Frame");
            AddTag(tagGroup, SearchTag.Inactive, "Inactive");
            AddTag(tagGroup, SearchTag.Placement, "Placement");
            AddTag(tagGroup, SearchTag.HasOverrides, "Overridden");
            AddTag(tagGroup, SearchTag.Unused, "Unused");
            AddTag(tagGroup, SearchTag.Disabled, "Disabled");

            RefreshOrigins();
        }

        /// <summary> Hides the domain buttons - a picker's domain is decided by whoever opened it. </summary>
        public void SetDomainsVisible(bool visible)
            => _domainGroup.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        private VisualElement AddGroup()
        {
            var group = new VisualElement { pickingMode = PickingMode.Ignore };
            group.AddToClassList(GroupUssClassName);
            base.Add(group);
            return group;
        }

        private void AddDomain(VisualElement group, string label, char prefix)
        {
            var button = new Button { text = label };
            button.AddToClassList("btn1");
            button.AddToClassList(ChipUssClassName);
            button.clicked += () => PrefixRequested?.Invoke(prefix);

            _domainButtons.Add(button);
            group.Add(button);
        }

        /// <summary> Marks which domain button matches the prefix currently typed. </summary>
        public void SetActivePrefix(char prefix)
        {
            for (var i = 0; i < _domainButtons.Count; i++)
            {
                // Index order matches the AddDomain calls above: All, Commands, Content, Resources.
                var buttonPrefix = i switch
                {
                    1 => SearchPrefixes.Command,
                    2 => SearchPrefixes.Object,
                    3 => SearchPrefixes.Resource,
                    _ => '\0',
                };

                _domainButtons[i].EnableInClassList(RequireUssClassName, buttonPrefix == prefix);
            }
        }

        private Button AddOrigin(VisualElement group, string label, SearchOrigin origin)
        {
            var button = new Button { text = label };
            button.AddToClassList("btn1");
            button.AddToClassList(ChipUssClassName);
            button.clicked += () => ToggleOrigin(origin);

            group.Add(button);
            return button;
        }

        // Turning the last one off turns the other on instead of leaving nothing selected: an empty
        // origin mask matches no entry at all, which reads as the search being broken rather than as
        // a filter having been applied.
        private void ToggleOrigin(SearchOrigin origin)
        {
            var next = _origins ^ origin;
            _origins = next == SearchOrigin.None ? origin : next;

            RefreshOrigins();
            Changed?.Invoke();
        }

        private void RefreshOrigins()
        {
            _gameButton.EnableInClassList(RequireUssClassName, _origins.Accepts(SearchOrigin.Game));
            _userButton.EnableInClassList(RequireUssClassName, _origins.Accepts(SearchOrigin.User));
        }

        private void AddTag(VisualElement group, SearchTag tag, string label)
        {
            var button = new Button { text = label };
            button.AddToClassList("btn1");
            button.AddToClassList(ChipUssClassName);
            button.clicked += () => CycleTag(tag);

            _tags.Add(new TagFilter(tag, button));
            _states[tag] = State.Off;
            group.Add(button);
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
            _origins = SearchOrigin.Any;

            RefreshTags();
            RefreshOrigins();
            SetActivePrefix('\0');
        }

        private void RefreshTags()
        {
            for (var i = 0; i < _tags.Count; i++)
            {
                var filter = _tags[i];
                var state = _states[filter.Tag];

                filter.Button.EnableInClassList(RequireUssClassName, state == State.Require);
                filter.Button.EnableInClassList(ExcludeUssClassName, state == State.Exclude);
            }
        }

        /// <summary> The query with this bar's filters folded on top of whatever it already carries. </summary>
        public SearchQuery Apply(SearchQuery query)
        {
            var required = query.RequiredTags;
            var excluded = query.ExcludedTags;

            for (var i = 0; i < _tags.Count; i++)
            {
                var filter = _tags[i];
                switch (_states[filter.Tag])
                {
                    case State.Require: required |= filter.Tag; break;
                    case State.Exclude: excluded |= filter.Tag; break;
                }
            }

            return query.WithTags(required, excluded).WithOrigins(_origins);
        }
    }
}
