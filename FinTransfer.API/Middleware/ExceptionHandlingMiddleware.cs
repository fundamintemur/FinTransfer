using FinTransfer.API.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinTransfer.API.Middleware;

/// <summary>
/// Global hata yönetimi: ApiException olduğu gibi (400/404/409) döner.
/// Beklenmeyen hatalarda 500 ve genel bir mesaj verilir; iç detay istemciye sızmaz, loga yazılır.
/// </summary>
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted && ex is not OperationCanceledException)
        {
            var (status, message) = ex switch
            {
                ApiException apiException => (apiException.StatusCode, apiException.Message),
                DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }
                    => (409, "Bu değerle bir kayıt zaten var."),
                _ => (500, "Beklenmedik bir sorun oluştu, lütfen tekrar deneyin.")
            };
            if (status == 500) logger.LogError(ex, "İşlenmeyen hata");

            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Title = message },
                options: null, contentType: "application/problem+json");
        }
    }
}
