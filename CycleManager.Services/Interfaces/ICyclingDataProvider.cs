using CycleManager.Domain.Dto;

namespace CycleManager.Services.Interfaces;

public interface ICyclingDataProvider
{
    string Name { get; }

    Task<IReadOnlyCollection<CyclingCompetitorRecord>> GetCompetitorsAsync(
        CyclingDataRequest request,
        CancellationToken cancellationToken = default);
}
