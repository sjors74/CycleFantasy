using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace WebCycleManager.Models;

public sealed class CompetitorImportViewModel
{
    [Required(ErrorMessage = "Kies een team en seizoen.")]
    public int? TeamYearId { get; set; }

    public IFormFile? File { get; set; }

    public string? CsvText { get; set; }

    public List<SelectListItem> TeamYears { get; set; } = [];
}
