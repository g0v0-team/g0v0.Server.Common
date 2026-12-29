// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;
using g0v0.Server.Common.Database.Repository;
using g0v0.Server.Common.Fetching;
using Microsoft.EntityFrameworkCore;

namespace g0v0.Server.Common.Database.PostgreSQL.Repository;

/// <summary>
/// PostgreSQL-backed implementation of <see cref="IBeatmapRepository"/>.
/// </summary>
/// <param name="context">The database context.</param>
public class BeatmapRepository(PostgreSqlDbContext context) : IBeatmapRepository, IPostgreSqlRepository
{
    /// <inheritdoc/>
    public async Task<Beatmap?> GetByIdAsync(int beatmapId)
    {
        return await context.Beatmaps
            .FirstOrDefaultAsync(b => b.Id == beatmapId)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<Beatmap?> GetByChecksumAsync(string checksum)
    {
        return await context.Beatmaps
            .FirstOrDefaultAsync(b => b.Checksum == checksum)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Beatmap>> GetByFilenameAsync(string filename)
    {
        string? version = BeatmapFilename.ExtractVersion(filename);

        if (version is null)
        {
            return [];
        }

        string? creator = BeatmapFilename.ExtractCreator(filename);
        IQueryable<Beatmap> versionQuery = context.Beatmaps
            .AsNoTracking()
            .Include(b => b.BeatmapSet)
            .Where(b => b.Version == version);

        List<Beatmap> matches;

        if (creator is not null)
        {
            List<Beatmap> candidates = await versionQuery
                .Where(b => b.BeatmapSet != null && b.BeatmapSet.Creator == creator)
                .ToListAsync()
                .ConfigureAwait(false);
            matches = candidates.Where(b => BeatmapFilename.Matches(filename, b)).ToList();

            if (matches.Count > 0)
            {
                return matches;
            }
        }

        // The mapper name in a filename may have been sanitized (for example, '*' removed), so
        // retry without narrowing by creator before giving up on the version filter.
        List<Beatmap> versionCandidates = await versionQuery.ToListAsync().ConfigureAwait(false);
        matches = versionCandidates.Where(b => BeatmapFilename.Matches(filename, b)).ToList();

        if (matches.Count > 0 || creator is null)
        {
            return matches;
        }

        // Difficulty versions are sanitized in filenames as well. Only in this rare case fall back
        // to scanning the mapper's beatmaps and verifying the reconstructed filename in memory.
        List<Beatmap> creatorCandidates = await context.Beatmaps
            .AsNoTracking()
            .Include(b => b.BeatmapSet)
            .Where(b => b.BeatmapSet != null && b.BeatmapSet.Creator == creator)
            .ToListAsync()
            .ConfigureAwait(false);
        return creatorCandidates.Where(b => BeatmapFilename.Matches(filename, b)).ToList();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Beatmap>> GetByBeatmapSetIdAsync(int beatmapSetId)
    {
        return await context.Beatmaps
            .Where(b => b.BeatmapSetId == beatmapSetId)
            .ToListAsync()
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Beatmap>> GetByMapperIdAsync(int mapperId)
    {
        return await context.Beatmaps
            .Where(b => b.MapperId == mapperId)
            .ToListAsync()
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<Beatmap> GetOrFetchByIdAsync(int beatmapId, IFetcher fetcher, CancellationToken cancellationToken = default)
    {
        Beatmap? beatmap = await GetByIdAsync(beatmapId).ConfigureAwait(false);
        return beatmap ?? await fetcher.FetchBeatmapAsync(beatmapId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<Beatmap> GetOrFetchByChecksumAsync(string checksum, IFetcher fetcher, CancellationToken cancellationToken = default)
    {
        Beatmap? beatmap = await GetByChecksumAsync(checksum).ConfigureAwait(false);
        return beatmap ?? await fetcher.FetchBeatmapAsync(checksum, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task CreateAsync(Beatmap beatmap)
    {
        await context.Beatmaps.AddAsync(beatmap).ConfigureAwait(false);
        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task UpdateAsync(Beatmap beatmap)
    {
        context.Beatmaps.Update(beatmap);
        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(Beatmap beatmap)
    {
        context.Beatmaps.Remove(beatmap);
        await context.SaveChangesAsync().ConfigureAwait(false);
    }
}