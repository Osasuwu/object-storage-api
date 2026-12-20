using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ObjectStorage.Repositories.Migrations
{
    /// <summary>
    /// Moves the content of each object into a version table. Every existing object becomes version 1 of
    /// itself, dated by its last update, before the old columns are dropped, so no content is lost.
    /// </summary>
    public partial class AddObjectVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "object_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    size = table.Column<long>(type: "bigint", nullable: false),
                    content_type = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    storage_path = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_object_versions", x => x.id);
                    table.ForeignKey(
                        name: "FK_object_versions_objects_object_id",
                        column: x => x.object_id,
                        principalTable: "objects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_object_versions_object_id_number",
                table: "object_versions",
                columns: new[] { "object_id", "number" },
                unique: true);

            migrationBuilder.Sql(
                """
                INSERT INTO object_versions (id, object_id, number, size, content_type, storage_path, created_at)
                SELECT gen_random_uuid(), id, 1, size, content_type, storage_path, updated_at
                FROM objects;
                """);

            migrationBuilder.DropColumn(
                name: "content_type",
                table: "objects");

            migrationBuilder.DropColumn(
                name: "size",
                table: "objects");

            migrationBuilder.DropColumn(
                name: "storage_path",
                table: "objects");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "objects");
        }

        /// <summary>
        /// Puts the latest version of each object back into the object row. Earlier versions are dropped
        /// with the table; their files stay on disk unreferenced.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "content_type",
                table: "objects",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "size",
                table: "objects",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "storage_path",
                table: "objects",
                type: "character varying(512)",
                maxLength: 512,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "objects",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.Sql(
                """
                UPDATE objects o
                SET size = v.size, content_type = v.content_type, storage_path = v.storage_path, updated_at = v.created_at
                FROM (
                    SELECT DISTINCT ON (object_id) object_id, size, content_type, storage_path, created_at
                    FROM object_versions
                    ORDER BY object_id, number DESC
                ) v
                WHERE v.object_id = o.id;
                """);

            migrationBuilder.DropTable(
                name: "object_versions");
        }
    }
}
