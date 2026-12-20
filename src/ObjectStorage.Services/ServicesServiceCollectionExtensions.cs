using Microsoft.Extensions.DependencyInjection;
using ObjectStorage.Services.Buckets;
using ObjectStorage.Services.Objects;

namespace ObjectStorage.Services;

public static class ServicesServiceCollectionExtensions
{
    public static IServiceCollection AddObjectStorageServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IBucketService, BucketService>();
        services.AddScoped<IObjectService, ObjectService>();
        return services;
    }
}
