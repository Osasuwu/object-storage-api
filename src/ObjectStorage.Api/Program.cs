using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using ObjectStorage.Api.Errors;
using ObjectStorage.Repositories;
using ObjectStorage.Services;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'Default' is not configured. In Development set it with " +
        "'dotnet user-secrets set ConnectionStrings:Default \"...\" --project src/ObjectStorage.Api', " +
        "elsewhere with the ConnectionStrings__Default environment variable.");
}

builder.Services.AddRepositories(connectionString);

// Object content folder; a relative path is resolved against the content root.
var storageRoot = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Storage:RootPath"] ?? "data");
builder.Services.AddLocalFileStorage(storageRoot);
builder.Services.AddObjectStorageServices();

builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = ctx => ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<ServiceExceptionHandler>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Object Storage API",
        Version = "v1",
        Description = "Buckets and objects stored on disk, metadata in PostgreSQL.",
    });

    // XML comments from the API (controllers) and Services (DTOs) assemblies.
    foreach (var assembly in new[] { Assembly.GetExecutingAssembly(), typeof(ServicesServiceCollectionExtensions).Assembly })
    {
        var xml = Path.Combine(AppContext.BaseDirectory, $"{assembly.GetName().Name}.xml");
        if (File.Exists(xml))
        {
            options.IncludeXmlComments(xml);
        }
    }
});

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ObjectStorageDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();

app.Run();
