using CycleManager.Domain.Models;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Domain.Models
{
    public class Competitor
    {
        [Key]
        public int CompetitorId { get; set; }
        
        [DisplayName("Voornaam")]
        public string FirstName { get; set; } = string.Empty;
        [DisplayName("Achternaam")]
        public string LastName { get; set; } = string.Empty;
        public string PcsName { get; set; } = string.Empty;
        public string? PcsScraperName { get; set; }
        public string? CyclingFlashScraperName { get; set; }
        public DateTime? CyclingFlashLastScraped { get; set; }
        public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

        [DisplayName("Land")]
        public int CountryId { get; set; }
        [DisplayName("Land")]
        public Country Country { get; set; } = null!;
        public virtual ICollection<CompetitorInTeam> CompetitorInTeams { get; set; } = new List<CompetitorInTeam>();
        public virtual ICollection<CompetitorRating> Ratings { get; set; } = new List<CompetitorRating>();

        [NotMapped]
        [DisplayName("Naam")]
        public string CompetitorName
        {
            get
            {
                return $"{FirstName} {LastName}";
            }
        }
    }
}
