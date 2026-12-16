namespace GameShopApi.Dtos;

public record RegisterRequest(string? Username, string? Password, string? DisplayName);
public record LoginRequest(string? Username, string? Password);
public record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

public record BuyRequest(int? ItemId, int? Quantity);
public record SellRequest(int? ItemId, int? Quantity);

public record CreateItemRequest(string? ItemName, string? Type, int? Price, int? Stock);
public record UpdateItemRequest(int? Price, int? Stock, bool? IsActive);
public record LockPlayerRequest(bool? IsLocked);

public record AuthResponse(string Username, string DisplayName, string Role, int Gold);

public record ProfileDto(string Username, string DisplayName, int Gold, string Role, int TotalQuantity);

public record ShopItemDto(int ItemId, string ItemName, string Type, int Price, int Stock);

public record InventoryItemDto(int ItemId, string ItemName, string Type, int Quantity);

public record PurchaseDto(string ItemName, int Quantity, int UnitPrice, int TotalPrice, DateTime CreatedAt);

public record BuyResultDto(int Gold, int Quantity);
public record SellResultDto(int Gold, int Quantity);

public record AdminItemDto(int ItemId, string ItemName, string Type, int Price, int Stock, bool IsActive);

public record AdminPlayerDto(int PlayerId, string Username, string DisplayName, int Gold, bool IsLocked);
