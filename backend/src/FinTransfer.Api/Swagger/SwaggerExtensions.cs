using System.Reflection;
using FinTransfer.Api.Auth;
using FinTransfer.Api.Controllers;
using FinTransfer.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace FinTransfer.Api.Swagger;

public static class SwaggerExtensions
{
    public static IServiceCollection AddFinTransferSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "FinTransfer API",
                Version = "v1",
                Description = "Finansal işlem simülasyonu.",
            });
            options.SwaggerDoc("auth", new OpenApiInfo
            {
                Title = "FinTransfer Auth",
                Version = "v1",
                Description = "Kayıt, giriş, yenileme ve oturum. Erişim belirteci JWT'dir. Yenileme belirteci yalnızca HttpOnly çerezdedir.",
            });
            options.SwaggerDoc("customers", new OpenApiInfo
            {
                Title = "FinTransfer Customers",
                Version = "v1",
                Description = "Müşteri yönetimi. Sistem kasası listelenmez. Parola özeti dönmez.",
            });
            options.SwaggerDoc("accounts", new OpenApiInfo
            {
                Title = "FinTransfer Accounts",
                Version = "v1",
                Description = "Hesap açma, liste, bakiye ve aktif/pasif. Müşteri yalnızca kendi hesaplarını görür.",
            });
            options.SwaggerDoc("reports", new OpenApiInfo
            {
                Title = "FinTransfer Reports",
                Version = "v1",
                Description = "Toplam giriş/çıkış, dönem kovaları ve hesap bazlı hareket. Tutarlar string ve numeric(18,2) ölçeğindedir.",
            });
            options.SwaggerDoc("transactions", new OpenApiInfo
            {
                Title = "FinTransfer Transactions",
                Version = "v1",
                Description = "Yatırma, çekme ve transfer. Idempotency-Key zorunludur. Borç ve alacak tek veritabanı işleminde yazılır.",
            });
            options.DocInclusionPredicate((document, description) =>
            {
                var group = description.GroupName ?? "v1";
                return document switch
                {
                    "auth" => group.Equals("Auth", StringComparison.OrdinalIgnoreCase),
                    "customers" => group.Equals("Customers", StringComparison.OrdinalIgnoreCase),
                    "accounts" => group.Equals("Accounts", StringComparison.OrdinalIgnoreCase),
                    "transactions" => group.Equals("Transactions", StringComparison.OrdinalIgnoreCase),
                    "reports" => group.Equals("Reports", StringComparison.OrdinalIgnoreCase),
                    _ => true,
                };
            });
            options.TagActionsBy(description => [description.GroupName ?? "Genel"]);

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Login veya register yanıtındaki accessToken. Başına Bearer yazılır.",
            });
            options.OperationFilter<AuthOperationFilter>();
            options.OperationFilter<CustomerAccountOperationFilter>();
            options.OperationFilter<TransactionOperationFilter>();
        options.OperationFilter<ReportOperationFilter>();
        });

        return services;
    }
}

