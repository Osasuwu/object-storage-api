using Microsoft.EntityFrameworkCore;
using ObjectStorage.Repositories.Entities;

namespace ObjectStorage.Repositories;

public class ObjectStorageDbContext(DbContextOptions<ObjectStorageDbContext> options) : DbContext(options)
{
    public const int BucketNameMaxLength = 63;
    public const int ObjectKeyMaxLength = 1024;

    public DbSet<Bucket> Buckets => Set<Bucket>();

    public DbSet<StoredObject> Objects => Set<StoredObject>();

    public DbSet<ObjectVersion> ObjectVersions => Set<ObjectVersion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Bucket>(bucket =>
        {
            bucket.ToTable("buckets");
            bucket.HasKey(b => b.Id);
            bucket.Property(b => b.Id).HasColumnName("id");
            bucket.Property(b => b.Name).HasColumnName("name").HasMaxLength(BucketNameMaxLength).IsRequired();
            bucket.Property(b => b.QuotaBytes).HasColumnName("quota_bytes");
            bucket.ToTable(t => t.HasCheckConstraint("ck_buckets_quota_bytes_non_negative", "quota_bytes >= 0"));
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
            obj.Property(o => o.CreatedAt).HasColumnName("created_at");
            obj.HasIndex(o => new { o.BucketId, o.Key }).IsUnique();
            obj.HasOne(o => o.Bucket)
                .WithMany()
                .HasForeignKey(o => o.BucketId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ObjectVersion>(version =>
        {
            version.ToTable("object_versions");
            version.HasKey(v => v.Id);
            // Ids are assigned by the service, so a version reached through the navigation is an insert.
            version.Property(v => v.Id).HasColumnName("id").ValueGeneratedNever();
            version.Property(v => v.ObjectId).HasColumnName("object_id");
            version.Property(v => v.Number).HasColumnName("number");
            version.Property(v => v.Size).HasColumnName("size");
            version.Property(v => v.ContentType).HasColumnName("content_type").HasMaxLength(255).IsRequired();
            version.Property(v => v.StoragePath).HasColumnName("storage_path").HasMaxLength(512).IsRequired();
            version.Property(v => v.CreatedAt).HasColumnName("created_at");
            version.HasIndex(v => new { v.ObjectId, v.Number }).IsUnique();
            version.HasOne(v => v.Object)
                .WithMany(o => o.Versions)
                .HasForeignKey(v => v.ObjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
