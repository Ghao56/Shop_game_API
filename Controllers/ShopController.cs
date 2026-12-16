using System.Security.Claims;
using GameShopApi.Data;
using GameShopApi.Dtos;
using GameShopApi.Models;
using GameShopApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameShopApi.Controllers;

[ApiController]
[Route("api/shop")]
[Authorize(Roles = "Player")]
public class ShopController : ControllerBase
{
    private readonly AppDbContext _db;

    public ShopController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("items")]
    public async Task<IActionResult> GetShopItems([FromQuery] string? search, [FromQuery] string? type)
    {
        var query = _db.Items.AsNoTracking().Where(i => i.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();
            query = query.Where(i => i.ItemName.Contains(keyword));
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            var normalized = ItemTypes.Normalize(type);
            if (normalized == null)
            {
                throw new ApiException(400, "Loại vật phẩm không hợp lệ.");
            }

            query = query.Where(i => i.Type == normalized);
        }

        var items = await query
            .OrderBy(i => i.Price)
            .ThenBy(i => i.ItemId)
            .Select(i => new ShopItemDto(i.ItemId, i.ItemName, i.Type, i.Price, i.Stock))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("buy")]
    public async Task<IActionResult> Buy([FromBody] BuyRequest req)
    {
        if (req.ItemId == null || req.ItemId <= 0)
        {
            throw new ApiException(400, "ItemId không hợp lệ.");
        }

        if (req.Quantity == null || req.Quantity < 1 || req.Quantity > 99)
        {
            throw new ApiException(400, "Quantity phải từ 1 đến 99.");
        }

        var playerId = GetPlayerId();
        var itemId = req.ItemId.Value;
        var quantity = req.Quantity.Value;

        await using var tx = await _db.Database.BeginTransactionAsync();

        var item = await _db.Items.AsNoTracking().FirstOrDefaultAsync(i => i.ItemId == itemId);
        if (item == null)
        {
            throw new ApiException(404, "Không tìm thấy vật phẩm.");
        }

        if (!item.IsActive)
        {
            throw new ApiException(400, "Vật phẩm đã ngừng bán.");
        }

        var totalPrice = item.Price * quantity;

        var goldUpdated = await _db.Players
            .Where(p => p.PlayerId == playerId && !p.IsLocked && p.Gold >= totalPrice)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Gold, p => p.Gold - totalPrice));

        if (goldUpdated == 0)
        {
            throw new ApiException(400, "Không đủ Gold để mua vật phẩm.");
        }

        var stockUpdated = await _db.Items
            .Where(i => i.ItemId == itemId && i.IsActive && i.Stock >= quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Stock, i => i.Stock - quantity));

        if (stockUpdated == 0)
        {
            throw new ApiException(400, "Không đủ hàng trong kho.");
        }

        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO Inventory (PlayerId, ItemId, Quantity) VALUES ({playerId}, {itemId}, {quantity}) ON DUPLICATE KEY UPDATE Quantity = Quantity + {quantity}");

        _db.Purchases.Add(new Purchase
        {
            PlayerId = playerId,
            ItemId = itemId,
            Quantity = quantity,
            UnitPrice = item.Price,
            TotalPrice = totalPrice,
            CreatedAt = DateTime.Now
        });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var gold = await _db.Players.Where(p => p.PlayerId == playerId).Select(p => p.Gold).FirstAsync();
        var inventoryQuantity = await _db.Inventories
            .Where(i => i.PlayerId == playerId && i.ItemId == itemId)
            .Select(i => i.Quantity)
            .FirstAsync();

        return Ok(new BuyResultDto(gold, inventoryQuantity));
    }

    [HttpGet("inventory")]
    public async Task<IActionResult> GetInventory()
    {
        var playerId = GetPlayerId();
        var items = await (
                from inv in _db.Inventories.AsNoTracking()
                join item in _db.Items.AsNoTracking() on inv.ItemId equals item.ItemId
                where inv.PlayerId == playerId && inv.Quantity > 0
                orderby item.ItemName
                select new InventoryItemDto(item.ItemId, item.ItemName, item.Type, inv.Quantity))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("sell")]
    public async Task<IActionResult> Sell([FromBody] SellRequest req)
    {
        if (req.ItemId == null || req.ItemId <= 0)
        {
            throw new ApiException(400, "ItemId không hợp lệ.");
        }

        if (req.Quantity == null || req.Quantity <= 0)
        {
            throw new ApiException(400, "Quantity phải lớn hơn 0.");
        }

        var playerId = GetPlayerId();
        var itemId = req.ItemId.Value;
        var quantity = req.Quantity.Value;

        var item = await _db.Items.AsNoTracking().FirstOrDefaultAsync(i => i.ItemId == itemId);
        if (item == null)
        {
            throw new ApiException(404, "Không tìm thấy vật phẩm.");
        }

        var refundPerUnit = item.Price / 2;
        var totalRefund = refundPerUnit * quantity;

        await using var tx = await _db.Database.BeginTransactionAsync();

        var inventoryUpdated = await _db.Inventories
            .Where(i => i.PlayerId == playerId && i.ItemId == itemId && i.Quantity >= quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Quantity, i => i.Quantity - quantity));

        if (inventoryUpdated == 0)
        {
            throw new ApiException(400, "Bạn không có đủ vật phẩm trong kho để bán lại.");
        }

        await _db.Inventories
            .Where(i => i.PlayerId == playerId && i.ItemId == itemId && i.Quantity == 0)
            .ExecuteDeleteAsync();

        await _db.Players
            .Where(p => p.PlayerId == playerId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Gold, p => p.Gold + totalRefund));

        await _db.Items
            .Where(i => i.ItemId == itemId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Stock, i => i.Stock + quantity));

        await tx.CommitAsync();

        var gold = await _db.Players.Where(p => p.PlayerId == playerId).Select(p => p.Gold).FirstAsync();
        var remaining = await _db.Inventories
            .Where(i => i.PlayerId == playerId && i.ItemId == itemId)
            .Select(i => (int?)i.Quantity)
            .FirstOrDefaultAsync() ?? 0;

        return Ok(new SellResultDto(gold, remaining));
    }

    [HttpGet("purchases")]
    public async Task<IActionResult> GetPurchases()
    {
        var playerId = GetPlayerId();
        var purchases = await (
                from purchase in _db.Purchases.AsNoTracking()
                join item in _db.Items.AsNoTracking() on purchase.ItemId equals item.ItemId
                where purchase.PlayerId == playerId
                orderby purchase.CreatedAt descending, purchase.PurchaseId descending
                select new PurchaseDto(item.ItemName, purchase.Quantity, purchase.UnitPrice, purchase.TotalPrice, purchase.CreatedAt))
            .ToListAsync();

        return Ok(purchases);
    }

    private int GetPlayerId()
    {
        var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(value, out var id) ? id : throw new ApiException(401, "Phiên đăng nhập không hợp lệ.");
    }
}