public sealed class AuthOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (RequiresBearer(context.MethodInfo))
        {
            operation.Security =
            [
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
                    }] = Array.Empty<string>(),
                },
            ];
        }

        if (context.MethodInfo.GetCustomAttribute<RequiresFinTransferHeaderAttribute>() is not null)
        {
            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = AuthCookies.RequestHeaderName,
                In = ParameterLocation.Header,
                Required = true,
                Description = "Çapraz site isteklerini kesmek için zorunlu başlık.",
                Schema = new OpenApiSchema { Type = "string" },
                Example = new OpenApiString(AuthCookies.RequestHeaderValue),
            });
        }

        switch (context.MethodInfo.Name)
        {
            case "Register":
                Example(operation, OpenApiMediaType(RegisterExample()), "201", AccessExample(), "400", "409");
                break;
            case "Login":
                Example(operation, OpenApiMediaType(LoginExample()), "200", AccessExample(), "400", "401", "403");
                break;
            case "Refresh":
                DescribeCookie(operation, "Çerezdeki yenileme belirtecini döndürür ve eskisini iptal eder.");
                Error(operation, "401", "refresh_invalid", "Yenileme belirteci geçersiz.");
                Error(operation, "403", "csrf_header_required", "X-FinTransfer-Request başlığı 1 olmalıdır.");
                break;
            case "Logout":
                DescribeCookie(operation, "Çerezdeki yenileme belirtecini iptal eder ve çerezi temizler.");
                Error(operation, "403", "csrf_header_required", "X-FinTransfer-Request başlığı 1 olmalıdır.");
                break;
            case "Me":
                Error(operation, "401", "unauthorized", "Oturum bulunamadı.");
                Error(operation, "403", "account_inactive", "Hesap pasif olduğu için oturum kullanılamaz.");
                break;
        }
    }

    private static bool RequiresBearer(MethodInfo method)
    {
        return method.GetCustomAttribute<AuthorizeAttribute>() is not null
            || method.DeclaringType?.GetCustomAttribute<AuthorizeAttribute>() is not null;
    }

    private static void Example(
        OpenApiOperation operation,
        OpenApiMediaType request,
        string successStatus,
        OpenApiObject successBody,
        params string[] errorStatuses)
    {
        if (operation.RequestBody?.Content.TryGetValue("application/json", out var content) == true)
        {
            content.Example = request.Example;
        }

        Ensure(operation, successStatus, "Başarılı yanıt. refreshToken gövdede yoktur; HttpOnly çerez yazılır.");
        if (operation.Responses.TryGetValue(successStatus, out var success)
            && success.Content.TryGetValue("application/json", out var successContent))
        {
            successContent.Example = successBody;
        }

        foreach (var status in errorStatuses)
        {
            var (code, detail) = status switch
            {
                "400" => ("validation_error", "Gövde sözleşmeye uymuyor."),
                "401" => ("invalid_credentials", "E-posta veya parola hatalı."),
                "403" => ("system_login_forbidden", "Bu hesapla giriş yapılamaz."),
                "409" => ("email_taken", "Bu e-posta ile kayıt zaten var."),
                _ => ("unexpected_error", "İstek tamamlanamadı."),
            };
            Error(operation, status, code, detail);
        }
    }

    private static void DescribeCookie(OpenApiOperation operation, string description)
    {
        operation.Description = description + " Belirteç Set-Cookie: fintransfer_refresh ile gelir. Gövdeye yazılmaz.";
    }

    private static void Error(OpenApiOperation operation, string status, string code, string detail)
    {
        Ensure(operation, status, detail);
        if (!operation.Responses.TryGetValue(status, out var response))
        {
            return;
        }

        response.Content["application/problem+json"] = new OpenApiMediaType
        {
            Example = Problem(status, code, detail),
        };
    }

    private static void Ensure(OpenApiOperation operation, string status, string description)
    {
        if (!operation.Responses.ContainsKey(status))
        {
            operation.Responses[status] = new OpenApiResponse { Description = description };
        }
    }

    private static OpenApiMediaType OpenApiMediaType(OpenApiObject example)
    {
        return new OpenApiMediaType { Example = example };
    }

    private static OpenApiObject RegisterExample()
    {
        return new OpenApiObject
        {
            ["firstName"] = new OpenApiString("Ayşe"),
            ["lastName"] = new OpenApiString("Yılmaz"),
            ["email"] = new OpenApiString("ayse@example.com"),
            ["password"] = new OpenApiString("GucluParola1"),
        };
    }

    private static OpenApiObject LoginExample()
    {
        return new OpenApiObject
        {
            ["email"] = new OpenApiString(DevSeed.CustomerEmail),
            ["password"] = new OpenApiString(DevSeed.CustomerPassword),
        };
    }

    private static OpenApiObject AccessExample()
    {
        return new OpenApiObject
        {
            ["accessToken"] = new OpenApiString("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.example"),
            ["accessExpiresAt"] = new OpenApiString("2026-11-30T09:15:00Z"),
            ["user"] = new OpenApiObject
            {
                ["id"] = new OpenApiString("7c9e6679-7425-40de-944b-e07fc1f90ae7"),
                ["firstName"] = new OpenApiString("Ayşe"),
                ["lastName"] = new OpenApiString("Yılmaz"),
                ["email"] = new OpenApiString("ayse@example.com"),
                ["role"] = new OpenApiString("Customer"),
            },
        };
    }

    private static OpenApiObject Problem(string status, string code, string detail)
    {
        return new OpenApiObject
        {
            ["type"] = new OpenApiString("https://datatracker.ietf.org/doc/html/rfc7807"),
            ["title"] = new OpenApiString("Kimlik veya doğrulama hatası"),
            ["status"] = new OpenApiInteger(int.Parse(status, System.Globalization.CultureInfo.InvariantCulture)),
            ["detail"] = new OpenApiString(detail),
            ["traceId"] = new OpenApiString("0HN7EXAMPLE"),
            ["code"] = new OpenApiString(code),
        };
    }
}

