// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Text;
using g0v0.Server.Common.Database.Models;

namespace g0v0.Server.Common.Database.Repository;

/// <summary>
/// Parses stable <c>.osu</c> filenames and matches them against stored beatmaps.
/// </summary>
/// <remarks>
/// The stable client identifies a local beatmap by its filename, which the game builds as
/// <c>Artist - Title (Mapper) [Version].osu</c> from the beatmap metadata. Invalid filename
/// characters are removed when the archive/file was created, so matching rebuilds the same
/// candidate names from the stored metadata instead of relying on the difficulty version alone.
/// </remarks>
public static class BeatmapFilename
{
    private static readonly char[] InvalidNameCharacters = ['\\', '/', ':', '*', '?', '"', '<', '>', '|'];

    /// <summary>
    /// Extracts the difficulty version from a filename.
    /// </summary>
    /// <param name="filename">The filename as sent by the client, with or without the <c>.osu</c> suffix.</param>
    /// <returns>The bracketed version, the whole name without its suffix when unbracketed, or <see langword="null"/> when the name is blank.</returns>
    public static string? ExtractVersion(string? filename)
    {
        string? name = Normalize(filename, stripExtension: true);

        if (name is null)
        {
            return null;
        }

        int close = name.LastIndexOf(']');
        int open = close >= 0 ? FindMatchingOpen(name, close, '[', ']') : -1;
        return open >= 0 && close > open
            ? name[(open + 1)..close]
            : name;
    }

    /// <summary>
    /// Extracts the mapper name from the parenthesised part of a filename.
    /// </summary>
    /// <param name="filename">The filename as sent by the client.</param>
    /// <returns>The mapper name, or <see langword="null"/> when the name does not contain one.</returns>
    public static string? ExtractCreator(string? filename)
    {
        string? name = Normalize(filename, stripExtension: true);

        if (name is null)
        {
            return null;
        }

        int closeVersion = name.LastIndexOf(']');
        int openVersion = closeVersion >= 0 ? FindMatchingOpen(name, closeVersion, '[', ']') : -1;
        string prefix = openVersion >= 0 && closeVersion > openVersion
            ? name[..openVersion].TrimEnd()
            : name;

        if (!prefix.EndsWith(')'))
        {
            return null;
        }

        int openCreator = FindMatchingOpen(prefix, prefix.Length - 1, '(', ')');
        return openCreator >= 0
            ? prefix[(openCreator + 1)..^1]
            : null;
    }

    /// <summary>
    /// Determines whether a filename identifies the given beatmap.
    /// </summary>
    /// <param name="filename">The filename as sent by the stable client.</param>
    /// <param name="beatmap">The stored beatmap, with <see cref="Beatmap.BeatmapSet"/> loaded.</param>
    /// <returns><see langword="true"/> when the filename matches the beatmap's metadata.</returns>
    public static bool Matches(string? filename, Beatmap beatmap)
    {
        string? target = Normalize(filename, stripExtension: false);

        if (target is null)
        {
            return false;
        }

        if (!target.EndsWith(".osu", StringComparison.OrdinalIgnoreCase))
        {
            target += ".osu";
        }

        if (beatmap.BeatmapSet is not { } set)
        {
            return false;
        }

        string creator = Clean(set.Creator);
        string version = Clean(beatmap.Version);

        return (
                from artist in MetadataValues(set.Artist, set.ArtistUnicode)
                from title in MetadataValues(set.Title, set.TitleUnicode)
                select Normalize($"{artist} - {title} ({creator}) [{version}].osu", stripExtension: false))
            .Any(candidate => string.Equals(candidate, target, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Builds a case-sensitive SQL <c>LIKE</c> superset pattern for stored values that clean to
    /// <paramref name="value"/>.
    /// </summary>
    /// <param name="value">The cleaned value to match, typically parsed from a filename.</param>
    /// <returns>
    /// A pattern whose characters appear in order with wildcards between them, used to narrow
    /// database candidates before the exact check; callers must still verify results with
    /// <see cref="Matches"/>.
    /// </returns>
    /// <remarks>
    /// Cleaning only removes characters, so a stored value that cleans to <paramref name="value"/>
    /// and starts with its first character contains its characters in order, possibly separated by
    /// removed characters. No leading wildcard is emitted so the pattern stays usable with a prefix
    /// index range scan; a stored value that begins with a removed character is not matched.
    /// </remarks>
    public static string CreateSearchPattern(string value)
    {
        if (value.Length == 0)
        {
            return "%";
        }

        StringBuilder builder = new((value.Length * 2) + 1);

        foreach (char c in value)
        {
            if (c is '\\' or '%' or '_')
            {
                builder.Append('\\');
            }

            builder.Append(c);
            builder.Append('%');
        }

        return builder.ToString();
    }

    private static IEnumerable<string> MetadataValues(string? primary, string? unicode)
    {
        string cleanedPrimary = Clean(primary);
        string cleanedUnicode = Clean(unicode);

        if (cleanedPrimary.Length > 0)
        {
            yield return cleanedPrimary;
        }

        if (cleanedUnicode.Length > 0 && !string.Equals(cleanedUnicode, cleanedPrimary, StringComparison.Ordinal))
        {
            yield return cleanedUnicode;
        }
    }

    private static string Clean(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        StringBuilder builder = new(value.Length);

        foreach (char c in value.Where(c => Array.IndexOf(InvalidNameCharacters, c) < 0 && c >= ' '))
        {
            builder.Append(c);
        }

        return builder.ToString();
    }

    private static int FindMatchingOpen(string value, int closeIndex, char openChar, char closeChar)
    {
        int depth = 0;

        for (int i = closeIndex; i >= 0; i--)
        {
            if (value[i] == closeChar)
            {
                depth++;
            }
            else if (value[i] == openChar && --depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static string? Normalize(string? filename, bool stripExtension)
    {
        if (string.IsNullOrWhiteSpace(filename))
        {
            return null;
        }

        string name = filename.Trim();
        int separator = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\'));

        if (separator >= 0)
        {
            name = name[(separator + 1)..];
        }

        if (stripExtension && name.EndsWith(".osu", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^4];
        }

        return name;
    }
}