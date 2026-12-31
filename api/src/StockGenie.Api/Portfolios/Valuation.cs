using StockGenie.Api.Data;
using StockGenie.Api.Market;
using StockGenie.Api.Stocks;

namespace StockGenie.Api.Portfolios;

public sealed record DatedValue(DateOnly Date, decimal Value)
{
    /// <summary>One value that holds for every day: a typed-in price, or the rate of a won holding.</summary>
    public static IReadOnlyList<DatedValue> Always(decimal value) => [new(DateOnly.MinValue, value)];
}

/// <param name="Prices">In the holding's own currency, oldest first, at least one.</param>
/// <param name="Rates">Won for one unit of that currency, oldest first, at least one.</param>
public sealed record Position(
    Currency Currency, HoldingCategory Category, long Quantity, decimal BuyPrice,
    IReadOnlyList<DatedValue> Prices, IReadOnlyList<DatedValue> Rates)
{
    // The buy amount uses today's rate too, so gains and losses from the exchange rate are left out.
    public decimal ExactBuyKrw => Quantity * BuyPrice * Rates[^1].Value;
    public decimal ExactValueKrw => Quantity * Prices[^1].Value * Rates[^1].Value;
    public decimal BuyKrw => Won(ExactBuyKrw);
    public decimal ValueKrw => Won(ExactValueKrw);

    public static decimal Won(decimal amount) => Math.Round(amount, 0, MidpointRounding.AwayFromZero);
}

/// <summary>What a portfolio is worth. Amounts add up holdings rounded to whole won, as the page shows them.</summary>
public static class Valuation
{
    private const int TrendDays = 60;

    public static Totals Total(IReadOnlyList<Position> positions)
    {
        var (buy, value) = (positions.Sum(p => p.BuyKrw), positions.Sum(p => p.ValueKrw));
        // From the exact amounts: a holding of a tenth of a won would otherwise divide by zero.
        decimal? rate = positions.Count == 0
            ? null
            : Figures.Change(positions.Sum(p => p.ExactBuyKrw), positions.Sum(p => p.ExactValueKrw));
        return new Totals(buy, value, value - buy, rate);
    }

    /// <returns>The percentage of the value for which <paramref name="isFirst"/> holds, and the rest up to 100.</returns>
    public static (decimal First, decimal Second)? Split(IReadOnlyList<Position> positions, Func<Position, bool> isFirst)
    {
        if (positions.Count == 0)
            return null;
        var share = 100 * positions.Where(isFirst).Sum(p => p.ExactValueKrw) / positions.Sum(p => p.ExactValueKrw);
        var first = Math.Round(share, 1, MidpointRounding.AwayFromZero);
        return (first, 100 - first);
    }

    /// <summary>
    /// The value of today's holdings on each of the last 60 weekdays, starting where every holding has a price.
    /// A day without a price or rate keeps the one before it.
    /// </summary>
    /// <param name="lastClosed">The trend goes on past this day when a newer price is known.</param>
    public static IReadOnlyList<TrendPoint> Trend(IReadOnlyList<Position> positions, DateOnly lastClosed)
    {
        if (positions.Count == 0)
            return [];

        var until = positions.SelectMany(p => new[] { p.Prices[^1].Date, p.Rates[^1].Date }).Append(lastClosed).Max();
        // 60 weekdays are twelve whole weeks.
        var days = TradingDays.Between(until.AddDays(1 - TrendDays / 5 * 7), until).ToList();
        var from = positions.SelectMany(p => new[] { p.Prices[0].Date, p.Rates[0].Date }).Max();
        var totals = new decimal[days.Count];
        foreach (var position in positions)
        {
            var (prices, rates) = (Carry(position.Prices, days), Carry(position.Rates, days));
            for (var i = 0; i < days.Count; i++)
                totals[i] += Position.Won(position.Quantity * prices[i] * rates[i]);
        }
        return [.. days.Zip(totals, (day, total) => new TrendPoint(day, total)).Where(p => p.Date >= from)];
    }

    /// <returns>For each day the latest value on or before it, or 0 before the first one.</returns>
    private static decimal[] Carry(IReadOnlyList<DatedValue> values, IReadOnlyList<DateOnly> days)
    {
        var carried = new decimal[days.Count];
        var next = 0;
        for (var i = 0; i < days.Count; i++)
        {
            while (next < values.Count && values[next].Date <= days[i])
                next++;
            carried[i] = next == 0 ? 0 : values[next - 1].Value;
        }
        return carried;
    }
}
