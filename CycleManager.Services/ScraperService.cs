using CycleManager.Domain.Dto;
using CycleManager.Domain.Models;
using CycleManager.Services.Helpers;
using CycleManager.Services.Interfaces;
using CycleManager.Services.Settings;
using Domain.Context;
using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Text;

namespace CycleManager.Services
{
    public class ScraperService : IScraperService
    {
        private readonly IPcsScraper _pcsScraper;
        private readonly ICyclingFlashScraper _cyclingFlashScraper;
        private readonly IDelayService _delayService;
        private readonly ScraperSettings _settings;
        private readonly ApplicationDbContext _db;
        private readonly ILogger<ScraperService> _logger;

        public ScraperService(ApplicationDbContext db, IOptions<ScraperSettings> options, IPcsScraper pcsScraper, ICyclingFlashScraper cyclingFlashScraper, IDelayService delayService, ILogger<ScraperService> logger)
        {
            _db = db;
            _logger = logger;
            _pcsScraper = pcsScraper;
            _cyclingFlashScraper = cyclingFlashScraper;
            _delayService = delayService;
            _settings = options.Value;
        }

        public async Task RunAsync(int eventId, string eventName, int stageNumber, int year)
        {
            _logger.LogInformation($"Start scraping {eventName}: EventId={eventId}, StageId={stageNumber}");

            // =========================================
            // 1. Stage + Configuratie ophalen
            // =========================================
            var stage = await _db.Stages
                .Include(s => s.Event)
                    .ThenInclude(e => e.Configuration)
                        .ThenInclude(c => c!.ConfigurationItems)
                .FirstOrDefaultAsync(s =>
                    s.StageName == stageNumber.ToString() &&
                    s.EventId == eventId);

            if (stage == null)
                throw new Exception("Stage niet gevonden");

            var configuration = stage.Event.Configuration
                ?? throw new InvalidOperationException(
                    $"Event {stage.EventId} heeft geen configuratie.");

            var configurationItems = configuration.ConfigurationItems;
            var topLimit = configurationItems.Count;

            // =========================================
            // 2. Oude scraped resultaten verwijderen
            // =========================================
            var oudeResultaten = await _db.ScrapedStageResults
                .Where(r => r.StageId == stageNumber && r.EventId == eventId)
                .ToListAsync();

            _db.ScrapedStageResults.RemoveRange(oudeResultaten);
            await _db.SaveChangesAsync();

            // =========================================
            // 3. Nieuwe scrape uitvoeren
            // =========================================
            string url = $"https://www.procyclingstats.com/race/{eventName}/{year}/stage-{stageNumber}/result/result";

            var nieuweScrape = await ScrapeStageResultsAsync(url, topLimit, eventId);

            _logger.LogInformation(
                 "Scraper returned {Count} results",
                nieuweScrape.Count);

            foreach (var scraped in nieuweScrape)
            {
                _db.ScrapedStageResults.Add(new ScrapedStageResult
                {
                    EventId = eventId,
                    StageId = stageNumber,
                    BibNumber = scraped.BibNumber,
                    RiderName = scraped.RiderName,
                    TeamName = scraped.TeamName,
                    Position = scraped.Position,
                    ImportedAt = DateTime.UtcNow
                });
            }

            await _db.SaveChangesAsync();

            var scrapedCount = await _db.ScrapedStageResults
                .CountAsync(x =>
                    x.EventId == eventId &&
                    x.StageId == stageNumber);

            _logger.LogInformation(
                "Stored {Count} scraped results",
                scrapedCount);

            // =========================================
            // 3b. Special classifications scrapen
            // =========================================

            var configuredSpecials = await _db.Events
                .Where(e => e.EventId == eventId)
                .SelectMany(e => e.Configuration!.Specials)
                .ToListAsync();

            var specialResults = new List<ScrapedStageSpecialResult>();

            var baseUrl =
                $"https://www.procyclingstats.com/race/{eventName}/{year}/stage-{stageNumber}";

            foreach (var special in configuredSpecials)
            {
                var result =
                    await _pcsScraper.ScrapeClassificationWinnerWithRetryAsync(
                        baseUrl,
                        stage.Id,
                        special.Question);

                if (result != null)
                {
                    specialResults.Add(result);
                }

                // extra rust tussen classificaties
                await _delayService.DelayAsync(TimeSpan.FromSeconds(20));
            }

            var existingSpecials = await _db.ScrapedSpecialResults
    .Where(x => x.StageId == stage.Id)
    .ToListAsync();

            var mapped = specialResults.Select(x => new Domain.Models.ScrapedSpecialResult
            {
                StageId = stage.Id,
                BibNumber = x.BibNumber,
                ImportedAt = DateTime.Now,
                QuestionType = x.QuestionType
            }).ToList();

            _db.ScrapedSpecialResults.RemoveRange(existingSpecials);
            _db.ScrapedSpecialResults.AddRange(mapped);

            await _db.SaveChangesAsync();

            // =========================================
            // 4. Alles vooraf ophalen (GEEN N+1)
            // =========================================
            var scrapedResults = await _db.ScrapedStageResults
                .Where(r => r.EventId == eventId && r.StageId == stageNumber)
                .ToListAsync();

            var competitors = await _db.CompetitorsInEvent
                .Include(c => c.CompetitorInTeam)
                    .ThenInclude(c => c.Competitor)
                .Where(c => c.EventId == eventId)
                .ToListAsync();

            var bestaandeResults = await _db.Results
                .Where(r => r.StageId == stage.Id)
                .ToListAsync();

            // =========================================
            // 5. Dictionaries voor snelle lookup
            // =========================================

            // 0 betekent: geen rugnummer → uitsluiten
            var competitorByBib = competitors
                .Where(c => c.EventNumber > 0)
                .GroupBy(c => c.EventNumber)
                .ToDictionary(g => g.Key, g => g.First());

            var resultByCompetitorId = bestaandeResults
                .ToDictionary(r => r.CompetitorInEventId);

            var configurationByPosition = configurationItems
                .ToDictionary(ci => ci.Position);

            // =========================================
            // 6. Resultaten verwerken (geen DB calls)
            // =========================================
            _db.ChangeTracker.AutoDetectChangesEnabled = false;

            foreach (var scrapedResult in scrapedResults)
            {
                if (scrapedResult.BibNumber <= 0 ||
                    !competitorByBib.TryGetValue(scrapedResult.BibNumber, out var match))
                {
                    _logger.LogWarning($"Geen match voor bib {scrapedResult.BibNumber} - {scrapedResult.RiderName}");
                    continue;
                }

                scrapedResult.MatchedCompetitorInEventId = match.Id;

                configurationByPosition.TryGetValue(scrapedResult.Position, out var configurationItem);
                resultByCompetitorId.TryGetValue(match.Id, out var existingResult);

                if (existingResult != null)
                {
                    if (configurationItem != null)
                    {
                        existingResult.ConfigurationItemId = configurationItem.Id;
                    }
                    else
                    {
                        _db.Results.Remove(existingResult);
                        resultByCompetitorId.Remove(match.Id);
                    }
                }
                else
                {
                    if (configurationItem != null)
                    {
                        var newResult = new Result
                        {
                            StageId = stage.Id,
                            CompetitorInEventId = match.Id,
                            ConfigurationItemId = configurationItem.Id
                        };

                        _db.Results.Add(newResult);
                        resultByCompetitorId[match.Id] = newResult;
                    }
                }
            }

            foreach (var special in mapped)
            {
                if (competitorByBib.TryGetValue(special.BibNumber, out var competitor))
                {
                    special.CompetitorInEventId = competitor.Id;
                }
                else
                {
                    _logger.LogWarning("No competitor found for special {QuestionType}, bib {BibNumber}", special.QuestionType, special.BibNumber);
                }
            }

            _db.ChangeTracker.AutoDetectChangesEnabled = true;

            // =========================================
            // 6b. Special results verwerken (geen DB calls)
            // =========================================

            var scrapedSpecialResults = await _db.ScrapedSpecialResults
                .Where(x => x.StageId == stage.Id)
                .ToListAsync();

            var existingSpecialResults = await _db.SpecialResults
                .Where(x => x.StageId == stage.Id)
                .ToDictionaryAsync(
                    x => (x.CompetitorInEventId, x.SpecialId));

            var configurationByQuestionType = await _db.Events
                .Where(e => e.EventId == eventId)
                .SelectMany(e => e.Configuration!.Specials)
                .ToDictionaryAsync(x => x.Question);

            foreach (var scrapedSpecial in scrapedSpecialResults)
            {
                if (scrapedSpecial.BibNumber <= 0 ||
                    !competitorByBib.TryGetValue(scrapedSpecial.BibNumber, out var match))
                {
                    _logger.LogWarning(
                        "No competitor found for special {QuestionType}, bib {Bib}",
                        scrapedSpecial.QuestionType,
                        scrapedSpecial.BibNumber);

                    continue;
                }

                if (!configurationByQuestionType.TryGetValue(
                        scrapedSpecial.QuestionType,
                        out var configurationItem))
                {
                    _logger.LogWarning(
                        "No configuration found for special {QuestionType}",
                        scrapedSpecial.QuestionType);

                    continue;
                }

                var key = (match.Id, configurationItem.Id);

                if (!existingSpecialResults.ContainsKey(key))
                {
                    var newResult = new SpecialResult
                    {
                        StageId = stage.Id,
                        CompetitorInEventId = match.Id,
                        SpecialId = configurationItem.Id
                    };

                    _db.SpecialResults.Add(newResult);
                    existingSpecialResults[key] = newResult;
                }
            }

            // =========================================
            // 7. Alles in 1 keer opslaan
            // =========================================
            await _db.SaveChangesAsync();
        }

