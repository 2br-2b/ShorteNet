using Microsoft.Data.Sqlite;

namespace ShorteNet.Tests;

public sealed class LinkStoreTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("shortenet-").FullName;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(dir, recursive: true);
    }

    LinkStore NewStore(Func<string>? codes = null)
    {
        var store = new LinkStore(Path.Combine(dir, "links.db"), codes);
        store.EnsureCreated();
        return store;
    }

    [Fact]
    public void NewCodeHasSevenUnambiguousCharacters()
    {
        for (var i = 0; i < 200; i++)
            Assert.Matches("^[2-9a-hjkmnp-z]{7}$", LinkStore.NewCode());
    }

    // 1000 codes from 31^7 possibilities collide with probability ~1.8e-5 (Wolfram), so this won't flake.
    [Fact]
    public void NewCodesAreUnique()
    {
        var codes = Enumerable.Range(0, 1000).Select(_ => LinkStore.NewCode()).ToHashSet();
        Assert.Equal(1000, codes.Count);
    }

    [Fact]
    public void CreatedLinkCanBeFound()
    {
        var store = NewStore();

        var created = store.Create("https://example.com/page").Link!;
        var found = store.Find(created.Code);

        Assert.NotNull(found);
        Assert.Equal(created.Code, found.Code);
        Assert.Equal("https://example.com/page", found.Url);
        Assert.Equal(0, found.ClickCount);
    }

    [Fact]
    public void FindUnknownCodeReturnsNull() => Assert.Null(NewStore().Find("zzzzzzz"));

    [Fact]
    public void EnsureCreatedMakesMissingDirectory()
    {
        var store = new LinkStore(Path.Combine(dir, "nested", "deeper", "links.db"));
        store.EnsureCreated();
        Assert.NotNull(store.Create("https://example.com/").Link);
    }

    [Fact]
    public void DataSurvivesANewStoreInstance()
    {
        var code = NewStore().Create("https://example.com/").Link!.Code;
        Assert.NotNull(NewStore().Find(code));
    }

    [Theory]
    [InlineData("https://example.com", "https://example.com/")]
    [InlineData("http://example.com/a?b=c#d", "http://example.com/a?b=c#d")]
    [InlineData("  https://example.com/x  ", "https://example.com/x")]
    [InlineData("HTTPS://Example.COM/Path", "https://example.com/Path")]
    public void CreateNormalizesUrl(string input, string expected) =>
        Assert.Equal(expected, NewStore().Create(input).Link!.Url);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("example.com")]
    [InlineData("/relative/path")]
    [InlineData("ftp://example.com/file")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///etc/passwd")]
    [InlineData("mailto:someone@example.com")]
    [InlineData("data:text/html,hello")]
    public void CreateRejectsNonHttpUrls(string? input)
    {
        var store = NewStore();
        Assert.Equal(CreateError.InvalidUrl, store.Create(input).Error);
        Assert.Empty(store.List());
    }

    [Fact]
    public void ListIsNewestFirst()
    {
        var store = NewStore();
        var first = store.Create("https://example.com/1").Link!;
        var second = store.Create("https://example.com/2").Link!;

        Assert.Equal([second.Code, first.Code], store.List().Select(link => link.Code));
    }

    [Fact]
    public void ListCountsClicksPerLink()
    {
        var store = NewStore();
        var clicked = store.Create("https://example.com/clicked").Link!;
        var ignored = store.Create("https://example.com/ignored").Link!;
        store.RecordClick(clicked.Code, "203.0.113.1", null);
        store.RecordClick(clicked.Code, "203.0.113.2", null);

        var counts = store.List().ToDictionary(link => link.Code, link => link.ClickCount);

        Assert.Equal(2, counts[clicked.Code]);
        Assert.Equal(0, counts[ignored.Code]);
        Assert.Equal(2, store.Find(clicked.Code)!.ClickCount);
    }

    [Fact]
    public void ClicksAreNewestFirstAndKeepIp()
    {
        var store = NewStore();
        var link = store.Create("https://example.com/").Link!;
        store.RecordClick(link.Code, "203.0.113.1", null);
        store.RecordClick(link.Code, null, null);

        var clicks = store.Clicks(link.Code);

        Assert.Equal([null, "203.0.113.1"], clicks.Select(click => click.Ip));
        Assert.All(clicks, click => Assert.Equal(TimeSpan.Zero, click.ClickedAt.Offset));
    }

    [Fact]
    public void ClicksForUnknownCodeIsEmpty() => Assert.Empty(NewStore().Clicks("zzzzzzz"));

    [Fact]
    public void RecordClickForUnknownCodeThrows() =>
        Assert.Throws<SqliteException>(() => NewStore().RecordClick("zzzzzzz", "203.0.113.1", null));

    [Fact]
    public void DeleteRemovesLinkAndItsClicks()
    {
        var store = NewStore();
        var link = store.Create("https://example.com/").Link!;
        store.RecordClick(link.Code, "203.0.113.1", null);

        Assert.True(store.Delete(link.Code));
        Assert.Null(store.Find(link.Code));
        Assert.Empty(store.Clicks(link.Code));
    }

    [Fact]
    public void DeleteUnknownCodeReturnsFalse() => Assert.False(NewStore().Delete("zzzzzzz"));

    [Fact]
    public void CreateRetriesWhenCodeIsTaken()
    {
        var codes = new Queue<string>(["aaaaaaa", "aaaaaaa", "bbbbbbb"]);
        var store = NewStore(codes.Dequeue);

        Assert.Equal("aaaaaaa", store.Create("https://example.com/1").Link!.Code);
        Assert.Equal("bbbbbbb", store.Create("https://example.com/2").Link!.Code);
    }

    [Fact]
    public void CreateGivesUpAfterFiveCollisions()
    {
        var calls = 0;
        var store = NewStore(() => { calls++; return "aaaaaaa"; });
        store.Create("https://example.com/1");
        calls = 0;

        Assert.Throws<InvalidOperationException>(() => store.Create("https://example.com/2"));
        Assert.Equal(5, calls);
    }

    [Fact]
    public void CustomCodeIsStoredLowercaseAndFoundInAnyCase()
    {
        var store = NewStore();

        Assert.Equal("my-repo", store.Create("https://example.com/", "My-Repo").Link!.Code);
        Assert.Equal("my-repo", store.Find("MY-REPO")!.Code);
    }

    [Fact]
    public void CustomCodeDifferingOnlyInCaseIsTaken()
    {
        var store = NewStore();
        store.Create("https://example.com/1", "my-repo");

        Assert.Equal(CreateError.CodeTaken, store.Create("https://example.com/2", "MY-REPO").Error);
        Assert.Equal("https://example.com/1", Assert.Single(store.List()).Url);
    }
}
