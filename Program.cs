using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using GameShopApi.Data;
using GameShopApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;
using Pomelo.EntityFrameworkCore.MySql.Storage.Internal;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings:Default.");
var serverVersion = new MySqlServerVersion(new Version(8, 0, 36));

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, serverVersion,
        my => my.DefaultDataTypeMappings(m => m.WithClrBoolean(MySqlBooleanType.Bit1))));

var jsonOptions = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
}).ConfigureApiBehaviorOptions(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .ToList();

        var vietnamese = errors.FirstOrDefault(m => m.Any(c => c >= 0x00C0 && c <= 0x1EF9));
        return new BadRequestObjectResult(new { message = vietnamese ?? "Dữ liệu đầu vào không hợp lệ." });
    };
});

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue("access_token", out var token))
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
                context.Response.StatusCode = locked ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json; charset=utf-8";
                var message = locked
                    ? "Tài khoản đã bị khóa"
                    : "Bạn chưa đăng nhập hoặc phiên đăng nhập không hợp lệ.";
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { message }, jsonOptions));
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { message = "Bạn không có quyền thực hiện chức năng này." }, jsonOptions));
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "GAM106 - Cửa hàng vật phẩm", Version = "v1" });
    c.AddSecurityDefinition("CookieAuth", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Cookie,
        Name = "access_token",
        Description = "JWT được lưu trong cookie HttpOnly sau khi đăng nhập."
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "CookieAuth" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await SeedData.InitializeAsync(db);
}

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (ApiException ex)
    {
        if (context.Response.HasStarted)
        {
            throw;
        }

        context.Response.Clear();
        context.Response.StatusCode = ex.StatusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { message = ex.Message }, jsonOptions));
    }
    catch (Exception ex)
    {
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Lỗi không xử lý được");
        if (context.Response.HasStarted)
        {
            throw;
        }

        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { message = "Đã xảy ra lỗi hệ thống." }, jsonOptions));
    }
});

app.UseSwagger();
app.UseSwaggerUI();

app.UseStatusCodePages(async context =>
{
    var response = context.HttpContext.Response;
    if (response.HasStarted)
    {
        return;
    }

    response.ContentType = "application/json; charset=utf-8";
    var message = response.StatusCode switch
    {
        StatusCodes.Status404NotFound => "Không tìm thấy đường dẫn yêu cầu.",
        StatusCodes.Status405MethodNotAllowed => "Phương thức HTTP không được hỗ trợ.",
        StatusCodes.Status415UnsupportedMediaType => "Định dạng dữ liệu không được hỗ trợ.",
        _ => "Yêu cầu không hợp lệ."
    };
    await response.WriteAsync(JsonSerializer.Serialize(new { message }, jsonOptions));
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
