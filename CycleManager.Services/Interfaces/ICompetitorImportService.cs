using CycleManager.Domain.Dto;

namespace CycleManager.Services.Interfaces;

public interface ICompetitorImportService
{
    Task<CompetitorImportResult> ImportCsvAsync(
        Stream csvStream,
        int teamYearId,
        CancellationToken cancellationToken = default);

    Task<CompetitorImportResult> ImportCsvTextAsync(
        string csvText,
        int teamYearId,
        CancellationToken cancellationToken = default);
}
