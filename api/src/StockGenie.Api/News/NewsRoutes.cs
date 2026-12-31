using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Data;
using StockGenie.Api.Http;

namespace StockGenie.Api.News;

public sealed record NewsResponse(
    string Query, int Good, int Bad, int Neutral, IReadOnlyList<WordCount> Words, IReadOnlyList<NewsItem> Items);

public sealed record NewsItem(
    int Id, string Title, string Summary, DateOnly PublishedOn, string? StockCode, string? StockName,
    Verdict Verdict, IReadOnlyList<string> GoodWords, IReadOnlyList<string> BadWords);

public static class NewsRoutes
{
    private const int MaxItems = 100;
    private const int MaxWords = 40;

    public static void MapNews(this IEndpointRouteBuilder routes) => routes.MapGet("/news", SearchAsync);

    private static async Task<NewsResponse> SearchAsync(
        Db db, Sentiment sentiment, CancellationToken cancel, string? query = null)
    {
        var text = Input.Text(query, "검색어", 50);
        var lower = text.ToLowerInvariant();
        var articles = await db.News.AsNoTracking().Include(n => n.Stock)
            .Where(n => n.Title.ToLower().Contains(lower)
                || n.Summary.ToLower().Contains(lower)
                || (n.Stock != null && (n.Stock.Name.ToLower() == lower || n.Stock.Code.ToLower() == lower)))
            .OrderByDescending(n => n.PublishedOn).ThenBy(n => n.Id)
            .Take(MaxItems)
            .ToListAsync(cancel);

        var items = articles.Select(n =>
        {
            var judgement = sentiment.Judge($"{n.Title}\n{n.Summary}");
            return new NewsItem(
                n.Id, n.Title, n.Summary, n.PublishedOn, n.Stock?.Code, n.Stock?.Name,
                judgement.Verdict, judgement.GoodWords, judgement.BadWords);
        }).ToList();

        return new NewsResponse(
            text,
            items.Count(i => i.Verdict == Verdict.Good),
            items.Count(i => i.Verdict == Verdict.Bad),
            items.Count(i => i.Verdict == Verdict.Neutral),
            Words.Count(articles.SelectMany(a => new[] { a.Title, a.Summary }), MaxWords),
            items);
    }
}
