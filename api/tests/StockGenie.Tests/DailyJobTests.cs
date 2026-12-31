using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Data;
using StockGenie.Api.Jobs;
using StockGenie.Api.Market;

namespace StockGenie.Tests;

public sealed class DailyJobTests(TestDatabases databases)
{
    private static readonly DateOnly LastDay = new(2026, 12, 30);

    [Fact]
    public async Task Seeding_fills_every_stock_from_the_first_day()
    {
        await using var db = TestDatabases.Open(await databases.CreateSeededAsync());
        var days = TradingDays.Between(VirtualMarket.FirstDay, LastDay).Count();

        Assert.Equal(30, await db.Stocks.CountAsync(TestContext.Current.CancellationToken));
        var stocks = await db.Stocks.Select(s => new
        {
            Prices = s.Prices.Count,
            Predictions = s.Predictions.Count,
            First = s.Prices.Min(p => p.Date),
            LastBase = s.Predictions.Max(p => p.BaseDate),
        }).ToListAsync(TestContext.Current.CancellationToken);
        Assert.All(stocks, s => Assert.Equal((days, 61, VirtualMarket.FirstDay, LastDay), (s.Prices, s.Predictions, s.First, s.LastBase)));
        Assert.Equal(days, await db.FxRates.CountAsync(r => r.IsVirtual, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Running_again_adds_nothing_even_at_the_same_time()
    {
        var connection = await databases.CreateSeededAsync();
        var before = await SnapshotAsync(connection);

        await TestDatabases.SeedAsync(connection);
        await Task.WhenAll(TestDatabases.RunJobAsync(connection, TestApp.Now), TestDatabases.RunJobAsync(connection, TestApp.Now));

        Assert.Equal(before, await SnapshotAsync(connection));
    }

    [Fact]
    public async Task Two_first_runs_at_the_same_time_do_not_collide()
    {
        var connection = await databases.CreateEmptyAsync();
        await TestDatabases.SeedAsync(connection);
        var early = new DateTimeOffset(2025, 1, 10, 17, 0, 0, TimeSpan.FromHours(9));

        await Task.WhenAll(TestDatabases.RunJobAsync(connection, early), TestDatabases.RunJobAsync(connection, early));

        await using var db = TestDatabases.Open(connection);
        Assert.Equal(30 * 7, await db.Prices.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Catching_up_gives_the_same_rows_as_running_every_day()
    {
        var (daily, late) = (await databases.CreateSeededAsync(), await databases.CreateSeededAsync());

        for (var day = 1; day <= 8; day++)
            await TestDatabases.RunJobAsync(daily, TestApp.Now.AddDays(day));
        await TestDatabases.RunJobAsync(late, TestApp.Now.AddDays(8));

        var rows = await SnapshotAsync(late);
        Assert.Contains(rows, row => row.StartsWith("prediction 1 2027-01-07", StringComparison.Ordinal));
        Assert.Equal(await SnapshotAsync(daily), rows);
    }

    [Theory]
    [InlineData("2026-12-30T16:09:00+09:00", 1)]
    [InlineData("2026-12-30T16:10:00+09:00", 24 * 60)]
    [InlineData("2026-12-30T15:10:00+00:00", 16 * 60)]
    public void The_next_run_is_at_ten_past_four_in_korea(string now, int minutes) =>
        Assert.Equal(TimeSpan.FromMinutes(minutes), DailyWorker.DelayUntilNextRun(DateTimeOffset.Parse(now)));

    private static async Task<List<string>> SnapshotAsync(string connection)
    {
        await using var db = TestDatabases.Open(connection);
        var cancel = TestContext.Current.CancellationToken;
        List<Price> prices = await db.Prices.OrderBy(p => p.StockId).ThenBy(p => p.Date).ToListAsync(cancel);
        List<Prediction> predictions = await db.Predictions.OrderBy(p => p.StockId).ThenBy(p => p.BaseDate).ToListAsync(cancel);
        List<FxRate> rates = await db.FxRates.OrderBy(r => r.Date).ToListAsync(cancel);
        return
        [
            .. prices.Select(p => $"price {p.StockId} {p.Date:yyyy-MM-dd} {p.Open} {p.High} {p.Low} {p.Close} {p.Volume}"),
            .. predictions.Select(p => $"prediction {p.StockId} {p.BaseDate:yyyy-MM-dd} {p.PredictedClose} {p.TrainedUntil:yyyy-MM-dd}"),
            .. rates.Select(r => $"rate {r.Date:yyyy-MM-dd} {r.UsdKrw}"),
        ];
    }
}