        public async Task RunDropoutsAsync(int eventId, string eventName, int year)
        {
            string url = $"https://www.procyclingstats.com/race/{eventName}/{year}/startlist";
            _logger.LogInformation($"Start scraping dropouts {eventName}: EventId={eventId}");

            var dropoutBibs = await ScrapeDropoutsAsync(url);
            int updateCount = 0;

            var competitors = await _db.CompetitorsInEvent
                .Include(c => c.CompetitorInTeam)
                    .ThenInclude(c => c.Competitor)
                .Where(c => c.EventId == eventId)
                .ToListAsync();

            foreach (var competitor in competitors)
            {
                if (dropoutBibs.Contains(competitor.EventNumber))
                {
                    if (!competitor.OutOfCompetition)
                    {
                        competitor.OutOfCompetition = true;
                        updateCount++;
                    }
                }
            }

            if (updateCount > 0)
            {
                await _db.SaveChangesAsync();
                _logger.LogInformation($"{updateCount} deelnemers gemarkeerd als uitgevallen voor EventId {eventId}.");
            }
        }

        public async Task RunCompetitorsAsync(int teamYearId)
        {
            var teamYear = await _db.TeamYear
                .Include(ty => ty.Team)
                .Include(ty => ty.SeasonYear)
                .FirstOrDefaultAsync(ty => ty.TeamYearId == teamYearId);

            if (teamYear == null) return;

            string url = $"https://www.procyclingstats.com/team/{teamYear.Team.PcsName}-{teamYear.SeasonYear.Year}/overview/start";
            _logger.LogInformation($"Start scraping competitors for team {teamYear.Team.CurrentTeamName}, year {teamYear.SeasonYear.Year}");

            var competitors = await _pcsScraper.ScrapeCompetitorsAsync(url, teamYear.TeamId, teamYear.SeasonYear.Year);

            _db.ScrapedCompetitors.AddRange(competitors);
            await _db.SaveChangesAsync();
        }

