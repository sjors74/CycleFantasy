using System.Text;
using CycleManager.Domain.Dto;
using CycleManager.Domain.Models;
using CycleManager.Services.Helpers;
using CycleManager.Services.Interfaces;
using Domain.Context;
using Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace CycleManager.Services;

public sealed class ManualCompetitorImportService : ICompetitorImportService
{
    private readonly ApplicationDbContext _db;

    public ManualCompetitorImportService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<CompetitorImportResult> ImportCsvAsync(
        Stream csvStream,
        int teamYearId,
        CancellationToken cancellationToken = default)
    {
        if (csvStream == null || !csvStream.CanRead)
            throw new ArgumentException("Het CSV-bestand kan niet worden gelezen.", nameof(csvStream));

        var teamYear = await _db.TeamYear
            .Include(ty => ty.CompetitorInTeams)
            .FirstOrDefaultAsync(ty => ty.TeamYearId == teamYearId, cancellationToken);

        if (teamYear == null)
            throw new KeyNotFoundException($"Teamjaar {teamYearId} bestaat niet.");

        var records = await ParseCsvAsync(csvStream, cancellationToken);
        var competitors = await _db.Competitors
            .Include(c => c.CompetitorInTeams)
            .ToListAsync(cancellationToken);
        var countries = await _db.Countries.ToListAsync(cancellationToken);

        var countriesByCode = countries.ToDictionary(
            c => c.CountryNameShort,
            StringComparer.OrdinalIgnoreCase);
        var result = new CompetitorImportResult();

        foreach (var record in records)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var country = GetOrCreateCountry(record.CountryCode, countriesByCode);
            var competitor = FindCompetitor(competitors, record, country.CountryId);
            var (firstName, lastName) = GetCompetitorName(record);

            if (competitor == null)
            {
                competitor = new Competitor
                {
                    FirstName = firstName,
                    LastName = lastName,
                    CountryId = country.CountryId,
                    PcsName = record.ProfileName ?? string.Empty,
                    PcsScraperName = record.ExternalName
                };
                _db.Competitors.Add(competitor);
                competitors.Add(competitor);
                result.Imported++;
            }
            else
            {
                var changed = false;
                var hasPcsIdentity =
                    !string.IsNullOrWhiteSpace(competitor.PcsName) &&
                    !string.IsNullOrWhiteSpace(competitor.PcsScraperName);

                if (!hasPcsIdentity &&
                    !string.Equals(competitor.FirstName, firstName, StringComparison.Ordinal))
                {
                    competitor.FirstName = firstName;
                    changed = true;
                }

                if (!hasPcsIdentity &&
                    !string.Equals(competitor.LastName, lastName, StringComparison.Ordinal))
                {
                    competitor.LastName = lastName;
                    changed = true;
                }

                if (competitor.CountryId != country.CountryId)
                {
                    competitor.CountryId = country.CountryId;
                    changed = true;
                }

                if (!string.IsNullOrWhiteSpace(record.ProfileName) &&
                    !string.Equals(competitor.PcsName, record.ProfileName, StringComparison.Ordinal))
                {
                    competitor.PcsName = record.ProfileName;
                    changed = true;
                }

                if (!string.IsNullOrWhiteSpace(record.ExternalName) &&
                    !string.Equals(competitor.PcsScraperName, record.ExternalName, StringComparison.Ordinal))
                {
                    competitor.PcsScraperName = record.ExternalName;
                    changed = true;
                }

                if (changed)
                    result.Updated++;
            }

            if (!teamYear.CompetitorInTeams.Any(cit => cit.CompetitorId == competitor.CompetitorId))
            {
                teamYear.CompetitorInTeams.Add(new CompetitorInTeam
                {
                    Competitor = competitor,
                    TeamYear = teamYear
                });
                result.Linked++;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return result;
    }

    public async Task<CompetitorImportResult> ImportCsvTextAsync(
        string csvText,
        int teamYearId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(csvText))
            throw new ArgumentException("De geplakte CSV-tekst is leeg.", nameof(csvText));

        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csvText));
        return await ImportCsvAsync(stream, teamYearId, cancellationToken);
    }

    private static (string FirstName, string LastName) GetCompetitorName(
        CyclingCompetitorRecord record)
    {
        if (!string.IsNullOrWhiteSpace(record.ExternalName))
        {
            var (firstName, lastName) = SplitNamesHelper.SplitName(record.ExternalName);
            return (
                SplitNamesHelper.FormatName(firstName),
                SplitNamesHelper.FormatName(lastName));
        }

        return (record.FirstName, record.LastName);
    }

    private static Competitor? FindCompetitor(
        IEnumerable<Competitor> competitors,
        CyclingCompetitorRecord record,
        int countryId)
    {
        if (!string.IsNullOrWhiteSpace(record.ProfileName))
        {
            var byProfile = competitors.FirstOrDefault(c =>
                string.Equals(c.PcsName, record.ProfileName, StringComparison.OrdinalIgnoreCase));
            if (byProfile != null)
                return byProfile;
        }

        if (!string.IsNullOrWhiteSpace(record.ExternalName))
        {
            var byExternalName = competitors.FirstOrDefault(c =>
                string.Equals(c.PcsScraperName, record.ExternalName, StringComparison.OrdinalIgnoreCase));
            if (byExternalName != null)
                return byExternalName;
        }

        return competitors.FirstOrDefault(c =>
            string.Equals(c.FirstName, record.FirstName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(c.LastName, record.LastName, StringComparison.OrdinalIgnoreCase) &&
            c.CountryId == countryId);
    }

    private Country GetOrCreateCountry(
        string countryCode,
        IDictionary<string, Country> countriesByCode)
    {
        var normalizedCode = countryCode.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedCode))
            throw new FormatException("Elke rij moet een landcode bevatten.");

        if (countriesByCode.TryGetValue(normalizedCode, out var existing))
            return existing;

        var country = new Country
        {
            CountryNameShort = normalizedCode,
            CountryNameLong = CountryHelper.GetName(normalizedCode)
        };
        _db.Countries.Add(country);
        countriesByCode[normalizedCode] = country;
        return country;
    }

    private static async Task<IReadOnlyCollection<CyclingCompetitorRecord>> ParseCsvAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        var csvText = await ReadCsvTextAsync(stream, cancellationToken);
        using var reader = new StringReader(csvText);
        var headerLine = await reader.ReadLineAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(headerLine))
            throw new FormatException("Het CSV-bestand bevat geen kopregel.");

        var delimiter = DetectDelimiter(headerLine);
        var headers = ParseCsvRecord(headerLine, delimiter)
            .Select(NormalizeHeader)
            .ToList();

        var firstNameIndex = FindHeader(headers, "firstname", "voornaam");
        var lastNameIndex = FindHeader(headers, "lastname", "achternaam");
        var countryIndex = FindHeader(headers, "countrycode", "country", "land", "landcode");
        var externalNameIndex = FindHeader(headers, "pcsscrapername", "externalname", "scrapername");
        var profileNameIndex = FindHeader(headers, "pcsname", "profilename", "profile");

        if (firstNameIndex < 0 || lastNameIndex < 0 || countryIndex < 0)
            throw new FormatException(
                "De CSV moet de kolommen FirstName, LastName en CountryCode bevatten.");

        var records = new List<CyclingCompetitorRecord>();
        var lineNumber = 1;
        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var values = ParseCsvRecord(line, delimiter);
            var firstName = GetValue(values, firstNameIndex);
            var lastName = GetValue(values, lastNameIndex);
            var countryCode = GetValue(values, countryIndex);

            if (string.IsNullOrWhiteSpace(firstName) ||
                string.IsNullOrWhiteSpace(lastName) ||
                string.IsNullOrWhiteSpace(countryCode))
            {
                throw new FormatException($"Rij {lineNumber} mist voornaam, achternaam of landcode.");
            }

            records.Add(new CyclingCompetitorRecord(
                firstName.Trim(),
                lastName.Trim(),
                countryCode.Trim(),
                GetValue(values, externalNameIndex)?.Trim(),
                GetValue(values, profileNameIndex)?.Trim()));
        }

        return records;
    }

    private static async Task<string> ReadCsvTextAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        if (bytes.Length >= 3 &&
            bytes[0] == 0xEF &&
            bytes[1] == 0xBB &&
            bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }

        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1252).GetString(bytes);
        }
    }

    private static int FindHeader(IReadOnlyList<string> headers, params string[] names)
    {
        for (var i = 0; i < headers.Count; i++)
        {
            if (names.Contains(headers[i], StringComparer.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private static string NormalizeHeader(string value) =>
        new string(value.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    private static string? GetValue(IReadOnlyList<string> values, int index) =>
        index >= 0 && index < values.Count ? values[index] : null;

    private static List<string> ParseCsvRecord(string line, char delimiter)
    {
        var values = ParseLine(line, delimiter);
        if (values.Count == 1 && values[0].Contains(delimiter))
        {
            var value = values[0].Replace("\"\"", "\"");
            values = ParseLine(value, delimiter);
        }

        return values;
    }

    private static char DetectDelimiter(string line)
    {
        var semicolonCount = line.Count(c => c == ';');
        var commaCount = line.Count(c => c == ',');
        return semicolonCount >= commaCount ? ';' : ',';
    }

    private static List<string> ParseLine(string line, char delimiter)
    {
        var values = new List<string>();
        var value = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < line.Length; i++)
        {
            var character = line[i];
            if (character == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    value.Append('"');
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (character == delimiter && !quoted)
            {
                values.Add(value.ToString());
                value.Clear();
            }
            else
            {
                value.Append(character);
            }
        }

        values.Add(value.ToString());
        return values;
    }
}
