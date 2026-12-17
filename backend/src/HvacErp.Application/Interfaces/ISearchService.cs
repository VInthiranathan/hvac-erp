using HvacErp.Application.Dtos;

namespace HvacErp.Application.Interfaces;

/// <summary>The toolbar's global search over clients, quotes and repairs.</summary>
public interface ISearchService
{
    /// <summary>
    /// The first <paramref name="limit"/> matches of each kind for <paramref name="term"/>, within the
    /// caller's company and stores. A term shorter than <see cref="Services.SearchService.MinimumLength"/>
    /// characters finds only numbers (a quote number, a repair id).
    /// </summary>
    Task<GlobalSearchDto> SearchAsync(string? term, int limit, CancellationToken cancellationToken = default);
}
