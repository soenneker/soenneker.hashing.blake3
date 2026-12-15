using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Soenneker.Hashing.Blake3.Abstract;

namespace Soenneker.Hashing.Blake3.Registrars;

/// <summary>
/// Registration of <see cref="IBlake3Util"/> and <see cref="Blake3Util"/> with the DI container.
/// </summary>
public static class Blake3UtilRegistrar
{
    /// <summary>
    /// Registers <see cref="IBlake3Util"/> and <see cref="Blake3Util"/> as scoped.
    /// </summary>
    /// <param name="services">Service collection that receives the registration.</param>
    /// <returns>The same service collection, so additional registrations can be chained.</returns>
    public static IServiceCollection AddBlake3UtilAsScoped(this IServiceCollection services)
    {
        services.TryAddScoped<IBlake3Util, Blake3Util>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="IBlake3Util"/> and <see cref="Blake3Util"/> as singleton.
    /// </summary>
    /// <param name="services">Service collection that receives the registration.</param>
    /// <returns>The same service collection, so additional registrations can be chained.</returns>
    public static IServiceCollection AddBlake3UtilAsSingleton(this IServiceCollection services)
    {
        services.TryAddSingleton<IBlake3Util, Blake3Util>();
        return services;
    }
}
