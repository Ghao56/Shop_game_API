using GameShopApi.Data;
using GameShopApi.Dtos;
using GameShopApi.Models;
using GameShopApi.Options;
using GameShopApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GameShopApi.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private const int ItemNameMaxLength = 50;

    private readonly AppDbContext _db;
    private readonly GameOptions _game;

    public AdminController(AppDbContext db, IOptions<GameOptions> gameOptions)
    {
        _db = db;
        _game = gameOptions.Value;
    }

    [HttpGet("items")]
    public async Task<IActionResult> GetItems([FromQuery] string? search)
    {
        var query = _db.Items.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();
            query = query.Where(i => i.ItemName.Contains(keyword));
        }

        var items = await query
            .OrderBy(i => i.ItemId)
            .Select(i => new AdminItemDto(i.ItemId, i.ItemName, i.Type, i.Price, i.Stock, i.IsActive))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost("items")]
    public async Task<IActionResult> CreateItem([FromBody] CreateItemRequest req)
    {
        var itemName = req.ItemName?.Trim() ?? string.Empty;
        if (itemName.Length == 0 || itemName.Length > ItemNameMaxLength)
        {
            throw new ApiException(400, $"Tên vật phẩm là bắt buộc và tối đa {ItemNameMaxLength} ký tự.");
        }

        var type = ItemTypes.Normalize(req.Type);
        if (type == null)
        {
            throw new ApiException(400, "Loại vật phẩm phải là Weapon, Armor hoặc Potion.");
        }

        if (req.Price == null || req.Price < _game.MinPrice || req.Price > _game.MaxPrice)
        {
            throw new ApiException(400, $"Giá vật phẩm phải từ {_game.MinPrice} đến {_game.MaxPrice}.");
        }

        if (req.Stock == null || req.Stock < 0)
        {
            throw new ApiException(400, "Số lượng tồn kho phải lớn hơn hoặc bằng 0.");
        }

        if (await _db.Items.AnyAsync(i => i.ItemName == itemName))
        {
            throw new ApiException(409, "Tên vật phẩm đã tồn tại.");
        }

        var item = new Item
        {
            ItemName = itemName,
            Type = type,
            Price = req.Price.Value,
            Stock = req.Stock.Value,
            IsActive = true
        };

        _db.Items.Add(item);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new ApiException(409, "Tên vật phẩm đã tồn tại.");
        }

        return StatusCode(StatusCodes.Status201Created,
            new AdminItemDto(item.ItemId, item.ItemName, item.Type, item.Price, item.Stock, item.IsActive));
    }

    [HttpPut("items/{id:int}")]
    public async Task<IActionResult> UpdateItem(int id, [FromBody] UpdateItemRequest req)
    {
        if (req.Price == null || req.Price < _game.MinPrice || req.Price > _game.MaxPrice)
        {
            throw new ApiException(400, $"Giá vật phẩm phải từ {_game.MinPrice} đến {_game.MaxPrice}.");
        }

        if (req.Stock == null || req.Stock < 0)
        {
            throw new ApiException(400, "Số lượng tồn kho phải lớn hơn hoặc bằng 0.");
        }

        if (req.IsActive == null)
        {
            throw new ApiException(400, "Trạng thái kinh doanh là bắt buộc.");
        }

        var item = await _db.Items.FirstOrDefaultAsync(i => i.ItemId == id);
        if (item == null)
        {
            throw new ApiException(404, "Không tìm thấy vật phẩm.");
        }

        item.Price = req.Price.Value;
        item.Stock = req.Stock.Value;
        item.IsActive = req.IsActive.Value;
        await _db.SaveChangesAsync();

        return Ok(new AdminItemDto(item.ItemId, item.ItemName, item.Type, item.Price, item.Stock, item.IsActive));
    }

    [HttpDelete("items/{id:int}")]
    public async Task<IActionResult> DeleteItem(int id)
    {
        var item = await _db.Items.FirstOrDefaultAsync(i => i.ItemId == id);
        if (item == null)
        {
            throw new ApiException(404, "Không tìm thấy vật phẩm.");
        }

        if (await _db.Purchases.AnyAsync(p => p.ItemId == id))
        {
            throw new ApiException(409, "Không thể xóa vật phẩm đã có lịch sử mua.");
        }

        if (await _db.Inventories.AnyAsync(i => i.ItemId == id))
        {
            throw new ApiException(409, "Không thể xóa vật phẩm đang có người chơi giữ.");
        }

        _db.Items.Remove(item);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new ApiException(409, "Không thể xóa vật phẩm đang được sử dụng.");
        }

        return Ok(new { message = "Xóa vật phẩm thành công." });
    }

    [HttpGet("players")]
    public async Task<IActionResult> GetPlayers([FromQuery] string? username)
    {
        var query = _db.Players.AsNoTracking().Where(p => p.Role == "Player");

        if (!string.IsNullOrWhiteSpace(username))
        {
            var keyword = username.Trim();
            query = query.Where(p => p.Username.Contains(keyword));
        }

        var players = await query
            .OrderBy(p => p.Username)
            .Select(p => new AdminPlayerDto(p.PlayerId, p.Username, p.DisplayName, p.Gold, p.IsLocked))
            .ToListAsync();

        return Ok(players);
    }

    [HttpPut("players/{id:int}/lock")]
    public async Task<IActionResult> SetPlayerLock(int id, [FromBody] LockPlayerRequest req)
    {
        if (req.IsLocked == null)
        {
            throw new ApiException(400, "Trạng thái khóa là bắt buộc.");
        }

        var player = await _db.Players.FirstOrDefaultAsync(p => p.PlayerId == id);
        if (player == null)
        {
            throw new ApiException(404, "Không tìm thấy người chơi.");
        }

        if (player.Role != "Player")
        {
            throw new ApiException(400, "Không thể khóa tài khoản Admin.");
        }

        player.IsLocked = req.IsLocked.Value;
        await _db.SaveChangesAsync();

        return Ok(new AdminPlayerDto(player.PlayerId, player.Username, player.DisplayName, player.Gold, player.IsLocked));
    }
}
