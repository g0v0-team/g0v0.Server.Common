// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace g0v0.Server.Common.Database.Models;

/// <summary>
/// Represents a realtime multiplayer room event shown in the match history.
/// </summary>
[Table("multiplayer_events")]
[Index(nameof(RoomId))]
[Index(nameof(UserId))]
[Index(nameof(EventType))]
[Index(nameof(Id))]
public class MultiplayerEvent
{
    /// <summary>
    /// Gets or sets the event ID.
    /// </summary>
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; }

    /// <summary>
    /// Gets or sets the room ID.
    /// </summary>
    public long RoomId { get; set; }

    /// <summary>
    /// Gets or sets the playlist item ID the event relates to, when applicable.
    /// </summary>
    public long? PlaylistItemId { get; set; }

    /// <summary>
    /// Gets or sets the user ID associated with the event, when applicable.
    /// </summary>
    public int? UserId { get; set; }

    /// <summary>
    /// Gets or sets the event type (e.g. <c>player_joined</c>).
    /// </summary>
    [StringLength(255)]
    public string EventType { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the JSON-encoded event payload.
    /// </summary>
    public string? EventDetail { get; set; } = "{}";

    /// <summary>
    /// Gets or sets when the event was created.
    /// </summary>
    public DateTimeOffset? CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Gets or sets when the event was last updated.
    /// </summary>
    public DateTimeOffset? UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}