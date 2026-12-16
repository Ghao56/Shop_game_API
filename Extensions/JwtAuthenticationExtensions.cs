using System.Security.Claims;
using System.Text;
using GameShopApi.Data;
using GameShopApi.Options;
using GameShopApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace GameShopApi.Extensions;

public static class JwtAuthenticationExtensions
{
    public static IServiceCollection AddJwtCookieAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                if (string.IsNullOrWhiteSpace(jwt.Key))
                {
                    throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.");
                }

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = ClaimTypes.Name,
                    RoleClaimType = ClaimTypes.Role
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (context.Request.Cookies.TryGetValue(AuthCookie.Name, out var token))
                        {
                            context.Token = token;
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async context =>
                    {
                        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                        var idValue = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                        var versionValue = context.Principal?.FindFirst("tokenVersion")?.Value;

                        if (!int.TryParse(idValue, out var playerId) || !int.TryParse(versionValue, out var tokenVersion))
                        {
                            context.Fail("Token không hợp lệ.");
                            return;
                        }

                        var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.PlayerId == playerId);
                        if (player == null || player.TokenVersion != tokenVersion)
                        {
                            context.Fail("Phiên đăng nhập đã hết hiệu lực.");
                            return;
                        }

                        if (player.IsLocked)
                        {
                            context.HttpContext.Items["Locked"] = true;
                            context.Fail("Tài khoản đã bị khóa");
                        }
                    },
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        var locked = context.HttpContext.Items.ContainsKey("Locked");
                        var message = locked
                            ? "Tài khoản đã bị khóa"
                            : "Bạn chưa đăng nhập hoặc phiên đăng nhập không hợp lệ.";
                        await ApiJson.WriteErrorAsync(
                            context.Response,
                            locked ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized,
                            message);
                    },
                    OnForbidden = context => ApiJson.WriteErrorAsync(
                        context.Response,
                        StatusCodes.Status403Forbidden,
                        "Bạn không có quyền thực hiện chức năng này.")
                };
            });

        services.AddAuthorization();
        return services;
    }
}
