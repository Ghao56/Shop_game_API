using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using GameShopApi.Data;
using GameShopApi.Dtos;
using GameShopApi.Models;
using GameShopApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace GameShopApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private const string CookieName = "access_token";
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;

    public AuthController(AppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest req)
    {
        var username = req.Username?.Trim() ?? string.Empty;
        var displayName = req.DisplayName?.Trim() ?? string.Empty;
        var password = req.Password ?? string.Empty;

        if (!Regex.IsMatch(username, "^[A-Za-z0-9]{4,20}$"))
        {
            throw new ApiException(400, "Username phải từ 4 đến 20 ký tự, chỉ gồm chữ cái không dấu và chữ số.");
        }

        if (password.Length < 6)
        {
            throw new ApiException(400, "Mật khẩu phải có ít nhất 6 ký tự.");
        }

        if (displayName.Length == 0 || displayName.Length > 50)
        {
            throw new ApiException(400, "Tên hiển thị là bắt buộc và tối đa 50 ký tự.");
        }

        if (await _db.Players.AnyAsync(p => p.Username == username))
        {
            throw new ApiException(409, "Username đã tồn tại.");
        }

        var player = new Player
        {
            Username = username,
            DisplayName = displayName,
            PasswordHash = PasswordHelper.Hash(password),
            Gold = 1000,
            Role = "Player",
            IsLocked = false,
            TokenVersion = 0
        };

        _db.Players.Add(player);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new ApiException(409, "Username đã tồn tại.");
        }

        return StatusCode(StatusCodes.Status201Created, new AuthResponse(player.Username, player.DisplayName, player.Role, player.Gold));
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var username = req.Username?.Trim() ?? string.Empty;
        var password = req.Password ?? string.Empty;

        if (username.Length == 0 || password.Length == 0)
        {
            throw new ApiException(400, "Username và mật khẩu là bắt buộc.");
        }

        var player = await _db.Players.FirstOrDefaultAsync(p => p.Username == username);
        if (player == null || !PasswordHelper.Verify(password, player.PasswordHash))
        {
            throw new ApiException(401, "Username hoặc mật khẩu không đúng.");
        }

        if (player.IsLocked)
        {
            throw new ApiException(403, "Tài khoản đã bị khóa");
        }

        var token = CreateToken(player);
        SetAuthCookie(token);

        return Ok(new AuthResponse(player.Username, player.DisplayName, player.Role, player.Gold));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var playerId = GetPlayerId();
        var player = await _db.Players.FirstOrDefaultAsync(p => p.PlayerId == playerId);
        if (player == null)
        {
            throw new ApiException(401, "Phiên đăng nhập không hợp lệ.");
        }

        player.TokenVersion++;
        await _db.SaveChangesAsync();
        DeleteAuthCookie();

        return Ok(new { message = "Đăng xuất thành công." });
    }

    private int GetPlayerId()
    {
        var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(value, out var id) ? id : throw new ApiException(401, "Phiên đăng nhập không hợp lệ.");
    }

    private string CreateToken(Player player)
    {
        var key = _config["Jwt:Key"] ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.");
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, player.PlayerId.ToString()),
            new(ClaimTypes.Name, player.Username),
            new(ClaimTypes.Role, player.Role),
            new("tokenVersion", player.TokenVersion.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private void SetAuthCookie(string token)
    {
        Response.Cookies.Append(CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Expires = DateTimeOffset.UtcNow.AddHours(8),
            Path = "/"
        });
    }

    private void DeleteAuthCookie()
    {
        Response.Cookies.Delete(CookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/"
        });
    }
}
