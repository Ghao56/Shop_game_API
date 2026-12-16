using GameShopApi.Data;
using GameShopApi.Extensions;
using GameShopApi.Options;
using GameShopApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;
using Pomelo.EntityFrameworkCore.MySql.Storage.Internal;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<GameOptions>(builder.Configuration.GetSection(GameOptions.SectionName));
builder.Services.Configure<MySqlOptions>(builder.Configuration.GetSection(MySqlOptions.SectionName));

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings:Default.");

builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
{
    var mySql = serviceProvider.GetRequiredService<IOptions<MySqlOptions>>().Value;
    var serverVersion = new MySqlServerVersion(Version.Parse(mySql.ServerVersion));
    options.UseMySql(connectionString, serverVersion,
        my => my.DefaultDataTypeMappings(m => m.WithClrBoolean(MySqlBooleanType.Bit1)));
});

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Encoder = ApiJson.Options.Encoder;
}).ConfigureApiBehaviorOptions(options =>
{
    options.SuppressMapClientErrors = true;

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

builder.Services.AddJwtCookieAuthentication();
builder.Services.AddSwaggerDocumentation();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var gameOptions = scope.ServiceProvider.GetRequiredService<IOptions<GameOptions>>().Value;
    await db.Database.MigrateAsync();
    await SeedData.InitializeAsync(db, gameOptions);
}

app.UseApiExceptionHandler();
app.UseSwaggerDocumentation();
app.UseJsonStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
