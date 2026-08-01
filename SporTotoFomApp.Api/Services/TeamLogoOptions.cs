namespace SporTotoFomApp.Api.Services;

public sealed class TeamLogoOptions
{
    public const string SectionName = "TeamLogos";

    public string CacheDirectory { get; set; } = "App_Data/team-logos";

    public string RequestPath { get; set; } = "/team-logos";

    public string? SourceUrlTemplate { get; set; }

    public bool LicenseConfirmed { get; set; }

    public int MaxFileSizeBytes { get; set; } = 1_048_576;
}
