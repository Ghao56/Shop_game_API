using GameShopApi.Data;
using GameShopApi.Models;
using GameShopApi.Options;
using Microsoft.EntityFrameworkCore;

namespace GameShopApi.Services;

public static class SeedData
{
    public static async Task InitializeAsync(AppDbContext db, GameOptions options)
    {
        if (await db.Players.AnyAsync() || await db.Items.AnyAsync())
        {
            return;
        }

        var now = DateTime.Now;

        var admin = new Player
        {
            Username = "admin",
            DisplayName = "Quản trị viên",
            PasswordHash = PasswordHelper.Hash(options.SeedPassword),
            Gold = 0,
            Role = "Admin",
            IsLocked = false,
            TokenVersion = 0
        };

        var players = new[]
        {
            NewPlayer("player1", "Nguyễn Văn An", options),
            NewPlayer("player2", "Trần Thị Bình", options),
            NewPlayer("player3", "Lê Văn Cường", options),
            NewPlayer("player4", "Phạm Thị Dung", options),
            NewPlayer("player5", "Hoàng Văn Em", options)
        };

        var items = new[]
        {
            new Item { ItemName = "Kiếm Sắt", Type = "Weapon", Price = 200, Stock = 20, IsActive = true },
            new Item { ItemName = "Cung Gỗ", Type = "Weapon", Price = 350, Stock = 15, IsActive = true },
            new Item { ItemName = "Rìu Chiến", Type = "Weapon", Price = 500, Stock = 10, IsActive = true },
            new Item { ItemName = "Giáp Da", Type = "Armor", Price = 250, Stock = 12, IsActive = true },
            new Item { ItemName = "Giáp Sắt", Type = "Armor", Price = 600, Stock = 8, IsActive = true },
            new Item { ItemName = "Khiên Gỗ", Type = "Armor", Price = 150, Stock = 0, IsActive = true },
            new Item { ItemName = "Thuốc Hồi Máu", Type = "Potion", Price = 50, Stock = 100, IsActive = true },
            new Item { ItemName = "Bùa May Mắn", Type = "Potion", Price = 100, Stock = 30, IsActive = false }
        };

        db.Players.Add(admin);
        db.Players.AddRange(players);
        db.Items.AddRange(items);
        await db.SaveChangesAsync();

        var p1 = players[0];
        var p2 = players[1];
        var sword = items[0];
        var leather = items[3];
        var potion = items[6];

        db.Inventories.AddRange(
            new Inventory { PlayerId = p1.PlayerId, ItemId = sword.ItemId, Quantity = 2 },
            new Inventory { PlayerId = p1.PlayerId, ItemId = potion.ItemId, Quantity = 3 },
            new Inventory { PlayerId = p2.PlayerId, ItemId = leather.ItemId, Quantity = 1 }
        );

        db.Purchases.AddRange(
            new Purchase { PlayerId = p1.PlayerId, ItemId = sword.ItemId, Quantity = 2, UnitPrice = sword.Price, TotalPrice = sword.Price * 2, CreatedAt = now.AddDays(-3) },
            new Purchase { PlayerId = p1.PlayerId, ItemId = potion.ItemId, Quantity = 3, UnitPrice = potion.Price, TotalPrice = potion.Price * 3, CreatedAt = now.AddDays(-2) },
            new Purchase { PlayerId = p2.PlayerId, ItemId = leather.ItemId, Quantity = 1, UnitPrice = leather.Price, TotalPrice = leather.Price, CreatedAt = now.AddDays(-1) }
        );

        await db.SaveChangesAsync();
    }

    private static Player NewPlayer(string username, string displayName, GameOptions options) => new()
    {
        Username = username,
        DisplayName = displayName,
        PasswordHash = PasswordHelper.Hash(options.SeedPassword),
        Gold = options.StartingGold,
        Role = "Player",
        IsLocked = false,
        TokenVersion = 0
    };
}
