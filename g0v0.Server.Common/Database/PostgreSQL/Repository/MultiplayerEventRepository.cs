// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;
using g0v0.Server.Common.Database.Repository;

namespace g0v0.Server.Common.Database.PostgreSQL.Repository;

/// <summary>
/// Persists multiplayer room events in the v2 PostgreSQL schema.
/// </summary>
public class MultiplayerEventRepository(PostgreSqlDbContext context) : IMultiplayerEventRepository, IPostgreSqlRepository
{
    /// <inheritdoc/>
    public async Task AddEvent(MultiplayerEvent multiplayerEvent)
    {
        context.Add(multiplayerEvent);
        await context.SaveChangesAsync().ConfigureAwait(false);
    }
}
