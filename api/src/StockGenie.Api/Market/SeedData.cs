using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Data;
using StockGenie.Api.Jobs;

namespace StockGenie.Api.Market;

public sealed record SeedStock(
    string Code, string Name, string Market, Currency Currency,
    decimal StartPrice, decimal Volatility, decimal MarketBeta, long BaseVolume,
    decimal SharesOutstanding, decimal Eps, decimal Dividend, decimal Revenue)
{
    public VirtualStock ToVirtualStock() =>
        new(Code, Market, Currency, StartPrice, Volatility, MarketBeta, BaseVolume);
}

public sealed record SeedNews(string Title, string Summary, DateOnly PublishedOn, string? StockCode = null);

public sealed record SeedSentiment(IReadOnlyList<string> Good, IReadOnlyList<string> Bad);

/// <summary>The files in the <c>seed</c> folder.</summary>
public sealed class SeedData(string directory)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Lazy<IReadOnlyList<SeedStock>> _stocks = new(() => Read<List<SeedStock>>(directory, "stocks.json"));

    public IReadOnlyList<SeedStock> Stocks => _stocks.Value;

    public SeedSentiment ReadSentiment() => Read<SeedSentiment>(directory, "sentiment.json");

    /// <summary>Adds what is missing; running it again changes nothing.</summary>
    public async Task LoadAsync(Db db, CancellationToken cancel = default)
    {
        await using var transaction = await JobLock.BeginAsync(db, cancel);
        var codes = await db.Stocks.Select(s => s.Code).ToHashSetAsync(cancel);
        db.Stocks.AddRange(Stocks.Where(s => !codes.Contains(s.Code)).Select(s => new Stock
        {
            Code = s.Code,
            Name = s.Name,
            Market = s.Market,
            Currency = s.Currency,
            IsVirtual = true,
            SharesOutstanding = s.SharesOutstanding,
            Eps = s.Eps,
            Dividend = s.Dividend,
            Revenue = s.Revenue,
        }));
        await db.SaveChangesAsync(cancel);

        var ids = await db.Stocks.Where(s => s.IsVirtual).ToDictionaryAsync(s => s.Code, s => s.Id, cancel);
        var titles = await db.News.Select(n => n.Title).ToHashSetAsync(cancel);
        var news = Read<List<SeedNews>>(directory, "news.json");
        db.News.AddRange(news.Where(n => !titles.Contains(n.Title)).Select(n => new NewsArticle
        {
            Title = n.Title,
            Summary = n.Summary,
            PublishedOn = n.PublishedOn,
            StockId = n.StockCode is null ? null : ids[n.StockCode],
        }));
        await db.SaveChangesAsync(cancel);
        await transaction.CommitAsync(cancel);
    }

    private static T Read<T>(string directory, string file)
    {
        using var stream = File.OpenRead(Path.Combine(directory, file));
        return JsonSerializer.Deserialize<T>(stream, Json)!;
    }
}
