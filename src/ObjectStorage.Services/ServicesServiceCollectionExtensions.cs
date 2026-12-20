using Microsoft.Extensions.DependencyInjection;
using ObjectStorage.Services.Buckets;

namespace ObjectStorage.Services;

public static class ServicesServiceCollectionExtensions
{
    public static IServiceCollection AddObjectStorageServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IBucketService, BucketService>();
        return services;
    }
}