        public async Task ImportScrapedCompetitorsAsync()
        {
            var scraped = await _db.ScrapedCompetitors
                .Where(sc => sc.ProcessedAt == null)
                .ToListAsync();

            if (scraped.Count == 0)
                _logger.LogInformation("Geen nieuwe scraped competitors om te importeren.");

            var competitors = await _db.Competitors
                .Include(c => c.Country)
                .ToListAsync();

            var competitorLookup = competitors
                .GroupBy(c => (c.FirstName?.ToLowerInvariant() ?? "", c.LastName?.ToLowerInvariant() ?? ""))
                .ToDictionary(g => g.Key, g => g.First());

            var competitorByScraperName = competitors
                .Where(c => !string.IsNullOrEmpty(c.PcsScraperName))
                .GroupBy(c => c.PcsScraperName!.ToLowerInvariant())
                .ToDictionary(g => g.Key, g => g.First());

            foreach (var c in competitors)
            {
                if (string.IsNullOrWhiteSpace(c.PcsScraperName))
                    continue;

                var key = c.PcsScraperName.Trim().ToLower();

                // Als hij al bestaat -> negeren of loggen
                if (!competitorByScraperName.ContainsKey(key))
                    competitorByScraperName[key] = c;
            }

            var countries = await _db.Countries.ToListAsync();
            var countryLookup = countries.ToDictionary(c => c.CountryNameShort, StringComparer.OrdinalIgnoreCase);

            var teamYearLookup = await _db.TeamYear
                .Include(ty => ty.SeasonYear)
                .ToDictionaryAsync(
                    ty => (ty.TeamId, ty.SeasonYear.Year),
                    ty => ty.TeamYearId);

            // Cache bestaande CompetitorInTeams (hashset)
            var existingCompetitorInTeams = await _db.CompetitorInTeams
                .Select(c => new { c.CompetitorId, c.TeamYearId })
                .ToListAsync();

            var competitorInTeamSet = existingCompetitorInTeams
                .Select(x => ((object)x.CompetitorId, x.TeamYearId))
                .ToHashSet();

            var newCompetitors = new List<Competitor>();
            var newCompetitorInTeams = new List<CompetitorInTeam>();
            var newCountries = new List<Country>();

            foreach (var sc in scraped)
            {
                Country? country = null;

                if (!string.IsNullOrEmpty(sc.CountryShortName))
                {
                    if (!countryLookup.TryGetValue(sc.CountryShortName, out country))
                    {
                        country = new Country
                        {
                            CountryNameShort = sc.CountryShortName,
                            CountryNameLong = CountryHelper.GetName(sc.CountryShortName),
                        };

                        newCountries.Add(country);
                        countryLookup[sc.CountryShortName] = country;
                    }
                }

                Competitor? competitor = null;
                var scraperKey = sc.RiderName.ToLower();

                if (competitorByScraperName.TryGetValue(scraperKey, out competitor))
                {
                    // Een verwerkte PCS-scrape telt als wijziging van de renner,
                    // ook wanneer de gescrapete waarden gelijk zijn gebleven.
                    competitor.LastUpdated = DateTime.UtcNow;

                    if (country != null)
                        competitor.Country = country;
                }
                else
                {

                    var (firstName, lastName) = SplitNamesHelper.SplitName(sc.RiderName);
                    firstName = SplitNamesHelper.FormatName(firstName);
                    lastName = SplitNamesHelper.FormatName(lastName);
                    var key = (firstName.ToLower(), lastName.ToLower());

                    // Zoek bestaande competitor (case-insensitive)
                    if (!competitorLookup.TryGetValue(key, out competitor))
                    {
                        if(country == null)
                        {
                            throw new InvalidOperationException(
                                $"Geen land gevonden voor competitor {firstName} {lastName}.");
                        }
                        
                        competitor = new Competitor
                        {
                            FirstName = firstName,
                            LastName = lastName,
                            Country = country,
                            PcsScraperName = sc.RiderName
                        };

                        newCompetitors.Add(competitor);

                        competitorLookup[key] = competitor;
                        competitorByScraperName[scraperKey] = competitor;
                    }
                    else
                    {
                        competitor.LastUpdated = DateTime.UtcNow;
                        competitor.PcsScraperName = sc.RiderName;
                        if (country != null)
                        {
                            competitor.Country = country;
                        }

                        competitorByScraperName[scraperKey] = competitor;
                    }
                }

                object competitorKey = competitor.CompetitorId == 0 ? competitor : competitor.CompetitorId;

                if (!teamYearLookup.TryGetValue((sc.TeamId, sc.Year), out var teamYearId))
                {
                    throw new InvalidOperationException(
                        $"Geen TeamYear gevonden voor TeamId={sc.TeamId}, Year={sc.Year}.");
                }

                var citKey = (competitorKey, teamYearId);

                var teamYear = await _db.TeamYear.FirstAsync(ty => ty.TeamYearId == teamYearId);

                if (!competitorInTeamSet.Contains(citKey))
                {
                    newCompetitorInTeams.Add(new CompetitorInTeam
                    {
                        Competitor = competitor,
                        TeamYearId = teamYearId
                    });

                    competitorInTeamSet.Add(citKey);
                }

                sc.ProcessedAt = DateTime.UtcNow;
            }

            if (newCountries.Count > 0)
                await _db.Countries.AddRangeAsync(newCountries);

            if (newCompetitors.Count > 0)
                await _db.Competitors.AddRangeAsync(newCompetitors);

            if (newCompetitorInTeams.Count > 0)
                await _db.CompetitorInTeams.AddRangeAsync(newCompetitorInTeams);

            await _db.SaveChangesAsync();
        }

