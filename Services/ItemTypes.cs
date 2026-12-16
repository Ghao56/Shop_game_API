namespace GameShopApi.Services;

public static class ItemTypes
{
    public static string? Normalize(string? type)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            return null;
        }

        foreach (var valid in new[] { "Weapon", "Armor", "Potion" })
        {
            if (string.Equals(valid, type.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return valid;
            }
        }

        return null;
    }
}
