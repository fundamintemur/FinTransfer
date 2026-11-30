using System.Text;
using FinTransfer.Api.Auth;
using FinTransfer.Api.Errors;
using FinTransfer.Application.Abstractions;
using FinTransfer.Application.Auth;
using FinTransfer.Domain.Enums;
using FinTransfer.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace FinTransfer.Api.Extensions;

public static class ApiSecurityExtensions
{
    public static IServiceCollection AddFinTransferSecurity(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var signingKey = configuration["Jwt:SigningKey"];
        if (environment.IsDevelopment() && string.IsNullOrWhiteSpace(signingKey))
        {
            signingKey = DevelopmentJwt.SigningKey;
            configuration["Jwt:SigningKey"] = signingKey;
        }

        if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < JwtOptions.MinimumSigningKeyLength)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey en az 32 karakter olmalıdır. Üretimde Jwt__SigningKey ortam değişkenini verin.");
        }

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddHostedService<DatabaseStartupService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ValidIssuer = configuration["Jwt:Issuer"],
                    ValidAudience = configuration["Jwt:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                    RoleClaimType = JwtAccessTokenIssuer.RoleClaim,
                };
                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        var problem = ProblemCatalog.Create(
                            context.HttpContext,
                            StatusCodes.Status401Unauthorized,
                            "unauthorized",
                            "Kimlik doğrulanamadı.",
                            "Erişim belirteci yok veya geçersiz.");
                        await ProblemCatalog.WriteAsync(context.HttpContext, problem, context.HttpContext.RequestAborted);
                    },
                    OnForbidden = async context =>
                    {
                        var problem = ProblemCatalog.Create(
                            context.HttpContext,
                            StatusCodes.Status403Forbidden,
                            "forbidden",
                            "Bu işlem için yetki yok.",
                            "Bu kaynağı görmeye yetkiniz yok.");
                        await ProblemCatalog.WriteAsync(context.HttpContext, problem, context.HttpContext.RequestAborted);
                    },
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy("Customer", policy => policy.RequireRole(CustomerRole.Customer.ToString()));
            options.AddPolicy("BackOffice", policy => policy.RequireRole(CustomerRole.BackOffice.ToString()));
        });

        return services;
    }
}
