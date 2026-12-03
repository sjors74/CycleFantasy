using CycleManager.Domain.Dto;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel;

namespace WebCycleManager.Models.ViewModel
{
    public class CompetitorEditInputModel
    {
        public int CompetitorId { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string? PcsName { get; set; }
        public string? PcsScraperName { get; set; }
        public string? CyclingFlashScraperName { get; set; }
        public DateTime? CyclingFlahsLastScraped { get; set; }
        public int CountryId { get; set; }
        public string? ReturnUrl { get; set; }

        public List<CompetitorInTeamInputModel> CompetitorInTeams { get; set; } = new();
    }
    public class CompetitorInTeamInputModel
    {
        public int CompetitorInTeamId { get; set; }
        public int TeamYearId { get; set; }
        public int SeasonYearId { get; set; }
        public int Year { get; set; }
        public bool IsNationalChampion { get; set; }
        public int TeamId { get; set; }
        public string TeamName { get; set; } = string.Empty;
    }

    public class CompetitorEditViewModel
    {
        public int CompetitorId { get; set; }
        [DisplayName("Voornaam")]
        public string FirstName { get; set; } = string.Empty;
        [DisplayName("Achternaam")]
        public string LastName { get; set; } = string.Empty;
        public string? PcsName { get; set; }
        public string? PcsScraperName { get; set; }
        public string? CyclingFlashScraperName { get; set; }
        public DateTime? CyclingFlashLastScraped { get; set; }
        public DateTime LastUpdated { get; set; }
        [DisplayName("Land")]
        public int CountryId { get; set; }
        public int SelectedSeasonYearId { get; set; }
        public int? SelectedTeamYearId { get; set; }
        public string? ReturnUrl { get; set; }

        public IEnumerable<SelectListItem> Countries { get; set; } = new List<SelectListItem>();
        public IEnumerable<SelectListItem> Teams { get; set; } = new List<SelectListItem>();
        public List<SeasonYearViewModel> AvailableYears { get; set; } = [];
        public List<CompetitorInTeamEditModel> CompetitorInTeams { get; set; } = new();

        public IEnumerable<RatingCategoryDto> RatingCategories { get; set; } = new List<RatingCategoryDto>(); 
        public IEnumerable<CompetitorRatingDto> Ratings { get; set; } = new List<CompetitorRatingDto>();
    }

    public class CompetitorInTeamEditModel
    {
        public int CompetitorInTeamId { get; set; }

        public int TeamYearId { get; set; }

        public string TeamName { get; set; } = string.Empty;

        public int SeasonYearId { get; set; }

        public int Year { get; set; }

        public bool IsNationalChampion { get; set; }
    }
}
