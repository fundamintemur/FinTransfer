using Microsoft.OpenApi.Models;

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
        });

        return services;
    }
}
