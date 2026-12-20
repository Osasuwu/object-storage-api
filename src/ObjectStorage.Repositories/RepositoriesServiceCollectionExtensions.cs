using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObjectStorage.Repositories.Files;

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

    /// <param name="rootPath">Absolute folder where object content is written.</param>
    public static IServiceCollection AddLocalFileStorage(this IServiceCollection services, string rootPath)
    {
        services.AddSingleton<IFileStorage>(new LocalFileStorage(rootPath));
        return services;
    }
}