        public async Task RunRatingsScrapeAsync()
        {
            var batchId = Guid.NewGuid();

            var seasonYear = await _db.SeasonYears
                .Where(x => x.Active)
                .Select(x => x.Year)
                .SingleAsync();

            var category = await _db.RatingCategories
                .Where(x => x.IsActive)
                .OrderBy(x =>
                    x.ScrapeProgress == null
                        ? DateTime.MinValue
                        : x.ScrapeProgress.LastScrapeDate)
                .FirstOrDefaultAsync();

            if (category == null)
            {
                return;
            }

            var progress = await _db.RatingScrapeProgress
                .FirstOrDefaultAsync(x => x.RatingCategoryId == category.RatingCategoryId);

            var nextPage = progress == null ? 1 : progress.LastPage + 1;

            if (nextPage > category.MaxPages)
            {
                nextPage = 1;
            }

            var ratings = await _cyclingFlashScraper.ScrapePageResultAsync(category.Code, nextPage, DateTime.UtcNow);

            await SaveScrapeRatingsAsync(ratings, batchId);

            await ProcessRatingsAsync(batchId, seasonYear);

            if (progress == null)
            {
                progress = new RatingScrapeProgress
                {
                    RatingCategoryId = category.RatingCategoryId
                };

                _db.RatingScrapeProgress.Add(progress);
            }

            progress.LastPage = nextPage;
            progress.LastScrapeDate = DateTime.UtcNow;

            await _db.SaveChangesAsync();
        }

