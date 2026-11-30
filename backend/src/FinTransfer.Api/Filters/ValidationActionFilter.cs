using FinTransfer.Api.Auth;
using FinTransfer.Api.Errors;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FinTransfer.Api.Filters;

public sealed class ValidationActionFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.ActionDescriptor.EndpointMetadata.OfType<RequiresFinTransferHeaderAttribute>().Any()
            && !HasRequestHeader(context.HttpContext.Request))
        {
            var problem = ProblemCatalog.Create(
                context.HttpContext,
                StatusCodes.Status403Forbidden,
                "csrf_header_required",
                "Bu işlem için yetki yok.",
                $"{AuthCookies.RequestHeaderName} başlığı {AuthCookies.RequestHeaderValue} olmalıdır.");
            context.Result = Problem(problem);
            return;
        }

        if (!context.ModelState.IsValid)
        {
            var errors = context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .ToDictionary(
                    entry => Camel(entry.Key),
                    entry => entry.Value!.Errors
                        .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "Geçersiz değer." : error.ErrorMessage)
                        .ToArray());
            context.Result = Problem(ProblemCatalog.Create(
                context.HttpContext,
                StatusCodes.Status400BadRequest,
                "validation_error",
                "İstek doğrulanamadı.",
                "Sorgu sözleşmeye uymuyor.",
                errors));
            return;
        }

        foreach (var argument in context.ActionDescriptor.Parameters)
        {
            context.ActionArguments.TryGetValue(argument.Name, out var value);
            var validator = ResolveValidator(context.HttpContext.RequestServices, argument.ParameterType);
            if (validator is null)
            {
                continue;
            }

            if (value is null)
            {
                context.Result = Problem(ProblemCatalog.Create(
                    context.HttpContext,
                    StatusCodes.Status400BadRequest,
                    "validation_error",
                    "İstek doğrulanamadı.",
                    "Gövde sözleşmeye uymuyor.",
                    new Dictionary<string, string[]>
                    {
                        [Camel(argument.Name)] = ["Gövde boş olamaz."],
                    }));
                return;
            }

            var validationContext = CreateContext(argument.ParameterType, value);
            var result = await validator.ValidateAsync(validationContext, context.HttpContext.RequestAborted);
            if (result.IsValid)
            {
                continue;
            }

            context.Result = Problem(ProblemCatalog.Create(
                context.HttpContext,
                StatusCodes.Status400BadRequest,
                "validation_error",
                "İstek doğrulanamadı.",
                "Gövde sözleşmeye uymuyor.",
                ToErrors(result)));
            return;
        }

        await next();
    }

    private static bool HasRequestHeader(HttpRequest request)
    {
        return request.Headers.TryGetValue(AuthCookies.RequestHeaderName, out var value)
            && value.Any(item => item == AuthCookies.RequestHeaderValue);
    }

    private static IValidationContext CreateContext(Type parameterType, object value)
    {
        var contextType = typeof(ValidationContext<>).MakeGenericType(parameterType);
        return (IValidationContext)Activator.CreateInstance(contextType, value)!;
    }

    private static IValidator? ResolveValidator(IServiceProvider services, Type parameterType)
    {
        var validatorType = typeof(IValidator<>).MakeGenericType(parameterType);
        return services.GetService(validatorType) as IValidator;
    }

    private static Dictionary<string, string[]> ToErrors(ValidationResult result)
    {
        return result.Errors
            .GroupBy(error => Camel(error.PropertyName))
            .ToDictionary(
                group => group.Key,
                group => group.Select(error => error.ErrorMessage).Distinct().ToArray());
    }

    private static string Camel(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }

        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    private static ObjectResult Problem(Microsoft.AspNetCore.Mvc.ProblemDetails problem)
    {
        return new ObjectResult(problem)
        {
            StatusCode = problem.Status,
            ContentTypes = { "application/problem+json" },
        };
    }
}
