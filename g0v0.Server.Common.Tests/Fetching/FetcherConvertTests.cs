// Copyright (c) GooGuTeam. License under MIT License. See LICENSE in the project root for license information.

using System.Net;
using g0v0.Server.Common.Beatmaps;
using g0v0.Server.Common.Fetching;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using BeatmapModel = g0v0.Server.Common.Database.Models.Beatmap;
using BeatmapSetModel = g0v0.Server.Common.Database.Models.BeatmapSet;

namespace g0v0.Server.Common.Tests.Fetching;

public partial class FetcherTests
{
    private static readonly int[] ExpectedSearchModes = [0, 1, 2, 3];
    private static readonly int[] ExpectedNativeBeatmapIds = [5802334, 5802335, 5802336];

    [Test]
    public async Task FetchBeatmapSetAsync_WithConverts_ShouldPersistOnlyNativeBeatmaps()
    {
        JObject payload = SetWithConverts();
        StubHttpMessageHandler handler = new(
            ("/oauth/token", TokenResponse("access-1", 3600)),
            ("/api/v2/beatmapsets/55", ConvertJsonResponse(payload)));
        FakeBeatmapSetRepository repository = new();
        using Fetcher fetcher = CreateFetcher(handler, new FakeStringCache(), repository);

        BeatmapSetModel set = await fetcher.FetchBeatmapSetAsync(55);

        AssertNativeBeatmaps(set);
        AssertNativeBeatmaps(repository.Sets[55]);
    }