        public async Task RunRatingCompetitorScrapeAsync(int competitorId)
        {
            var competitor = await _db.Competitors
                .FirstAsync(x => x.CompetitorId == competitorId);

            var seasonYear = await _db.SeasonYears
                 .Where(x => x.Active)
                 .Select(x => x.Year)
                .SingleAsync();

            if (string.IsNullOrWhiteSpace(competitor.CyclingFlashScraperName)) 
            { 
                throw new InvalidOperationException("Competitor heeft geen CyclingFlash profiel."); 
            }

            var batchId = Guid.NewGuid();

            var ratings = await _cyclingFlashScraper.ScrapeCompetitorRatingsAsync(
                competitor.CyclingFlashScraperName, 
                DateTime.UtcNow);

            await SaveScrapeRatingsAsync(ratings, batchId);

            await _db.SaveChangesAsync();

            await ProcessRatingsAsync(batchId, seasonYear);

            competitor.CyclingFlashLastScraped = DateTime.UtcNow;

            await _db.SaveChangesAsync();
        }

        /// <summary>
        /// </summary>
        /// <param name="eventId"></param>
        /// <param name="scrapedEntries"></param>
        /// <returns></returns>
        public async Task SyncStartlistAsync(int eventId, List<ScrapedStartlistEntry> scrapedEntries)
        {
            var eventEntity = await _db.Events
                .FirstOrDefaultAsync(e => e.EventId == eventId);

            if (eventEntity == null)
                throw new Exception($"Event {eventId} niet gevonden");

            var eventYear = eventEntity.EventYear;

            var eventTeamIds = await _db.EventTeam
                .Where(et => et.EventId == eventId)
                .Select(et => et.TeamId)
                .ToListAsync();

            if (!eventTeamIds.Any())
            {
                throw new InvalidOperationException(
                    "Geen teams geselecteerd voor dit evenement.");
            }

            var competitorInTeams = await _db.CompetitorInTeams
                .Include(cit => cit.Competitor)
                .Include(cit => cit.TeamYear)
                    .ThenInclude(ty => ty.SeasonYear)
                .Include(cit => cit.TeamYear)
                    .ThenInclude(ty => ty.Team)
                .Where(cit =>
                    cit.TeamYear.SeasonYear.Year == eventYear &&
                    eventTeamIds.Contains(cit.TeamYear.TeamId))
                .ToListAsync();

            var existingEntries = await _db.CompetitorsInEvent
                .Where(cie => cie.EventId == eventId)
                .ToListAsync();

            var existingLookup = existingEntries
                .ToDictionary(e => e.CompetitorInTeamId);


            var byPcsAndTeam =
                competitorInTeams
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x.Competitor.PcsName) &&
                    !string.IsNullOrWhiteSpace(x.TeamYear.Team.PcsName))
                .GroupBy(x =>
                    $"{x.Competitor.PcsName!.ToLowerInvariant()}|{x.TeamYear.Team.PcsName!.ToLowerInvariant()}")
                .ToDictionary(g => g.Key, g => g.First());

