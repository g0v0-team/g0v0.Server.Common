// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;

namespace g0v0.Server.Common.Database.Repository;

/// <summary>
/// Persists realtime multiplayer room events displayed in the match history.
/// </summary>
public interface IMultiplayerEventRepository
{
    /// <summary>
    /// Adds a room event record.
    /// </summary>
    /// <param name="multiplayerEvent">The event to persist.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public Task AddEvent(MultiplayerEvent multiplayerEvent);
}
