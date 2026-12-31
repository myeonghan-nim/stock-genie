using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Data;
using StockGenie.Api.Forecasting;
using StockGenie.Api.Market;

namespace StockGenie.Api.Jobs;

/// <summary>
/// Fills in every trading day that is missing, however long the server was off.
/// One run is one transaction, so a run that fails leaves nothing behind.
/// </summary>
public sealed class DailyJob(Db db, SeedData seed, TimeProvider time, ILogger<DailyJob> logger)
{
    public async Task RunAsync(CancellationToken cancel = default)
    {
        await using var transaction = await JobLock.BeginAsync(db, cancel);
        var until = TradingDays.LastClosed(time.GetUtcNow());
        var prices = await FillPricesAsync(until, cancel);
        await FillRatesAsync(until, cancel);
        var predictions = await PredictAsync(areVirtual: true, cancel) + await PredictAsync(areVirtual: false, cancel);
        await transaction.CommitAsync(cancel);
        logger.LogInformation("Filled up to {Day:yyyy-MM-dd}: {Prices} prices, {Predictions} predictions", until, prices, predictions);
    }

    /// <summary>Adds the missing predictions. Virtual and imported stocks never train together.</summary>
    /// <remarks>Runs inside the caller's transaction.</remarks>
    public async Task<int> PredictAsync(bool areVirtual, CancellationToken cancel)
    {
        var bars = await db.Prices
            .Where(p => db.Stocks.Any(s => s.Id == p.StockId && s.IsVirtual == areVirtual))
            .OrderBy(p => p.StockId).ThenBy(p => p.Date)
            .Select(p => new { p.StockId, Bar = new Bar(p.Date, p.Open, p.High, p.Low, p.Close, p.Volume) })
            .ToListAsync(cancel);
        var series = bars.GroupBy(b => b.StockId, b => b.Bar).Select(g => new Series(g.Key, [.. g])).ToList();
        var known = await db.Predictions.Select(p => new ValueTuple<int, DateOnly>(p.StockId, p.BaseDate)).ToHashSetAsync(cancel);

        var predictions = Forecaster.Predict(series, known);
        db.Predictions.AddRange(predictions);
        await db.SaveChangesAsync(cancel);
        db.ChangeTracker.Clear();
        return predictions.Count;
    }

    private async Task<int> FillPricesAsync(DateOnly until, CancellationToken cancel)
    {
        var virtualStocks = seed.Stocks.ToDictionary(s => s.Code, s => s.ToVirtualStock());
        var last = await db.Stocks.Where(s => s.IsVirtual)
            .Select(s => new { s.Id, s.Code, Price = s.Prices.OrderByDescending(p => p.Date).FirstOrDefault() })
            .AsNoTracking()
            .ToListAsync(cancel);

        var added = new List<Price>();
        foreach (var stock in last)
        {
            // A stock taken out of the seed file keeps its history but gets no new days.
            if (!virtualStocks.TryGetValue(stock.Code, out var virtualStock))
                continue;
            var close = stock.Price?.Close ?? virtualStock.StartPrice;
            var from = stock.Price?.Date.AddDays(1) ?? VirtualMarket.FirstDay;
            foreach (var day in TradingDays.Between(from, until))
            {
                var bar = VirtualMarket.NextBar(virtualStock, day, close);
                close = bar.Close;
                added.Add(new Price
                {
                    StockId = stock.Id,
                    Date = day,
                    Open = bar.Open,
                    High = bar.High,
                    Low = bar.Low,
                    Close = bar.Close,
                    Volume = bar.Volume,
                });
            }
        }
        db.Prices.AddRange(added);
        await db.SaveChangesAsync(cancel);
        db.ChangeTracker.Clear();
        return added.Count;
    }

    private async Task FillRatesAsync(DateOnly until, CancellationToken cancel)
    {
        var last = await db.FxRates.Where(r => r.IsVirtual).OrderByDescending(r => r.Date).FirstOrDefaultAsync(cancel);
        var rate = last?.UsdKrw ?? VirtualMarket.StartRate;
        foreach (var day in TradingDays.Between(last?.Date.AddDays(1) ?? VirtualMarket.FirstDay, until))
        {
            rate = VirtualMarket.NextRate(day, rate);
            db.FxRates.Add(new FxRate { IsVirtual = true, Date = day, UsdKrw = rate });
        }
        await db.SaveChangesAsync(cancel);
    }
}