public sealed class CustomerAccountOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var controller = context.MethodInfo.DeclaringType?.Name;
        var action = context.MethodInfo.Name;
        if (controller == nameof(CustomersController))
        {
            ApplyCustomer(operation, action);
        }
        else if (controller == nameof(AccountsController))
        {
            ApplyAccount(operation, action);
        }
    }

    private static void ApplyCustomer(OpenApiOperation operation, string action)
    {
        switch (action)
        {
            case "Create":
                RequestExample(operation, new OpenApiObject
                {
                    ["firstName"] = new OpenApiString("Ayşe"),
                    ["lastName"] = new OpenApiString("Yılmaz"),
                    ["email"] = new OpenApiString("ayse@example.com"),
                    ["password"] = new OpenApiString("GucluParola1"),
                });
                Error(operation, "400", "validation_error", "Gövde sözleşmeye uymuyor.");
                Error(operation, "403", "forbidden", "Müşteri listesini yalnızca operasyon görebilir.");
                Error(operation, "409", "email_taken", "Bu e-posta ile kayıt zaten var.");
                break;
            case "Update":
                RequestExample(operation, new OpenApiObject
                {
                    ["firstName"] = new OpenApiString("Ayşe"),
                    ["lastName"] = new OpenApiString("Yılmaz"),
                    ["isActive"] = new OpenApiBoolean(true),
                });
                Error(operation, "403", "forbidden", "Bu müşteriyi görmeye yetkiniz yok.");
                Error(operation, "404", "customer_not_found", "Müşteri bulunamadı.");
                break;
            case "Get":
            case "Accounts":
                Error(operation, "403", "forbidden", "Bu müşteriyi görmeye yetkiniz yok.");
                Error(operation, "404", "customer_not_found", "Müşteri bulunamadı.");
                break;
            case "List":
                Error(operation, "403", "forbidden", "Müşteri listesini yalnızca operasyon görebilir.");
                break;
        }
    }

    private static void ApplyAccount(OpenApiOperation operation, string action)
    {
        switch (action)
        {
            case "Create":
                RequestExample(operation, new OpenApiObject
                {
                    ["name"] = new OpenApiString("Birikim"),
                });
                Error(operation, "400", "validation_error", "Hesap adı boş olamaz.");
                Error(operation, "403", "forbidden", "Başka bir müşteri adına hesap açılamaz.");
                break;
            case "ChangeStatus":
                RequestExample(operation, new OpenApiObject
                {
                    ["status"] = new OpenApiString("Passive"),
                });
                Error(operation, "403", "forbidden", "Bu hesabı görmeye yetkiniz yok.");
                Error(operation, "404", "account_not_found", "Hesap bulunamadı.");
                Error(operation, "409", "system_account_protected", "Kasa hesabı pasife alınamaz.");
                break;
            case "Get":
            case "Balance":
                Error(operation, "403", "forbidden", "Bu hesabı görmeye yetkiniz yok.");
                Error(operation, "404", "account_not_found", "Hesap bulunamadı.");
                break;
            case "Transactions":
                Error(operation, "400", "validation_error", "Tarih aralığı, tutar aralığı veya sayfalama geçersiz.");
                Error(operation, "403", "forbidden", "Başka müşterinin hesap geçmişi okunamaz.");
                Error(operation, "404", "account_not_found", "Hesap bulunamadı.");
                break;
        }
    }

    private static void RequestExample(OpenApiOperation operation, OpenApiObject example)
    {
        if (operation.RequestBody?.Content.TryGetValue("application/json", out var content) == true)
        {
            content.Example = example;
        }
    }

    private static void Error(OpenApiOperation operation, string status, string code, string detail)
    {
        operation.Responses[status] = new OpenApiResponse
        {
            Description = detail,
            Content =
            {
                ["application/problem+json"] = new OpenApiMediaType
                {
                    Example = new OpenApiObject
                    {
                        ["type"] = new OpenApiString("https://datatracker.ietf.org/doc/html/rfc7807"),
                        ["title"] = new OpenApiString("İstek tamamlanamadı"),
                        ["status"] = new OpenApiInteger(int.Parse(status, System.Globalization.CultureInfo.InvariantCulture)),
                        ["detail"] = new OpenApiString(detail),
                        ["traceId"] = new OpenApiString("0HN7EXAMPLE"),
                        ["code"] = new OpenApiString(code),
                    },
                },
            },
        };
    }
}

