using CycleManager.Domain.Dto;
using CycleManager.Domain.Models;
using Domain.Dto;
using Domain.Models;

namespace Domain.Interfaces
{
    public interface ICompetitorRepository : IGenericRepository<Competitor> 
    {
        Task<List<CompetitorDto>> GetAllCompetitors(int year);
        Task<List<CompetitorDto>> GetAllCompetitorsIncludingUnassigned(int year);
        Task<Competitor?> GetByCompetitorId(int competitorId);
        Task<IEnumerable<CompetitorInTeamDto>> GetByTeamId(int teamId);
        Task<int> GetCompetitorsByCountry(int countryId);
        Task<List<SeasonYearDto>> GetAvailableSeasonYears();
        Task<Competitor?> GetCompetitorByName(string firstName, string lastName, int countryId);
        IQueryable<Competitor> GetCompetitorsByTerm(string term);
        Task UpdateCompetitorWithTeam(CompetitorEditDto dto);
        Task<Competitor?> GetByIdWithTeamsAsync(int id);
        Task UpdateCompetitorAsync(Competitor competitor);
        Task<List<CompetitorInTeam>> GetCompetitorInTeamsByIdsAsync(List<int> ids);
        Task<IEnumerable<CompetitorInTeamDto>> GetByTeamAndSeason(int teamId, int seasonYearId);
    }
}
