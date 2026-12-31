using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Data;

namespace StockGenie.Api.Portfolios;

/// <summary>The latest closes and exchange rates that a set of holdings needs, read once.</summary>
public sealed class PriceBook
{
    private readonly Dictionary<int, IReadOnlyList<DatedValue>> _closes;
    private readonly Dictionary<bool, IReadOnlyList<DatedValue>> _rates;

    private PriceBook(Dictionary<int, IReadOnlyList<DatedValue>> closes, Dictionary<bool, IReadOnlyList<DatedValue>> rates) =>
        (_closes, _rates) = (closes, rates);

    /// <param name="days">How many of the latest prices and rates to read.</param>
    public static async Task<PriceBook> LoadAsync(Db db, IEnumerable<Holding> holdings, int days, CancellationToken cancel)
    {
        var ids = holdings.Select(h => h.StockId).OfType<int>().Distinct().ToList();
        var closes = await db.Stocks.Where(s => ids.Contains(s.Id))
            .Select(s => new
            {
                s.Id,
                Latest = s.Prices.OrderByDescending(p => p.Date).Take(days).Select(p => new DatedValue(p.Date, p.Close)).ToList(),
            })
            .ToDictionaryAsync(s => s.Id, s => OldestFirst(s.Latest), cancel);

        var rates = new Dictionary<bool, IReadOnlyList<DatedValue>>();
        foreach (var isVirtual in new[] { true, false })
        {
            var latest = await db.FxRates.Where(r => r.IsVirtual == isVirtual)
                .OrderByDescending(r => r.Date).Take(days).Select(r => new DatedValue(r.Date, r.UsdKrw)).ToListAsync(cancel);
            if (latest.Count > 0)
                rates[isVirtual] = OldestFirst(latest);
        }
        return new PriceBook(closes, rates);
    }

    /// <summary>False for a dollar holding when no rate is known, and for a listed stock without a price.</summary>
    public bool CanValue(Holding holding) =>
        (CurrencyOf(holding) == Currency.KRW || _rates.ContainsKey(UsesVirtualRate(holding)))
        && (holding.StockId is not { } id || _closes[id].Count > 0);

    public Position PositionOf(Holding holding)
    {
        var currency = CurrencyOf(holding);
        return new Position(
            currency, holding.Category, holding.Quantity, holding.BuyPrice,
            holding.StockId is { } id ? _closes[id] : DatedValue.Always(holding.ManualPrice!.Value),
            currency == Currency.KRW ? DatedValue.Always(1) : _rates[UsesVirtualRate(holding)]);
    }

    public IReadOnlyList<FxRateResponse> RatesUsedFor(IEnumerable<Holding> holdings) =>
    [
        .. holdings.Where(h => CurrencyOf(h) == Currency.USD).Select(UsesVirtualRate).Distinct().Order()
            .Select(isVirtual => new FxRateResponse(isVirtual, _rates[isVirtual][^1].Date, _rates[isVirtual][^1].Value)),
    ];

    private static Currency CurrencyOf(Holding holding) => holding.Stock?.Currency ?? holding.Currency!.Value;

    /// <summary>A listed stock keeps to its own kind of rate; a typed-in one prefers the real rate.</summary>
    private bool UsesVirtualRate(Holding holding) => holding.Stock?.IsVirtual ?? !_rates.ContainsKey(false);

    private static IReadOnlyList<DatedValue> OldestFirst(List<DatedValue> latest)
    {
        latest.Reverse();
        return latest;
    }
}
