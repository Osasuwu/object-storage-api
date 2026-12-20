using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ObjectStorage.Repositories;

public static class RepositoriesServiceCollectionExtensions
{
    public static IServiceCollection AddRepositories(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<ObjectStorageDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IBucketRepository, BucketRepository>();
        services.AddScoped<IObjectRepository, ObjectRepository>();
        return services;
    }
}