public sealed class TransactionOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType != typeof(TransactionsController))
        {
            return;
        }

        if (context.MethodInfo.Name is "Deposit" or "Withdraw" or "Transfer")
        {
            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = TransactionsController.IdempotencyHeader,
                In = ParameterLocation.Header,
                Required = true,
                Description = "Aynı müşteri ve aynı anahtar ikinci kez para hareket ettirmez. Farklı gövde 409 döner.",
                Schema = new OpenApiSchema { Type = "string", Format = "uuid" },
                Example = new OpenApiString("3f1c0b1e-6a0d-4f0a-9c1e-1b2c3d4e5f60"),
            });
        }

        switch (context.MethodInfo.Name)
        {
            case "Deposit":
            case "Withdraw":
                Request(operation, new OpenApiObject
                {
                    ["accountId"] = new OpenApiString("7c9e6679-7425-40de-944b-e07fc1f90ae7"),
                    ["amount"] = new OpenApiString("100.50"),
                });
                Error(operation, "400", "idempotency_key_required", "Idempotency-Key başlığı zorunludur.");
                Error(operation, "403", "forbidden", "Yalnızca kendi hesabınızdan işlem başlatabilirsiniz.");
                Error(operation, "409", "account_not_active", "Hesap pasif olduğu için para hareketi yapılamaz.");
                Error(operation, "422", "insufficient_balance", "Hesabın kullanılabilir bakiyesi bu işlem için yetmiyor.");
                break;
            case "Transfer":
                Request(operation, new OpenApiObject
                {
                    ["sourceAccountId"] = new OpenApiString("7c9e6679-7425-40de-944b-e07fc1f90ae7"),
                    ["destinationAccountNumber"] = new OpenApiString("FT-AB23CD45EF"),
                    ["amount"] = new OpenApiString("500.00"),
                });
                Error(operation, "400", "accounts_must_differ", "Kaynak ve hedef hesap aynı olamaz.");
                Error(operation, "403", "forbidden", "Operasyon müşteri parası hareket ettiremez.");
                Error(operation, "404", "account_not_found", "Hedef hesap bulunamadı.");
                Error(operation, "409", "idempotency_conflict", "Bu Idempotency-Key farklı bir istekle kullanılmış.");
                Error(operation, "422", "insufficient_balance", "Hesabın kullanılabilir bakiyesi bu işlem için yetmiyor.");
                break;
            case "Get":
                Error(operation, "403", "forbidden", "Bu işlemi görmeye yetkiniz yok.");
                Error(operation, "404", "transaction_not_found", "İşlem bulunamadı.");
                break;
            case "List":
                Error(operation, "400", "validation_error", "from, to değerinden sonra olamaz; page 1'den başlar; pageSize en fazla 100'dür.");
                break;
        }
    }

    private static void Request(OpenApiOperation operation, OpenApiObject example)
    {
        if (operation.RequestBody?.Content.TryGetValue("application/json", out var content) == true)
        {
            content.Example = example;
        }
    }

    private static void Error(OpenApiOperation operation, string status, string code, string detail)
    {
        operation.Responses[status] = new OpenApiResponse
        {
            Description = detail,
            Content =
            {
                ["application/problem+json"] = new OpenApiMediaType
                {
                    Example = new OpenApiObject
                    {
                        ["type"] = new OpenApiString("https://datatracker.ietf.org/doc/html/rfc7807"),
                        ["status"] = new OpenApiInteger(int.Parse(status, System.Globalization.CultureInfo.InvariantCulture)),
                        ["detail"] = new OpenApiString(detail),
                        ["code"] = new OpenApiString(code),
                    },
                },
            },
        };
    }
}

internal sealed class ReportOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType != typeof(Controllers.ReportsController))
        {
            return;
        }

        Error(operation, "400", "validation_error", "from, to değerinden sonra olamaz. granularity yalnızca day, week veya month olabilir.");
        if (context.MethodInfo.Name == "Summary"
            && operation.Responses.TryGetValue("200", out var ok)
            && ok.Content.TryGetValue("application/json", out var content))
        {
            content.Example = new OpenApiObject
            {
                ["totalInflow"] = new OpenApiString("150.00"),
                ["totalOutflow"] = new OpenApiString("40.00"),
                ["netFlow"] = new OpenApiString("110.00"),
                ["succeededCount"] = new OpenApiInteger(2),
                ["succeededTotal"] = new OpenApiString("190.00"),
                ["failedCount"] = new OpenApiInteger(1),
                ["failedTotal"] = new OpenApiString("10.00"),
            };
        }
    }

    private static void Error(OpenApiOperation operation, string status, string code, string detail)
    {
        operation.Responses[status] = new OpenApiResponse
        {
            Description = detail,
            Content =
            {
                ["application/problem+json"] = new OpenApiMediaType
                {
                    Example = new OpenApiObject
                    {
                        ["status"] = new OpenApiInteger(int.Parse(status, System.Globalization.CultureInfo.InvariantCulture)),
                        ["detail"] = new OpenApiString(detail),
                        ["code"] = new OpenApiString(code),
                    },
                },
            },
        };
    }
}
