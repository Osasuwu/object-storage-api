using Microsoft.EntityFrameworkCore;
using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Repositories;

public class ObjectStorageDbContext(DbContextOptions<ObjectStorageDbContext> options) : DbContext(options)
{
    public const int BucketNameMaxLength = 63;

    public DbSet<Bucket> Buckets => Set<Bucket>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Bucket>(bucket =>
        {
            bucket.ToTable("buckets");
            bucket.HasKey(b => b.Id);
            bucket.Property(b => b.Id).HasColumnName("id");
            bucket.Property(b => b.Name).HasColumnName("name").HasMaxLength(BucketNameMaxLength).IsRequired();
            bucket.Property(b => b.CreatedAt).HasColumnName("created_at");
            bucket.Property(b => b.UpdatedAt).HasColumnName("updated_at");
            bucket.HasIndex(b => b.Name).IsUnique();
        });
    }
}
