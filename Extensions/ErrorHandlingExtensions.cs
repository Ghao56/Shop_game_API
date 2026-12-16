using GameShopApi.Services;

namespace GameShopApi.Extensions;

public static class ErrorHandlingExtensions
{
    public static IApplicationBuilder UseApiExceptionHandler(this IApplicationBuilder app) => app.Use(async (context, next) =>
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
            await ApiJson.WriteErrorAsync(context.Response, ex.StatusCode, ex.Message);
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
            await ApiJson.WriteErrorAsync(context.Response, StatusCodes.Status500InternalServerError, "Đã xảy ra lỗi hệ thống.");
        }
    });

    public static IApplicationBuilder UseJsonStatusCodePages(this IApplicationBuilder app) => app.UseStatusCodePages(async context =>
    {
        var response = context.HttpContext.Response;
        if (response.HasStarted)
        {
            return;
        }

        var message = response.StatusCode switch
        {
            StatusCodes.Status404NotFound => "Không tìm thấy đường dẫn yêu cầu.",
            StatusCodes.Status405MethodNotAllowed => "Phương thức HTTP không được hỗ trợ.",
            StatusCodes.Status415UnsupportedMediaType => "Định dạng dữ liệu không được hỗ trợ.",
            _ => "Yêu cầu không hợp lệ."
        };
        await ApiJson.WriteErrorAsync(response, response.StatusCode, message);
    });
}
