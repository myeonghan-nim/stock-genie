using StockGenie.Api.Market;

namespace StockGenie.Api.Stocks;

/// <summary>Numbers worked out from a price history, oldest day first.</summary>
public static class Figures
{
    private const int MinBetaDays = 60;

    /// <returns>The change in percent.</returns>
    public static decimal Change(decimal from, decimal to) => Math.Round(100 * (to - from) / from, 2, MidpointRounding.AwayFromZero);

    /// <summary>Against the last close on or before the same day a year earlier; null without a full year.</summary>
    public static decimal? YearChange(IReadOnlyList<Bar> bars)
    {
        var yearAgo = bars.LastOrDefault(b => b.Date <= bars[^1].Date.AddYears(-1));
        return yearAgo is null ? null : Change(yearAgo.Close, bars[^1].Close);
    }

    public static IEnumerable<Bar> Since(IReadOnlyList<Bar> bars, DateOnly after) => bars.Where(b => b.Date > after);

    /// <summary>
    /// How strongly the stock moves with the average stock of its market over the last year.
    /// Null with fewer than 60 shared days, or when the market did not move.
    /// </summary>
    /// <param name="market">The closes of every stock of the market, the stock itself included.</param>
    public static decimal? Beta(
        IReadOnlyDictionary<DateOnly, decimal> own, IReadOnlyList<IReadOnlyDictionary<DateOnly, decimal>> market)
    {
        if (market.Count < 2)
            return null;

        var ownReturns = Returns(own);
        var marketReturns = market.SelectMany(Returns).ToLookup(r => r.Key, r => r.Value);
        // A day on which only this stock has a return would compare it with itself.
        var pairs = ownReturns.Where(r => marketReturns[r.Key].Skip(1).Any()).Select(r => (Own: r.Value, Market: marketReturns[r.Key].Average())).ToList();
        if (pairs.Count < MinBetaDays)
            return null;

        var (ownMean, marketMean) = (pairs.Average(p => p.Own), pairs.Average(p => p.Market));
        var variance = pairs.Sum(p => (p.Market - marketMean) * (p.Market - marketMean));
        var covariance = pairs.Sum(p => (p.Own - ownMean) * (p.Market - marketMean));
        return variance == 0 ? null : Math.Round(covariance / variance, 2, MidpointRounding.AwayFromZero);
    }

    private static Dictionary<DateOnly, decimal> Returns(IReadOnlyDictionary<DateOnly, decimal> closes)
    {
        var days = closes.Keys.Order().ToList();
        return days.Zip(days.Skip(1)).ToDictionary(d => d.Second, d => closes[d.Second] / closes[d.First] - 1);
    }
}