            var byPcs =
                competitorInTeams
                .Where(x =>
                !string.IsNullOrWhiteSpace(x.Competitor.PcsName))
                .GroupBy(x =>
                    x.Competitor.PcsName.ToLower())
                .ToDictionary(g => g.Key, g => g.First());

            var byNameAndTeam =
                competitorInTeams
                .GroupBy(x =>
                    $"{NormalizeName($"{x.Competitor.LastName} {x.Competitor.FirstName}")}|{NormalizeName(x.TeamYear.Name)}")
                .ToDictionary(g => g.Key, g => g.First());

            var byName =
                competitorInTeams
                .GroupBy(x =>
                    NormalizeName($"{x.Competitor.LastName} {x.Competitor.FirstName}"))
                .ToDictionary(g => g.Key, g => g.First());

            var processedCompetitorInTeamIds =
                new HashSet<int>();

            int added = 0;
            int updated = 0;
            int unmatched = 0;

            foreach (var scraped in scrapedEntries)
            {
                if (string.IsNullOrWhiteSpace(scraped.TeamPcsName))
                {
                    _logger.LogWarning(
                        "Missing TeamPcsName for rider: {Rider} ({Pcs})",
                        scraped.RiderName,
                        scraped.PcsName);
                }

                var competitorInTeam = FindCompetitorInTeam(scraped, byPcsAndTeam, byPcs, byNameAndTeam, byName);

                if (competitorInTeam == null)
                {
                    unmatched++;

                    _logger.LogWarning(
                        "Geen match voor: {Rider} ({PcsName})",
                        scraped.RiderName,
                        scraped.PcsName);

                    continue;
                }

                processedCompetitorInTeamIds.Add(competitorInTeam.Id);

                if (string.IsNullOrWhiteSpace(
                    competitorInTeam.Competitor.PcsName)
                    && !string.IsNullOrWhiteSpace(scraped.PcsName))
                {
                    competitorInTeam.Competitor.PcsName = scraped.PcsName;
                }

                if (existingLookup.TryGetValue(
                    competitorInTeam.Id,
                    out var existing))
                {
                    existing.EventNumber = scraped.BibNumber ?? 0;
                    existing.InSelectie = true;
                    existing.RemovedFromStartList = false;

                    updated++;
                }
                else
                {
                    _db.CompetitorsInEvent.Add(new CompetitorsInEvent
                    {
                        EventId = eventId,
                        CompetitorInTeamId = competitorInTeam.Id,
                        EventNumber = scraped.BibNumber ?? 0,
                        InSelectie = true,
                        OutOfCompetition = false,
                        RemovedFromStartList = false
                    });

                    added++;
                }
            }

            var obsoleteEntries = existingEntries
                .Where(e => !processedCompetitorInTeamIds.Contains(e.CompetitorInTeamId))
                .ToList();

            if (obsoleteEntries.Any())
            {
                foreach (var entry in obsoleteEntries)
                {
                    entry.InSelectie = false;
                    entry.RemovedFromStartList = true;
                    entry.EventNumber = 0;

                    _logger.LogInformation(
                       "Renner verwijderd van startlijst: CompetitorInTeamId={CompetitorInTeamId}",
                        entry.CompetitorInTeamId);
                }
            }

