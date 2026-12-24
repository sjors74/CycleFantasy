namespace WebCycleManager.Models;

public sealed class RemoveCompetitorViewModel
{
    public int TeamId { get; set; }
    public int TeamYearId { get; set; }
    public int CompetitorId { get; set; }
    public int Year { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public string CompetitorName { get; set; } = string.Empty;
}
