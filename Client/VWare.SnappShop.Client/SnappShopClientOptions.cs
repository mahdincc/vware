namespace VWare.SnappShop.Client;

public sealed class SnappShopClientOptions
{
    public string BaseUrl { get; set; } = "https://apix.snappshop.ir";

    public string AutomationBaseUrl { get; set; } = "https://apix.snappshop.ir/automation/v1";

    /// <summary>
    /// Vendor id / shop code used in SnappShop calls.
    /// </summary>
    public string? VendorId { get; set; } = "q7eWZN";

    /// <summary>
    /// Optional shop code kept for backward compatibility with existing config keys.
    /// </summary>
    public string? ShopCode { get; set; } = "q7eWZN";

    public string Token { get; set; } =
        "eyJ0eXAiOiJKV1QiLCJhbGciOiJSUzI1NiJ9.eyJhdWQiOiIxMDQiLCJqdGkiOiI0NTM2MmFiZGExMjkzN2I1NWI2ODAxZjI3NjM5NGJhNzFkMDljZDBlMTY4ODQwYmNmMDM0ZWE1YzMwNjFhNzdjNzM2M2Y3NzMzMWZiMjg3MCIsImlhdCI6MTc2MjQ0MTQ5MC41Nzk0ODcsIm5iZiI6MTc2MjQ0MTQ5MC41Nzk0ODksImV4cCI6MTc5Mzk3NzQ5MC41NzA2MDIsInN1YiI6IjU1NyIsInNjb3BlcyI6W119.P4EBprz22dTG8yV8AenAEyULs6wocMIjXV8__t7Ah1KWyMlskpRkDh2lXsYPd2VyaU-lk02ycd48QTDf9xc5Y9yBjnQKRd6BD5ljceHdbE1Q4ILmfCEPZ7TQk8EPpJuhkg-4oOx3-5QUy-SGGUYv6vpf5Q9osMcFwTtYhCjTV8BS6hVKPJP0COFqoh6rHAnO8S_SRegkIJlxudZP66oegcce3q6PcNLN_K39lUGprPlQNS2BOAW5PmunCeDF9IMLOaY3ZxvNrwoNT0khSFIxE5sWLrNDzM2kyW-N0f4WU9fQSIqkdCJrr1o_rBtRBrivVLbgpsgwQF29g0pvPzILqmN9HAMlrws1bH2Dx8PTH7s-llLTAubsysfau8_X8BwECrZlDKsqqgcjM-ejHpi-wuFqr7NwOy-uT3XAnb4DD2_ovMW0ijali8hG44O4Z5nH3FSkWVmgdDmoxEr3LPrYC18L4ly1UOtOiMIHmQRubfy-knvOEuP9hlwlPkTHBDXioiuVPARVuroDgjlDBGBPPa5GpywlLtKSsfnyLVvyAO-NL70Evu_XLBULp7X_ruTOC7Re5919RS-pvZ2WhYjN2R2LgObiIHhe8p8o8st2Q0HAcPAg5JtNlUBhojnLTzidjNNqkDo0jeEU9wj8zA0Skoz-te0R88RQAQDZzqfxl3E";

    public string? UserAgent { get; set; } = "SNV_q7eWZN52fp6tqZ3wVD";

    public string? NameInSnappShop { get; set; } = "کوییک سل";

    public SnappShopAuthMode AuthMode { get; set; } = SnappShopAuthMode.TokenOnly;

    public string? OtpPhoneNumber { get; set; }
}