            await _db.SaveChangesAsync();
            _logger.LogInformation(
                "Startlist sync EventId {EventId}: toegevoegd={Added}, bijgewerkt={Updated}, verwijderd={Removed}, unmatched={Unmatched}",
                eventId,
                added,
                updated,
                obsoleteEntries.Count,
                unmatched);

        }

        public async Task RefreshStartlistAsync(int eventId)
        {
            var eventEntity = await _db.Events
                .FirstOrDefaultAsync(e => e.EventId == eventId);

            if (eventEntity == null)
                throw new Exception($"Event {eventId} niet gevonden");

            var url =
                $"https://www.procyclingstats.com/race/{eventEntity.EventCode}/{eventEntity.EventYear}/startlist";

            _logger.LogInformation(
                "Startlist synchronisatie gestart voor EventId {EventId}",
                eventId);

            var scrapedEntries = await _pcsScraper.ScrapeStartlistAsync(url);

            _logger.LogInformation(
                "{Count} renners gescrapet",
                scrapedEntries.Count);

            await SyncStartlistAsync(
                eventId,
                scrapedEntries);
        }


        private Task<List<ScrapedStageResult>> ScrapeStageResultsAsync(string url, int topN, int eventId)
        {
            return _pcsScraper.ScrapeStageResultsAsync(url, topN, eventId);
        }


        private Task<List<int>> ScrapeDropoutsAsync(string url)
        {
            return _pcsScraper.ScrapeDropoutBibsAsync(url);
        }

        private async Task<int> GetIdForPositon(int configuratieId, int position)
        {
            var configurationItem = await _db.ConfigurationItems.FirstOrDefaultAsync(ci =>
                ci.Position == position &&
                ci.ConfigurationId == configuratieId);

            return configurationItem?.Id ?? 0;
        }

        private static string NormalizeName(string name)
        {
            return name
                .Trim()
                .ToLowerInvariant()
                .Replace("-", "")
                .Replace(" ", "");
        }

        private CompetitorInTeam? FindCompetitorInTeam(
            ScrapedStartlistEntry scraped,
            Dictionary<string, CompetitorInTeam> byPcsAndTeam,
            Dictionary<string, CompetitorInTeam> byPcs,
            Dictionary<string, CompetitorInTeam> byNameAndTeam,
            Dictionary<string, CompetitorInTeam> byName)
        {
            // 1. PCS Rider + Team

            if (!string.IsNullOrWhiteSpace(scraped.PcsName) &&
                !string.IsNullOrWhiteSpace(scraped.TeamPcsName))
            {
                var key =
                    $"{scraped.PcsName.ToLower()}|{scraped.TeamPcsName.ToLower()}";

                if (byPcsAndTeam.TryGetValue(key, out var match))
                    return match;
            }

            // 2. PCS Rider

            if (!string.IsNullOrWhiteSpace(scraped.PcsName))
            {
                if (byPcs.TryGetValue(
                        scraped.PcsName.ToLower(),
                        out var match))
                    return match;
            }

            // 3. Naam + Team

            var nameTeamKey =
                $"{NormalizeName(scraped.RiderName)}|{NormalizeName(scraped.TeamName)}";

            if (byNameAndTeam.TryGetValue(
                    nameTeamKey,
                    out var nameTeamMatch))
                return nameTeamMatch;

            // 4. Naam

            if (byName.TryGetValue(
                    NormalizeName(scraped.RiderName),
                    out var nameMatch))
                return nameMatch;

            return null;
        }

        private async Task SaveScrapeRatingsAsync(List<ScrapeCompetitorRating> ratings, Guid batchId)
        {
            foreach (var rating in ratings)
            {
                rating.ImportedAt = DateTime.UtcNow;
                rating.Processed = false;
                rating.BatchId = batchId;

                _db.ScrapeCompetitorRatings.Add(rating);
            }

            await _db.SaveChangesAsync();
        }

        public async Task ProcessRatingsAsync(Guid batchId, int seasonYear)
        {
            var ratings = await _db.ScrapeCompetitorRatings
                .Where(x => x.BatchId == batchId && !x.Processed)
                .ToListAsync();

            var competitors = await _db.Competitors
                .Where(c => c.CompetitorInTeams
                    .Any(cit => cit.TeamYear.Year == seasonYear))
                .ToListAsync();

            var nameLookup = competitors
                .ToDictionary(
                    x => Normalize($"{x.FirstName} {x.LastName}"),
                    x => x);

            var profileLookup = competitors
                .Where(x => !string.IsNullOrWhiteSpace(x.CyclingFlashScraperName))
                .ToDictionary(
                    x => x.CyclingFlashScraperName!, 
                    x => x);

            var categories = (await _db.RatingCategories
                    .ToListAsync())
                .ToDictionary(
                    x => x.Code,
                    x => x.RatingCategoryId,
                    StringComparer.OrdinalIgnoreCase);

            foreach (var rating in ratings) 
            { 
                try 
                { 
                    var competitor = FindCompetitor(rating, nameLookup, profileLookup); 
                    if (competitor == null) 
                    { 
                        continue; 
                    }

                    if (!string.IsNullOrWhiteSpace(rating.ProfileUrl) &&
                         competitor.CyclingFlashScraperName != rating.ProfileUrl)
                    {
                        competitor.CyclingFlashScraperName = rating.ProfileUrl;
                    }

                    if (!categories.TryGetValue(rating.RatingCategoryCode, out var categoryId))
                    {
                        _logger.LogWarning("Onbekende ratingcategorie {Code}", rating.RatingCategoryCode);
                        continue;
                    }

                    await UpdateCompetitorRatingAsync( competitor, rating, categoryId); 
                    
                    rating.Processed = true; 
                } 
                catch (Exception ex) 
                { 
                    _logger.LogError( ex, "Fout bij verwerken van rating voor {Name}", rating.CompetitorName); 
                } 
            } 
            await _db.SaveChangesAsync(); 
        } 
        
        private Competitor? FindCompetitor( 
            ScrapeCompetitorRating rating, 
            Dictionary<string, Competitor> nameLookup, 
            Dictionary<string, Competitor> profileLookup) 
        {
            // 1. Eerst op profiel-URL
            if (!string.IsNullOrWhiteSpace(rating.ProfileUrl) && 
                profileLookup.TryGetValue(rating.ProfileUrl, out var byProfile)) 
            { 
                return byProfile; 
            }
            // 2. Exacte volledige naam
            var key = Normalize(rating.CompetitorName); 
            
            if (nameLookup.TryGetValue(key, out var competitor)) 
            { 
                return competitor; 
            } 
            
            // 3. Spaanse dubbele achternaam: 
            // "Einer Rubio Reyes" -> "Einer Rubio"
            var parts = rating.CompetitorName 
                .Split(' ', StringSplitOptions.RemoveEmptyEntries); 
            
            if (parts.Length >= 3) 
            { 
                var shortKey = Normalize($"{parts[0]} {parts[1]}"); 
                if (nameLookup.TryGetValue(shortKey, out competitor)) 
                { 
                    return competitor; 
                } 
            } 
            _logger.LogWarning( "Geen competitor match voor '{Name}'", rating.CompetitorName); 
            return null; 
        } 
        
        private static string Normalize(string value) 
        { 
            if (string.IsNullOrWhiteSpace(value)) 
                return string.Empty; 
            var normalized = value 
                .Trim() 
                .ToLowerInvariant() 
                .Normalize(NormalizationForm.FormD); 
            var sb = new StringBuilder(); 
            foreach (var c in normalized) 
            { 
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) 
                { 
                    sb.Append(c); 
                } 
            } 
            return sb.ToString() 
                .Normalize(NormalizationForm.FormC); 
        } 
        
        private async Task UpdateCompetitorRatingAsync( 
            Competitor competitor, 
            ScrapeCompetitorRating scrapeRating, 
            int ratingCategoryId) 
        { 
            var competitorRating = await _db.CompetitorRatings 
                .FirstOrDefaultAsync(x => x.CompetitorId == competitor.CompetitorId && x.RatingCategoryId == ratingCategoryId); 
            
            if (competitorRating == null) 
            { 
                competitorRating = new CompetitorRating 
                { 
                    CompetitorId = competitor.CompetitorId, 
                    Competitor = competitor,
                    RatingCategoryId = ratingCategoryId,
                    RatingCategory =  await _db.RatingCategories.FirstAsync(x => x.RatingCategoryId == ratingCategoryId)
                }; 
                
                _db.CompetitorRatings.Add(competitorRating); 
            } 
            competitorRating.Rating = scrapeRating.Rating; 
            competitorRating.RatingDate = scrapeRating.RatingDate; 
        }
    }
}
