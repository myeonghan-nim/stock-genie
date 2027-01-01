using StockGenie.Api.Data;
using StockGenie.Api.News;

namespace StockGenie.Tests;

public sealed class NewsTests(TestDatabases databases)
{
    private static readonly Sentiment Judge = new(["적자 축소", "상승", "수주"], ["적자", "축소", "하락"]);

    [Theory]
    [InlineData("새벽장터 적자 축소", Verdict.Good, "적자 축소", "")]
    [InlineData("새벽장터 적자", Verdict.Bad, "", "적자")]
    [InlineData("상승 뒤 하락", Verdict.Neutral, "상승", "하락")]
    [InlineData("적자 축소에도 적자, 또 적자", Verdict.Bad, "적자 축소", "적자")]
    [InlineData("아무 말", Verdict.Neutral, "", "")]
    [InlineData("", Verdict.Neutral, "", "")]
    public void The_longest_expression_wins(string text, Verdict verdict, string good, string bad)
    {
        var judgement = Judge.Judge(text);

        Assert.Equal((verdict, good, bad), (judgement.Verdict, string.Join(',', judgement.GoodWords), string.Join(',', judgement.BadWords)));
    }

    [Fact]
    public void Words_are_counted_without_particles_verbs_and_numbers()
    {
        var words = Words.Count(["반도체가 늘었다. 반도체는 2026년 강세", "회사는 \"반도체\" 수출을 늘린다", "평가"], 10);

        Assert.Equal([new("반도체", 3), new("강세", 1), new("수출", 1), new("평가", 1)], words);
        Assert.Single(Words.Count(["가나 다라 마바"], 1));
    }

    [Fact]
    public async Task A_search_judges_every_article_and_counts_the_verdicts()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateSeededAsync());

        var (_, body) = await app.GetAsync("/news?query=새벽장터");
        var items = body.GetProperty("items").EnumerateArray().ToList();

        Assert.Equal("2026-12-26 2026-12-10 2026-11-03", string.Join(' ', items.Select(i => i.Text("published_on"))));
        Assert.Equal(["bad", "good", "bad"], items.Select(i => i.Text("verdict")));
        Assert.Equal("적자 축소", items[1].GetProperty("good_words")[0].GetString());
        Assert.Equal(("GR08", "새벽장터"), (items[0].Text("stock_code"), items[0].Text("stock_name")));
        Assert.Equal((1, 2, 0), (body.Number("good"), body.Number("bad"), body.Number("neutral")));
        Assert.Equal("새벽장터", body.GetProperty("words")[0].Text("word"));
    }

    [Fact]
    public async Task A_stock_is_found_by_code_and_a_query_ignores_case()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateSeededAsync());

        Assert.Equal(3, (await app.GetAsync("/news?query=gr08")).Body.GetProperty("items").GetArrayLength());
        Assert.Equal(3, (await app.GetAsync("/news?query=quillbay")).Body.GetProperty("items").GetArrayLength());
        Assert.Equal(0, (await app.GetAsync("/news?query=없는말")).Body.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Wildcards_are_ordinary_characters()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateEmptyAsync());
        await using (var db = app.OpenDb())
        {
            db.News.AddRange(
                new NewsArticle { Title = "30% 할인", Summary = "a", PublishedOn = new(2026, 1, 1) },
                new NewsArticle { Title = "snake_case", Summary = @"back\slash", PublishedOn = new(2026, 1, 1) },
                new NewsArticle { Title = "보통", Summary = "글", PublishedOn = new(2026, 1, 1) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        foreach (var (query, title) in new[] { ("%25", "30% 할인"), ("_", "snake_case"), ("%5C", "snake_case") })
        {
            var (_, body) = await app.GetAsync($"/news?query={query}");
            Assert.Equal(title, Assert.Single(body.GetProperty("items").EnumerateArray()).Text("title"));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("?query=")]
    [InlineData("?query=%20%20")]
    [InlineData("?query=a%00b")]
    [InlineData("?query=123456789012345678901234567890123456789012345678901")]
    public async Task A_query_without_usable_text_is_invalid(string query)
    {
        await using var app = await TestApp.StartAsync(await databases.CreateEmptyAsync());

        (await app.GetAsync($"/news{query}")).IsError(422, "validation");
    }

    [Fact]
    public async Task A_refused_search_reads_as_a_sentence()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateEmptyAsync());

        var response = await app.GetAsync("/news?query=");

        Assert.Equal(
            "검색어에는 1자에서 50자까지 적어 주세요.",
            response.Body.GetProperty("error").GetProperty("message").GetString());
    }
}
