using System.Security.Claims;
using GameShopApi.Data;
using GameShopApi.Dtos;
using GameShopApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameShopApi.Controllers;

[ApiController]
[Route("api/account")]
[Authorize]
public class AccountController : ControllerBase
{
    private readonly AppDbContext _db;

    public AccountController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var playerId = GetPlayerId();
        var player = await _db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.PlayerId == playerId);
        if (player == null)
        {
            throw new ApiException(401, "Phiên đăng nhập không hợp lệ.");
        }

        var totalQuantity = await _db.Inventories
            .Where(i => i.PlayerId == playerId)
            .SumAsync(i => (int?)i.Quantity) ?? 0;

        return Ok(new ProfileDto(player.Username, player.DisplayName, player.Gold, player.Role, totalQuantity));
    }

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req)
    {
        var currentPassword = req.CurrentPassword ?? string.Empty;
        var newPassword = req.NewPassword ?? string.Empty;
        var playerId = GetPlayerId();

        if (currentPassword.Length == 0 || newPassword.Length == 0)
        {
            throw new ApiException(400, "Mật khẩu hiện tại và mật khẩu mới là bắt buộc.");
        }

        var player = await _db.Players.FirstOrDefaultAsync(p => p.PlayerId == playerId);
        if (player == null)
        {
            throw new ApiException(401, "Phiên đăng nhập không hợp lệ.");
        }

        if (!PasswordHelper.Verify(currentPassword, player.PasswordHash))
        {
            throw new ApiException(400, "Mật khẩu hiện tại không đúng.");
        }

        if (newPassword.Length < 6)
        {
            throw new ApiException(400, "Mật khẩu mới phải có ít nhất 6 ký tự.");
        }

        if (newPassword == currentPassword)
        {
            throw new ApiException(400, "Mật khẩu mới phải khác mật khẩu hiện tại.");
        }

        player.PasswordHash = PasswordHelper.Hash(newPassword);
        player.TokenVersion++;
        await _db.SaveChangesAsync();

        Response.Cookies.Delete("access_token", new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/"
        });

        return Ok(new { message = "Đổi mật khẩu thành công. Vui lòng đăng nhập lại." });
    }

    private int GetPlayerId()
    {
        var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(value, out var id) ? id : throw new ApiException(401, "Phiên đăng nhập không hợp lệ.");
    }
}
