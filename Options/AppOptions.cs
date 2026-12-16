namespace GameShopApi.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int ExpireHours { get; set; }
}

public sealed class GameOptions
{
    public const string SectionName = "Game";

    public int StartingGold { get; set; }
    public int MaxBuyQuantity { get; set; }
    public int SellRefundPercent { get; set; }
    public int MinPrice { get; set; }
    public int MaxPrice { get; set; }
    public int MinPasswordLength { get; set; }
    public string SeedPassword { get; set; } = string.Empty;
}

public sealed class MySqlOptions
{
    public const string SectionName = "MySql";

    public string ServerVersion { get; set; } = string.Empty;
}
