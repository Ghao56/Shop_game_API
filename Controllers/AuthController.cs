using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using GameShopApi.Data;
using GameShopApi.Dtos;
using GameShopApi.Extensions;
using GameShopApi.Models;
using GameShopApi.Options;
using GameShopApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace GameShopApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private const int UsernameMinLength = 4;
    private const int UsernameMaxLength = 20;
    private const int DisplayNameMaxLength = 50;

    private readonly AppDbContext _db;
    private readonly JwtOptions _jwt;
    private readonly GameOptions _game;

    public AuthController(AppDbContext db, IOptions<JwtOptions> jwtOptions, IOptions<GameOptions> gameOptions)
    {
        _db = db;
        _jwt = jwtOptions.Value;
        _game = gameOptions.Value;
    }

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest req)
    {
        var username = req.Username?.Trim() ?? string.Empty;
        var displayName = req.DisplayName?.Trim() ?? string.Empty;
        var password = req.Password ?? string.Empty;

        if (!Regex.IsMatch(username, $"^[A-Za-z0-9]{{{UsernameMinLength},{UsernameMaxLength}}}$"))
        {
            throw new ApiException(400, $"Username phải từ {UsernameMinLength} đến {UsernameMaxLength} ký tự, chỉ gồm chữ cái không dấu và chữ số.");
        }

        if (password.Length < _game.MinPasswordLength)
        {
            throw new ApiException(400, $"Mật khẩu phải có ít nhất {_game.MinPasswordLength} ký tự.");
        }

        if (displayName.Length == 0 || displayName.Length > DisplayNameMaxLength)
        {
            throw new ApiException(400, $"Tên hiển thị là bắt buộc và tối đa {DisplayNameMaxLength} ký tự.");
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
            Gold = _game.StartingGold,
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
        AuthCookie.Set(Response, Request, token, DateTimeOffset.UtcNow.AddHours(_jwt.ExpireHours));

        return Ok(new AuthResponse(player.Username, player.DisplayName, player.Role, player.Gold));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var playerId = User.GetPlayerId();
        var player = await _db.Players.FirstOrDefaultAsync(p => p.PlayerId == playerId);
        if (player == null)
        {
            throw new ApiException(401, "Phiên đăng nhập không hợp lệ.");
        }

        player.TokenVersion++;
        await _db.SaveChangesAsync();
        AuthCookie.Delete(Response, Request);

        return Ok(new { message = "Đăng xuất thành công." });
    }

    private string CreateToken(Player player)
    {
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key)), SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, player.PlayerId.ToString()),
            new(ClaimTypes.Name, player.Username),
            new(ClaimTypes.Role, player.Role),
            new("tokenVersion", player.TokenVersion.ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddHours(_jwt.ExpireHours),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
