using CycleManager.Domain.Dto;
using CycleManager.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using WebCycleManager.Models;

namespace WebCycleManager.Controllers;

public sealed class CompetitorImportController : Controller
{
    private readonly ICompetitorImportService _importService;
    private readonly ITeamService _teamService;

    public CompetitorImportController(
        ICompetitorImportService importService,
        ITeamService teamService)
    {
        _importService = importService;
        _teamService = teamService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await CreateViewModelAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CompetitorImportViewModel model)
    {
        var hasFile = model.File is { Length: > 0 };
        var hasText = !string.IsNullOrWhiteSpace(model.CsvText);

        if (!hasFile && !hasText)
            ModelState.AddModelError("", "Upload een CSV-bestand of plak CSV-tekst.");

        if (hasFile && hasText)
            ModelState.AddModelError("", "Gebruik één invoermethode: uploaden of plakken.");

        if (!ModelState.IsValid)
        {
            model.TeamYears = await GetTeamYearOptionsAsync();
            return View(model);
        }

        try
        {
            CompetitorImportResult result;
            if (hasText)
            {
                result = await _importService.ImportCsvTextAsync(
                    model.CsvText!,
                    model.TeamYearId!.Value);
            }
            else
            {
                await using var stream = model.File!.OpenReadStream();
                result = await _importService.ImportCsvAsync(
                    stream,
                    model.TeamYearId!.Value);
            }
            TempData["Success"] =
                $"{result.Imported} renners toegevoegd, {result.Updated} bijgewerkt en " +
                $"{result.Linked} aan het team gekoppeld.";
            return RedirectToAction(nameof(Index));
        }
        catch (FormatException ex)
        {
            ModelState.AddModelError("", ex.Message);
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError("", ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            ModelState.AddModelError(nameof(model.TeamYearId), ex.Message);
        }

        model.TeamYears = await GetTeamYearOptionsAsync();
        return View(model);
    }

    private async Task<CompetitorImportViewModel> CreateViewModelAsync()
    {
        return new CompetitorImportViewModel
        {
            TeamYears = await GetTeamYearOptionsAsync()
        };
    }

    private async Task<List<SelectListItem>> GetTeamYearOptionsAsync()
    {
        var teams = await _teamService.GetAllTeams();
        return teams
            .SelectMany(team => team.TeamYears.Select(teamYear => new SelectListItem
            {
                Value = teamYear.TeamYearId.ToString(),
                Text = $"{teamYear.Name} ({teamYear.Year})"
            }))
            .OrderBy(item => item.Text)
            .ToList();
    }
}
