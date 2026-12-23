namespace CycleManager.Domain.Dto;

public sealed record CyclingCompetitorRecord(
    string FirstName,
    string LastName,
    string CountryCode,
    string? ExternalName = null,
    string? ProfileName = null);
