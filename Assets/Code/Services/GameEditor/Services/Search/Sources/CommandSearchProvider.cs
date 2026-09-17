using System.Collections.Generic;
using System.Threading;
using BH.Services.GameEditor.Models.Search;
using Cysharp.Threading.Tasks;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Views;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // Commands as search results. The palette's "> " mode, and the reason the registry exists rather
    // than a list of buttons: a command describes itself, so the palette costs nothing per command.
    //
    // The index is COLLECTED FROM THE REGISTRY EVERY TIME rather than invalidated: the registry is
    // filled once when the screen comes up and never changes afterwards, so there is nothing to
    // invalidate on - what changes is whether a command CanExecute right now, which is a live tag
    // resolved per query, never a stored one.

    /// <summary> Every registered editor command. </summary>
    public class CommandSearchProvider : BaseSearchProvider, ISearchLiveTagSource
    {
        private readonly EditorCommandRegistry _commands;

        public override SearchDomain Domain => SearchDomain.Command;
        public override string PickerTitleKey => "editor_search-title_command";
        public override SearchCellLayout Layout => SearchCellLayout.List;
        public override string ActionLabelKey => "editor_search-action_execute";
        public override string TypeLabelKey => "editor_search-type_command";

        public CommandSearchProvider(EditorCommandRegistry commands) => _commands = commands;

        // The payload is the command's POSITION in the registry, not a hash of its id: a hash would
        // have to be collision-checked to be usable as an identity, and the registry's order is stable
        // for the screen's whole lifetime (it is append-only and never cleared until the scope goes).
        //
        // That same position is also the Order, so an empty query lists the commands in the order they
        // were registered - which is grouped by what they do (playback, then editing, then creating)
        // rather than alphabetically, where Add Rect sits between a toggle and an undo.
        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            var all = _commands.All;
            for (var i = 0; i < all.Count; i++)
            {
                var command = all[i];
                output.Add(SearchEntry.Of(Domain, SearchPayload.FromInt(i),
                    _commands.GetLabel(command), command.Category, order: i));
            }

            return Completed;
        }

        public void PrepareLiveTags() { }

        public SearchTag ResolveLiveTags(in SearchEntry entry)
            => TryGet(entry, out var command) && !command.CanExecute ? SearchTag.Disabled : SearchTag.None;

        // A command's label can change between collections (SelectionSummary reads "Select (3)"), so
        // the cell reads it live rather than trusting what the index stored - otherwise the palette
        // would show a count from whenever the command domain was last collected.
        public override void BindCell(SearchCell cell, in SearchEntry entry, in SearchMatchRanges ranges)
        {
            if (!TryGet(entry, out var command))
            {
                base.BindCell(cell, entry, ranges);
                return;
            }

            cell.SetTitle(_commands.GetLabel(command), ranges);
            cell.SetType(Text.Get(TypeLabelKey));
            cell.SetSubtitle(Text.Get(command.Category));
            cell.SetBadge(_commands.GetShortcutDisplay(command.ShortcutId));
            cell.SetActionLabel(Text.Get(ActionLabelKey));
            cell.SetEnabled(command.CanExecute);
            cell.Preview.SetEmpty();
        }

        public override void Activate(in SearchEntry entry)
        {
            if (TryGet(entry, out var command)) _commands.Execute(command.Id);
        }

        private bool TryGet(in SearchEntry entry, out EditorCommand command)
        {
            var index = entry.Payload.Int;
            var all = _commands.All;

            if (index >= 0 && index < all.Count)
            {
                command = all[index];
                return true;
            }

            command = default;
            return false;
        }
    }
}
