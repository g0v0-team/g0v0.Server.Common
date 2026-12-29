// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Configurations;
using g0v0.Server.Common.Database.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace g0v0.Server.Common.Database.MySQL.Configurations;

/// <summary>
/// Maps <see cref="MultiplayerEvent"/> to the legacy lazer API <c>multiplayer_events</c> table.
///
/// <para>
/// The legacy schema stores the event payload as a <c>json</c> column and UTC
/// timestamps in <c>datetime</c> columns.
/// </para>
/// </summary>
public class MultiplayerEventConfig : IEntityTypeConfiguration<MultiplayerEvent>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<MultiplayerEvent> builder)
    {
        builder.ToTable("multiplayer_events");

        builder.Property(multiplayerEvent => multiplayerEvent.EventDetail)
            .HasColumnType("json");

        builder.Property(multiplayerEvent => multiplayerEvent.CreatedAt)
            .HasColumnType("datetime")
            .HasConversion(
                value => ConfigurationHelper.ConvertNullableDateTimeOffsetToDateTime(value),
                value => ConfigurationHelper.ConvertNullableDateTimeToDateTimeOffset(value));

        builder.Property(multiplayerEvent => multiplayerEvent.UpdatedAt)
            .HasColumnType("datetime")
            .HasConversion(
                value => ConfigurationHelper.ConvertNullableDateTimeOffsetToDateTime(value),
                value => ConfigurationHelper.ConvertNullableDateTimeToDateTimeOffset(value));
    }
}