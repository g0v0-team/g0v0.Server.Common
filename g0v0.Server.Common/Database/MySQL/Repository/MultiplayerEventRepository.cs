// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;
using g0v0.Server.Common.Database.Repository;

namespace g0v0.Server.Common.Database.MySQL.Repository;

/// <summary>
/// Persists multiplayer room events in the legacy MySQL schema.
/// </summary>
public class MultiplayerEventRepository(MysqlDbContext context) : IMultiplayerEventRepository, IMySqlRepository
{
    /// <inheritdoc/>
    public async Task AddEvent(MultiplayerEvent multiplayerEvent)
    {
        context.Add(multiplayerEvent);
        await context.SaveChangesAsync().ConfigureAwait(false);
    }
}
