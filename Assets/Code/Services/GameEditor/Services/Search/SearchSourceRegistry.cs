using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;
using BH.Shared.Logging;

namespace BH.Services.GameEditor.Services.Search
{
    // One source per domain, enforced here rather than by convention: the index keys its entry lists
    // by domain, so two sources claiming one domain would silently have the second overwrite the
    // first's collection - the kind of failure that shows up as "a picker is empty" long after the
    // registration that caused it.
    //
    // Sources are handed in by the scope, not discovered by reflection, unlike GeneratorRegistry.
    // The difference is that a generator is data (a class with parameters, whose whole point is that
    // adding one costs no wiring), while a source needs constructor-injected services and has to be
    // registered in EditorScope anyway.

    /// <summary> Every registered search source, one per domain. </summary>
    public class SearchSourceRegistry
    {
        private readonly Dictionary<SearchDomain, ISearchSource> _byDomain = new();
        private readonly List<ISearchSource> _all = new();

        public IReadOnlyList<ISearchSource> All => _all;

        public SearchSourceRegistry(IEnumerable<ISearchSource> sources)
        {
            foreach (var source in sources) Register(source);
        }

        private void Register(ISearchSource source)
        {
            if (source == null) return;

            if (source.Domain == SearchDomain.None)
            {
                BHLogger.LogError<SearchSourceRegistry>(
                    $"{source.GetType().Name} claims no domain and was not registered");
                return;
            }

            if (_byDomain.TryGetValue(source.Domain, out var existing))
            {
                BHLogger.LogError<SearchSourceRegistry>(
                    $"{source.GetType().Name} and {existing.GetType().Name} both claim " +
                    $"{source.Domain}; keeping the first");
                return;
            }

            _byDomain[source.Domain] = source;
            _all.Add(source);
        }

        public bool TryGet(SearchDomain domain, out ISearchSource source)
            => _byDomain.TryGetValue(domain, out source);

        /// <summary> Which of the registered domains this mask reaches. </summary>
        public SearchDomainMask RegisteredDomains(SearchDomainMask requested)
        {
            var result = SearchDomainMask.None;
            for (var i = 0; i < _all.Count; i++)
            {
                var domain = _all[i].Domain;
                if (requested.Accepts(domain)) result |= domain.ToMask();
            }
            return result;
        }
    }
}
