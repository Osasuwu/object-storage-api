using Microsoft.EntityFrameworkCore;
using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Repositories;

public class ObjectStorageDbContext(DbContextOptions<ObjectStorageDbContext> options) : DbContext(options)
{
    public const int BucketNameMaxLength = 63;
    public const int ObjectKeyMaxLength = 1024;

    public DbSet<Bucket> Buckets => Set<Bucket>();

    public DbSet<StoredObject> Objects => Set<StoredObject>();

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

        modelBuilder.Entity<StoredObject>(obj =>
        {
            obj.ToTable("objects");
            obj.HasKey(o => o.Id);
            obj.Property(o => o.Id).HasColumnName("id");
            obj.Property(o => o.BucketId).HasColumnName("bucket_id");
            obj.Property(o => o.Key).HasColumnName("key").HasMaxLength(ObjectKeyMaxLength).IsRequired();
            obj.Property(o => o.Size).HasColumnName("size");
            obj.Property(o => o.ContentType).HasColumnName("content_type").HasMaxLength(255).IsRequired();
            obj.Property(o => o.StoragePath).HasColumnName("storage_path").HasMaxLength(512).IsRequired();
            obj.Property(o => o.CreatedAt).HasColumnName("created_at");
            obj.Property(o => o.UpdatedAt).HasColumnName("updated_at");
            obj.HasIndex(o => new { o.BucketId, o.Key }).IsUnique();
            obj.HasOne(o => o.Bucket)
                .WithMany()
                .HasForeignKey(o => o.BucketId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