    [TestCase("id")]
    [TestCase("checksum")]
    [TestCase("filename")]
    public async Task FetchBeatmapAsync_WithConverts_ShouldPreserveNativeBeatmapsAndSiblings(string lookupType)
    {
        JObject payload = SetWithConverts();
        JToken lookup = payload["beatmaps"]![0]!;
        StubHttpMessageHandler handler = new(
            ("/oauth/token", TokenResponse("access-1", 3600)),
            ("/api/v2/beatmaps/lookup", ConvertJsonResponse(lookup)),
            ("/api/v2/beatmapsets/55", ConvertJsonResponse(payload)));
        FakeBeatmapSetRepository repository = new();
        using Fetcher fetcher = CreateFetcher(handler, new FakeStringCache(), repository);

        BeatmapModel? beatmap = lookupType switch
        {
            "id" => await fetcher.FetchBeatmapAsync(5802334),
            "checksum" => await fetcher.FetchBeatmapAsync("abc123"),
            _ => await fetcher.FetchBeatmapByFilenameAsync("Artist - Title (Mapper) [extra].osu"),
        };

        Assert.That(beatmap, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(beatmap!.Mode, Is.Zero);
            Assert.That(beatmap.Version, Is.EqualTo("extra"));
            Assert.That(beatmap.CircleSize, Is.EqualTo(4.3f));
        });
        AssertNativeBeatmaps(repository.Sets[55]);
    }

    [Test]
    public async Task FetchBeatmapAsync_WhenLookupIsMissingFromSet_ShouldPersistNativeLookup()
    {
        JObject payload = SetWithConverts();
        JToken lookup = payload["beatmaps"]![0]!.DeepClone();
        ((JArray)payload["beatmaps"]!).RemoveAt(0);
        StubHttpMessageHandler handler = new(
            ("/oauth/token", TokenResponse("access-1", 3600)),
            ("/api/v2/beatmaps/lookup?id=5802334", ConvertJsonResponse(lookup)),
            ("/api/v2/beatmapsets/55", ConvertJsonResponse(payload)));
        FakeBeatmapSetRepository repository = new();
        using Fetcher fetcher = CreateFetcher(handler, new FakeStringCache(), repository);

        BeatmapModel beatmap = await fetcher.FetchBeatmapAsync(5802334);

        Assert.That(beatmap.Id, Is.EqualTo(5802334));
        AssertNativeBeatmaps(repository.Sets[55]);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task FetchBeatmapSetAsync_WithoutConverts_ShouldPersistNativeBeatmaps(bool nullConverts)
    {
        JObject payload = SetWithConverts();
        payload["converts"] = nullConverts ? JValue.CreateNull() : new JArray();
        StubHttpMessageHandler handler = new(
            ("/oauth/token", TokenResponse("access-1", 3600)),
            ("/api/v2/beatmapsets/55", ConvertJsonResponse(payload)));
        FakeBeatmapSetRepository repository = new();
        using Fetcher fetcher = CreateFetcher(handler, new FakeStringCache(), repository);

        BeatmapSetModel set = await fetcher.FetchBeatmapSetAsync(55);

        AssertNativeBeatmaps(set);
        AssertNativeBeatmaps(repository.Sets[55]);
    }

    [Test]
    public async Task FetchSearchAsync_WithConverts_ShouldReturnVirtualConvertsWithoutPersisting()
    {
        JObject response = new()
        {
            ["beatmapsets"] = new JArray(SetWithConverts()),
            ["total"] = 1,
        };
        StubHttpMessageHandler handler = new(
            ("/oauth/token", TokenResponse("access-1", 3600)),
            ("/api/v2/beatmapsets/search", ConvertJsonResponse(response)));
        FakeBeatmapSetRepository repository = new();
        using Fetcher fetcher = CreateFetcher(handler, new FakeStringCache(), repository);

        BeatmapSearchResult result = await fetcher.FetchSearchAsync(new BeatmapSearchQuery(), cursor: null);

        BeatmapModel[] maps = result.BeatmapSets.Single().Beatmaps.ToArray();
        Assert.That(maps.Where(b => b.Id == 5802334).Select(b => b.Mode), Is.EquivalentTo(ExpectedSearchModes));
        Assert.That(maps, Has.Length.EqualTo(8));
        Assert.That(repository.Sets, Is.Empty);
    }

    private static JObject SetWithConverts()
    {
        JObject payload = JObject.Parse(SetResponse().Content);
        JArray native = (JArray)payload["beatmaps"]!;
        JObject first = (JObject)native[0];
        first["version"] = "extra";
        first["cs"] = 4.3f;

        JObject mania = MakeConvertedBeatmap(first, 3, "[5K] extra", 5);
        JObject taiko = MakeConvertedBeatmap(first, 1, "extra", 4.3f);
        JObject catchMode = MakeConvertedBeatmap(first, 2, "extra", 4.3f);
        JObject maniaSeven = MakeConvertedBeatmap(first, 3, "[7K] extra", 7);

        JObject sibling = MakeConvertedBeatmap((JObject)native[1], 3, "[7K] Hard", 7);
        JObject orphan = MakeConvertedBeatmap(first, 3, "[4K] orphan", 4);
        orphan["id"] = 5802399;

        JObject nativeMania = (JObject)first.DeepClone();
        nativeMania["id"] = 5802336;
        nativeMania["mode_int"] = 3;
        nativeMania["version"] = "[4K] native mania";
        nativeMania["cs"] = 4;
        native.Add(nativeMania);

        payload["converts"] = new JArray(taiko, catchMode, mania, maniaSeven, sibling, orphan);
        return payload;
    }

    private static JObject MakeConvertedBeatmap(JObject source, int mode, string version, float cs)
    {
        JObject converted = (JObject)source.DeepClone();
        converted["mode_int"] = mode;
        converted["version"] = version;
        converted["cs"] = cs;
        converted["difficulty_rating"] = 1.5;
        converted["convert"] = true;
        return converted;
    }

    private static void AssertNativeBeatmaps(BeatmapSetModel set)
    {
        Assert.That(set.Beatmaps.Select(b => b.Id), Is.EquivalentTo(ExpectedNativeBeatmapIds));
        BeatmapModel first = set.Beatmaps.Single(b => b.Id == 5802334);
        BeatmapModel sibling = set.Beatmaps.Single(b => b.Id == 5802335);
        BeatmapModel nativeMania = set.Beatmaps.Single(b => b.Id == 5802336);
        Assert.Multiple(() =>
        {
            Assert.That(first.Mode, Is.Zero);
            Assert.That(first.Version, Is.EqualTo("extra"));
            Assert.That(first.CircleSize, Is.EqualTo(4.3f));
            Assert.That(first.DifficultyRating, Is.EqualTo(5.2));
            Assert.That(sibling.Mode, Is.Zero);
            Assert.That(sibling.Version, Is.EqualTo("Hard"));
            Assert.That(sibling.CircleSize, Is.EqualTo(4.0f));
            Assert.That(nativeMania.Mode, Is.EqualTo(3));
            Assert.That(nativeMania.Version, Is.EqualTo("[4K] native mania"));
            Assert.That(nativeMania.CircleSize, Is.EqualTo(4.0f));
        });
    }

    private static StubResponse ConvertJsonResponse(JToken token) => new(HttpStatusCode.OK, token.ToString());
}