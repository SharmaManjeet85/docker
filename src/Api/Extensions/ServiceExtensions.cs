using Microsoft.Extensions.Caching.Hybrid;

namespace Api.Extensions;

public static class ServiceExtensions
{
    public static IServiceCollection AddCaching(this IServiceCollection services, IConfiguration config)
    {
        // Redis (L2)
        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = config["Redis:Connection"];
        });

        // Hybrid Cache (L1 + L2)
        services.AddHybridCache();

        return services;
    }
}