// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace g0v0.Server.Common.Database.PostgreSQL.Configurations;

/// <summary>
/// Maps <see cref="MultiplayerEvent"/> to the v2 PostgreSQL <c>multiplayer_events</c> table.
///
/// <para>
/// The event payload is stored as a <c>jsonb</c> column.
/// </para>
/// </summary>
public class MultiplayerEventConfig : IEntityTypeConfiguration<MultiplayerEvent>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<MultiplayerEvent> builder)
    {
        builder.ToTable("multiplayer_events");

        builder.Property(multiplayerEvent => multiplayerEvent.EventDetail)
            .HasColumnType("jsonb");
    }
}
