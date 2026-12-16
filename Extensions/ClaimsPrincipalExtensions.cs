using System.Security.Claims;
using GameShopApi.Services;

namespace GameShopApi.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static int GetPlayerId(this ClaimsPrincipal user)
    {
        var value = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(value, out var id) ? id : throw new ApiException(401, "Phiên đăng nhập không hợp lệ.");
    }
}
