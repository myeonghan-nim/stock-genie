using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Data;

namespace StockGenie.Api.Market;

public sealed record SeedStock(
    string Code, string Name, string Market, Currency Currency,
    decimal StartPrice, decimal Volatility, decimal MarketBeta, long BaseVolume,
    decimal SharesOutstanding, decimal Eps, decimal Dividend, decimal Revenue)
{
    public VirtualStock ToVirtualStock() =>
        new(Code, Market, Currency, StartPrice, Volatility, MarketBeta, BaseVolume);
}

/// <summary>The files in the <c>seed</c> folder.</summary>
public sealed class SeedData(string directory)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Lazy<IReadOnlyList<SeedStock>> _stocks = new(() => Read<SeedStock>(directory, "stocks.json"));

    public IReadOnlyList<SeedStock> Stocks => _stocks.Value;

    /// <summary>Adds what is missing; running it again changes nothing.</summary>
    public async Task LoadAsync(Db db, CancellationToken cancel = default)
    {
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
    }

    private static List<T> Read<T>(string directory, string file)
    {
        using var stream = File.OpenRead(Path.Combine(directory, file));
        return JsonSerializer.Deserialize<List<T>>(stream, Json)!;
    }
}
