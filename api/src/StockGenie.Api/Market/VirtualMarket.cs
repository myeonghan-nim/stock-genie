using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using StockGenie.Api.Data;

namespace StockGenie.Api.Market;

public sealed record Bar(DateOnly Date, decimal Open, decimal High, decimal Low, decimal Close, long Volume);

/// <param name="Volatility">Typical size of the stock's own daily move, as a fraction.</param>
/// <param name="MarketBeta">How strongly the stock follows its market.</param>
public sealed record VirtualStock(
    string Code, string Market, Currency Currency, decimal StartPrice,
    decimal Volatility, decimal MarketBeta, long BaseVolume);

/// <summary>
/// Made-up prices. A day depends only on the code, the date and the previous close, and is computed
/// with integers and decimals, so any machine at any time gets the same history.
/// Moves are random with an average of zero: there is deliberately nothing to predict.
/// </summary>
public static class VirtualMarket
{
    public static readonly DateOnly FirstDay = new(2025, 1, 2);
    public const decimal StartRate = 1380m;

    private const decimal MarketVolatility = 0.008m;
    private const decimal RateVolatility = 0.004m;

    public static Bar NextBar(VirtualStock stock, DateOnly date, decimal previousClose)
    {
        var digits = stock.Currency == Currency.KRW ? 0 : 2;
        var volatility = stock.Volatility;
        var move = stock.MarketBeta * MarketVolatility * Normal($"market:{stock.Market}", date, "move")
            + volatility * Normal(stock.Code, date, "move");

        var close = Price(previousClose * (1 + move), digits);
        var open = Price(previousClose * (1 + 0.3m * volatility * Normal(stock.Code, date, "open")), digits);
        var high = Price(Math.Max(open, close) * (1 + 0.4m * volatility * Math.Abs(Normal(stock.Code, date, "high"))), digits);
        var low = Price(Math.Min(open, close) * (1 - 0.4m * volatility * Math.Abs(Normal(stock.Code, date, "low"))), digits);

        // Busier on days with a big move; the noise is at most six, so the factor stays above zero.
        var activity = (1 + 0.15m * Normal(stock.Code, date, "volume")) * (1 + 10 * Math.Abs(move));
        var volume = Math.Max(1, (long)(stock.BaseVolume * activity));
        return new Bar(date, open, high, low, close, volume);
    }

    public static decimal NextRate(DateOnly date, decimal previous) =>
        Price(previous * (1 + RateVolatility * Normal("fx:USDKRW", date, "move")), 2);

    private static decimal Price(decimal value, int digits)
    {
        var smallest = digits == 0 ? 1m : 0.01m;
        return Math.Max(smallest, Math.Round(value, digits, MidpointRounding.AwayFromZero));
    }

    /// <summary>
    /// Close to a standard normal value: twelve uniform values added up have a variance of one.
    /// Always between -6 and 6.
    /// </summary>
    private static decimal Normal(string key, DateOnly date, string purpose)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(Encoding.UTF8.GetBytes($"{key}|{date:yyyy-MM-dd}|{purpose}"), hash);
        var sum = 0;
        for (var i = 0; i < 12; i++)
            sum += BinaryPrimitives.ReadUInt16LittleEndian(hash[(2 * i)..]);
        return (2 * sum - 12 * ushort.MaxValue) / 131072m;
    }
}
