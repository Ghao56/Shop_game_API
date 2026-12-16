namespace GameShopApi.Models;

public class Player
{
    public int PlayerId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public int Gold { get; set; }
    public string Role { get; set; } = "Player";
    public bool IsLocked { get; set; }
    public int TokenVersion { get; set; }
}

public class Item
{
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public int Price { get; set; }
    public int Stock { get; set; }
    public bool IsActive { get; set; }
}

public class Inventory
{
    public int PlayerId { get; set; }
    public int ItemId { get; set; }
    public int Quantity { get; set; }

    public Player? Player { get; set; }
    public Item? Item { get; set; }
}

public class Purchase
{
    public int PurchaseId { get; set; }
    public int PlayerId { get; set; }
    public int ItemId { get; set; }
    public int Quantity { get; set; }
    public int UnitPrice { get; set; }
    public int TotalPrice { get; set; }
    public DateTime CreatedAt { get; set; }

    public Player? Player { get; set; }
    public Item? Item { get; set; }
}
