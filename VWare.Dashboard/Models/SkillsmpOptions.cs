namespace VWare.Dashboard.Models;

public sealed class SkillsmpOptions
{
    public const string SectionName = "Skillsmp";

    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://skillsmp.com/api/v1";
    public int TimeoutSeconds { get; set; } = 30;
}
