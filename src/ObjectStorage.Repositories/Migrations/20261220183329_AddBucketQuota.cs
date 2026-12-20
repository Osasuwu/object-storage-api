using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ObjectStorage.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddBucketQuota : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "quota_bytes",
                table: "buckets",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_buckets_quota_bytes_non_negative",
                table: "buckets",
                sql: "quota_bytes >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_buckets_quota_bytes_non_negative",
                table: "buckets");

            migrationBuilder.DropColumn(
                name: "quota_bytes",
                table: "buckets");
        }
    }
}
