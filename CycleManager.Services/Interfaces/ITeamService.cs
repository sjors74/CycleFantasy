using CycleManager.Domain.Dto;
using CycleManager.Domain.Models;
using Domain.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CycleManager.Services.Interfaces
{
    public interface ITeamService
    {
        /// <summary>
        /// Get a team by its id
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        Task<Team?> GetTeamById(int id);

        /// <summary>
        /// Get all teams
        /// </summary>
        /// <returns></returns>
        Task<IEnumerable<Team>> GetAllTeams();

        Task<IEnumerable<SelectListItem>> GetTeamsAsSelectList(int selectedId = 0);

        Task Delete(Team entity);

        Task Update(Team entity);

        Task Add(Team entity);

        Task<IEnumerable<Team>> GetTeamsForEvent(int eventId);

        Task<Team?> GetTeamForCurrentYear(int id, int year);

        Task<bool> HasUnprocessedScrapedTeams();

        Task<int> CountUnprocessedScrapedCompetitors();

        Task<List<TeamYearDto>> GetTeamYears(int seasonYearId);

        Task<TeamYearDto?> GetByTeamAndSeasonAsync(int teamId, int seasonYearId);

        Task<TeamYear?> GetTeamYearById(int teamYearId);
        Task EnsureTeamYearsForSeasonAsync(int seasonYearId, int year);
    }
}
