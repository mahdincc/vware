namespace VWare.SnappShop.Automation.Service.Options;

public sealed class SnappShopAutomationOptions
{
    public SnappShopMakeAllUnavailableOptions MakeAllUnavailable { get; set; } = new();
}

public sealed class SnappShopMakeAllUnavailableOptions
{
    public bool DryRun { get; set; } = true;

    public bool OnlyActiveProducts { get; set; } = true;

    public int BatchSize { get; set; } = 100;

    public int SampleSize { get; set; } = 5;

    public int DelayBetweenPagesMs { get; set; } = 1500;

    public int MaxPageRetries { get; set; } = 3;

    public int? MaxPages { get; set; }
}
