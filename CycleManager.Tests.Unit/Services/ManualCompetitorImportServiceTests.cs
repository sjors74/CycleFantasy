using CycleManager.Domain.Models;
using CycleManager.Services;
using Domain.Context;
using Domain.Models;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace CycleManager.Tests.Unit.Services;

public class ManualCompetitorImportServiceTests
{
    [Fact]
    public async Task ImportCsvAsync_CreatesCompetitorAndTeamLink()
    {
        await using var db = CreateContext();
        var season = new SeasonYear { SeasonYearId = 1, Year = 2027, Active = true };
        var teamYear = new TeamYear
        {
            TeamYearId = 1,
            SeasonYearId = season.SeasonYearId,
            SeasonYear = season,
            Name = "Test Team"
        };
        db.SeasonYears.Add(season);
        db.TeamYear.Add(teamYear);
        await db.SaveChangesAsync();

        await using var csv = new MemoryStream(
            Encoding.UTF8.GetBytes(
                "FirstName;LastName;CountryCode;PcsName;PcsScraperName\r\n" +
                "Jonas;Abrahamsen;NO;jonas-abrahamsen;ABRAHAMSEN Jonas"));

        var result = await new ManualCompetitorImportService(db)
            .ImportCsvAsync(csv, teamYear.TeamYearId);

        result.Imported.Should().Be(1);
        result.Linked.Should().Be(1);
        (await db.Competitors.CountAsync()).Should().Be(1);
        (await db.CompetitorInTeams.CountAsync()).Should().Be(1);

        var competitor = await db.Competitors.SingleAsync();
        competitor.PcsName.Should().Be("jonas-abrahamsen");
        competitor.PcsScraperName.Should().Be("ABRAHAMSEN Jonas");
        competitor.Country.CountryNameShort.Should().Be("NO");
    }

    [Fact]
    public async Task ImportCsvAsync_AcceptsRowsWrappedInAnAdditionalQuotePair()
    {
        await using var db = CreateContext();
        db.TeamYear.Add(new TeamYear
        {
            TeamYearId = 1,
            SeasonYearId = 1,
            SeasonYear = new SeasonYear { SeasonYearId = 1, Year = 2027 },
            Name = "Test Team"
        });
        await db.SaveChangesAsync();

        await using var csv = new MemoryStream(
            Encoding.UTF8.GetBytes(
                "\"FirstName;LastName;CountryCode;PcsName;PcsScraperName\"\r\n" +
                "\"Maurice;\"\"BALLERSTEDT\"\";\"\"DE\"\";\"\"maurice-ballerstedt\"\";\"\"BALLERSTEDT Maurice\"\"\""));

        var result = await new ManualCompetitorImportService(db)
            .ImportCsvAsync(csv, 1);

        result.Imported.Should().Be(1);
        (await db.Competitors.SingleAsync()).LastName.Should().Be("Ballerstedt");
    }

    [Fact]
    public async Task ImportCsvAsync_UsesPcsScraperNameForCompoundLastName()
    {
        await using var db = CreateContext();
        db.TeamYear.Add(new TeamYear
        {
            TeamYearId = 1,
            SeasonYearId = 1,
            SeasonYear = new SeasonYear { SeasonYearId = 1, Year = 2027 },
            Name = "Test Team"
        });
        await db.SaveChangesAsync();

        await using var csv = new MemoryStream(
            Encoding.UTF8.GetBytes(
                "FirstName;LastName;CountryCode;PcsName;PcsScraperName\r\n" +
                "VYLDER Lindsay;DE;BE;lindsay-de-vylder;DE VYLDER Lindsay"));

        await new ManualCompetitorImportService(db).ImportCsvAsync(csv, 1);

        var competitor = await db.Competitors.SingleAsync();
        competitor.FirstName.Should().Be("Lindsay");
        competitor.LastName.Should().Be("de Vylder");
    }

    [Fact]
    public async Task ImportCsvAsync_ReadsAnsiCharacters()
    {
        await using var db = CreateContext();
        db.TeamYear.Add(new TeamYear
        {
            TeamYearId = 1,
            SeasonYearId = 1,
            SeasonYear = new SeasonYear { SeasonYearId = 1, Year = 2027 },
            Name = "Test Team"
        });
        await db.SaveChangesAsync();

        await using var csv = new MemoryStream(
            Encoding.Latin1.GetBytes(
                "FirstName;LastName;CountryCode;PcsName;PcsScraperName\r\n" +
                "Gregor;MÜHLBERGER;AT;gregor-muhlberger;MÜHLBERGER Gregor"));

        await new ManualCompetitorImportService(db).ImportCsvAsync(csv, 1);

        var competitor = await db.Competitors.SingleAsync();
        competitor.FirstName.Should().Be("Gregor");
        competitor.LastName.Should().Be("Mühlberger");
    }

    [Fact]
    public async Task ImportCsvAsync_PreservesCapitalizationAfterHyphen()
    {
        await using var db = CreateContext();
        db.TeamYear.Add(new TeamYear
        {
            TeamYearId = 1,
            SeasonYearId = 1,
            SeasonYear = new SeasonYear { SeasonYearId = 1, Year = 2027 },
            Name = "Test Team"
        });
        await db.SaveChangesAsync();

        await using var csv = new MemoryStream(
            Encoding.UTF8.GetBytes(
                "FirstName;LastName;CountryCode;PcsName;PcsScraperName\r\n" +
                "Valentin;PARET-PEINTRE;FR;valentin-paret-peintre;PARET-PEINTRE Valentin"));

        await new ManualCompetitorImportService(db).ImportCsvAsync(csv, 1);

        var competitor = await db.Competitors.SingleAsync();
        competitor.FirstName.Should().Be("Valentin");
        competitor.LastName.Should().Be("Paret-Peintre");
        competitor.PcsName.Should().Be("valentin-paret-peintre");
        competitor.PcsScraperName.Should().Be("PARET-PEINTRE Valentin");
    }

    [Fact]
    public async Task ImportCsvAsync_DoesNotChangeExistingNamesWhenPcsIdentityIsKnown()
    {
        await using var db = CreateContext();
        db.TeamYear.Add(new TeamYear
        {
            TeamYearId = 1,
            SeasonYearId = 1,
            SeasonYear = new SeasonYear { SeasonYearId = 1, Year = 2027 },
            Name = "Test Team"
        });
        db.Competitors.Add(new Competitor
        {
            CompetitorId = 10,
            FirstName = "Valentin",
            LastName = "Paret-Peintre",
            CountryId = 1,
            PcsName = "valentin-paret-peintre",
            PcsScraperName = "PARET-PEINTRE Valentin"
        });
        db.Countries.Add(new Country
        {
            CountryId = 1,
            CountryNameShort = "FR",
            CountryNameLong = "Frankrijk"
        });
        await db.SaveChangesAsync();

        await using var csv = new MemoryStream(
            Encoding.UTF8.GetBytes(
                "FirstName;LastName;CountryCode;PcsName;PcsScraperName\r\n" +
                "Valentin;PARET-PEINTRE;FR;valentin-paret-peintre;PARET-PEINTRE Valentin"));

        await new ManualCompetitorImportService(db).ImportCsvAsync(csv, 1);

        var competitor = await db.Competitors.SingleAsync();
        competitor.FirstName.Should().Be("Valentin");
        competitor.LastName.Should().Be("Paret-Peintre");
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }
}
