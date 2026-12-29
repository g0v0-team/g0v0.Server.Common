// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace g0v0.Server.Common.Database.PostgreSQL.Migrations;

/// <inheritdoc />
public partial class AddMultiplayerEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "multiplayer_events",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                room_id = table.Column<long>(type: "bigint", nullable: false),
                playlist_item_id = table.Column<long>(type: "bigint", nullable: true),
                user_id = table.Column<int>(type: "integer", nullable: true),
                event_type = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                event_detail = table.Column<string>(type: "jsonb", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_multiplayer_events", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_multiplayer_events_event_type",
            table: "multiplayer_events",
            column: "event_type");

        migrationBuilder.CreateIndex(
            name: "ix_multiplayer_events_id",
            table: "multiplayer_events",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_multiplayer_events_room_id",
            table: "multiplayer_events",
            column: "room_id");

        migrationBuilder.CreateIndex(
            name: "ix_multiplayer_events_user_id",
            table: "multiplayer_events",
            column: "user_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "multiplayer_events");
    }
}
