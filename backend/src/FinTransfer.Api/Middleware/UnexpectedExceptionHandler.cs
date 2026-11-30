using FinTransfer.Api.Errors;
using FinTransfer.Application.Auth;
using FinTransfer.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;

namespace FinTransfer.Api.Middleware;

/// <summary>
/// İş kuralı ve kimlik hatalarını RFC 7807 ProblemDetails yapar.
/// 500 yanıtında exception metni ve yığın izi yoktur.
/// </summary>
public sealed class UnexpectedExceptionHandler : IExceptionHandler
{
    private readonly ILogger<UnexpectedExceptionHandler> _logger;

    public UnexpectedExceptionHandler(ILogger<UnexpectedExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is AppException appException)
        {
            await WriteKnownAsync(httpContext, appException.Code, appException.Message, cancellationToken);
            return true;
        }

        if (exception is DomainException domainException)
        {
            await WriteKnownAsync(httpContext, domainException.Code, domainException.Message, cancellationToken);
            return true;
        }

        _logger.LogError(exception, "İşlenmeyen hata. TraceId: {TraceId}", httpContext.TraceIdentifier);
        var problem = ProblemCatalog.Create(
            httpContext,
            StatusCodes.Status500InternalServerError,
            "unexpected_error",
            "Beklenmeyen bir hata oluştu.",
            "İstek tamamlanamadı. traceId ile sunucu loguna bakın.");
        await ProblemCatalog.WriteAsync(httpContext, problem, cancellationToken);
        return true;
    }

    private static Task WriteKnownAsync(
        HttpContext httpContext,
        string code,
        string detail,
        CancellationToken cancellationToken)
    {
        var (status, title) = ProblemCatalog.Describe(code);
        var problem = ProblemCatalog.Create(httpContext, status, code, title, detail);
        return ProblemCatalog.WriteAsync(httpContext, problem, cancellationToken);
    }
}
