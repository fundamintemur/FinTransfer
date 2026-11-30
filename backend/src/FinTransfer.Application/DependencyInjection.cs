using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace FinTransfer.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddValidatorsFromAssembly(AssemblyReference.Assembly);
        return services;
    }
}
