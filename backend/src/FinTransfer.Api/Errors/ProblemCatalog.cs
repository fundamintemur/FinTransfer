using Microsoft.AspNetCore.Mvc;

namespace FinTransfer.Api.Errors;

public static class ProblemCatalog
{
    public static (int Status, string Title) Describe(string code)
    {
        return code switch
        {
            "validation_error" or "amount_not_positive" or "amount_scale" or "email_invalid"
                or "name_required" or "password_hash_required" or "idempotency_key_required"
                or "accounts_must_differ" => (StatusCodes.Status400BadRequest, "İstek doğrulanamadı."),
            "invalid_credentials" or "refresh_invalid" or "refresh_reused" or "unauthorized"
                => (StatusCodes.Status401Unauthorized, "Kimlik doğrulanamadı."),
            "system_login_forbidden" or "account_inactive" or "forbidden" or "csrf_header_required"
                => (StatusCodes.Status403Forbidden, "Bu işlem için yetki yok."),
            "email_taken" or "email_reserved" or "account_not_active" or "idempotency_conflict"
                or "system_account_protected" or "system_customer_protected" or "customer_inactive"
                or "account_number_collision" or "concurrency_conflict"
                => (StatusCodes.Status409Conflict, "Kayıt bu durumda kullanılamaz."),
            "customer_not_found" or "account_not_found" or "transaction_not_found"
                => (StatusCodes.Status404NotFound, "Kayıt bulunamadı."),
            "insufficient_balance" => (StatusCodes.Status422UnprocessableEntity, "İş kuralı reddedildi."),
            _ => (StatusCodes.Status400BadRequest, "İş kuralı reddedildi."),
        };
    }

    public static Microsoft.AspNetCore.Mvc.ProblemDetails Create(
        HttpContext httpContext,
        int status,
        string code,
        string title,
        string detail,
        IDictionary<string, string[]>? errors = null)
    {
        var problem = new Microsoft.AspNetCore.Mvc.ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Type = "https://datatracker.ietf.org/doc/html/rfc7807",
        };
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;
        problem.Extensions["code"] = code;
        if (errors is not null)
        {
            problem.Extensions["errors"] = errors;
        }

        return problem;
    }

    public static Task WriteAsync(
        HttpContext httpContext,
        Microsoft.AspNetCore.Mvc.ProblemDetails problem,
        CancellationToken cancellationToken)
    {
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);
    }
}
