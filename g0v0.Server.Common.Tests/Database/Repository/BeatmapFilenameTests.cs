// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using g0v0.Server.Common.Database.Models;
using g0v0.Server.Common.Database.Repository;
using NUnit.Framework;

namespace g0v0.Server.Common.Tests.Database.Repository;

[TestFixture]
public class BeatmapFilenameTests
{
    [TestCase("Artist - Title (Mapper) [Hard [Alt]].osu", "Hard [Alt]")]
    [TestCase("Artist - Title (Mapper) [Hard (Remix) [Alt]].osu", "Hard (Remix) [Alt]")]
    public void ExtractVersion_WhenVersionContainsNestedBrackets_ShouldReturnWholeVersion(string filename, string expected)
    {
        Assert.That(BeatmapFilename.ExtractVersion(filename), Is.EqualTo(expected));
    }

    [TestCase("Artist - Title (Mapper) [Hard [Alt]].osu", "Mapper")]
    [TestCase("Artist - Title (Mapper (A)) [Normal].osu", "Mapper (A)")]
    [TestCase("Artist - Title (TV Size) (Mapper) [Normal].osu", "Mapper")]
    public void ExtractCreator_ShouldReturnWholeMapperName(string filename, string expected)
    {
        Assert.That(BeatmapFilename.ExtractCreator(filename), Is.EqualTo(expected));
    }

    [Test]
    public void Matches_ShouldTrimMetadataWhitespace()
    {
        Beatmap beatmap = new()
        {
            Version = "Normal",
            BeatmapSet = new BeatmapSet
            {
                Artist = " Artist",
                Title = "Title",
                Creator = "Mapper",
            },
        };

        Assert.That(BeatmapFilename.Matches("Artist - Title (Mapper) [Normal].osu", beatmap), Is.True);
    }

    [Test]
    public void Matches_WhenMetadataIsSanitized_ShouldMatch()
    {
        Beatmap beatmap = new()
        {
            Version = "Normal*",
            BeatmapSet = new BeatmapSet
            {
                Artist = "Artist",
                Title = "Title",
                Creator = "Mapper*",
            },
        };

        Assert.That(BeatmapFilename.Matches("Artist - Title (Mapper) [Normal].osu", beatmap), Is.True);
    }

    [Test]
    public void CreateSearchPattern_ShouldInterleaveWildcards()
    {
        Assert.That(BeatmapFilename.CreateSearchPattern("Normal"), Is.EqualTo("N%o%r%m%a%l%"));
    }

    [Test]
    public void CreateSearchPattern_ShouldEscapeLikeMetacharacters()
    {
        Assert.That(BeatmapFilename.CreateSearchPattern("A_B%C\\D"), Is.EqualTo(@"A%\_%B%\%%C%\\%D%"));
    }
}