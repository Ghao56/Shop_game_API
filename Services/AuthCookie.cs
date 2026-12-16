namespace GameShopApi.Services;

public static class AuthCookie
{
    public const string Name = "access_token";

    public static void Set(HttpResponse response, HttpRequest request, string token, DateTimeOffset expires)
        => response.Cookies.Append(Name, token, CreateOptions(request, expires));

    public static void Delete(HttpResponse response, HttpRequest request)
        => response.Cookies.Delete(Name, CreateOptions(request, null));

    private static CookieOptions CreateOptions(HttpRequest request, DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Expires = expires,
        Path = "/"
    };
}
