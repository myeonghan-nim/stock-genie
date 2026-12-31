using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Data;
using StockGenie.Api.Forecasting;
using StockGenie.Api.Stocks;

namespace StockGenie.Tests;

public sealed class StockTests(TestDatabases databases)
{
    private static readonly CancellationToken Cancel = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Markets_and_their_stocks_are_listed()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateSeededAsync());

        var (_, markets) = await app.GetAsync("/markets");
        Assert.Equal(
            ["가람 KRW 10 True", "누리 KRW 10 True", "오로라 USD 10 True"],
            markets.EnumerateArray().Select(m => $"{m.Text("name")} {m.Text("currency")} {m.GetProperty("stock_count")} {m.GetProperty("is_virtual")}"));

        var (_, list) = await app.GetAsync("/stocks?market=가람");
        Assert.Equal(600, list.GetProperty("score").GetProperty("count").GetInt32());
        var names = list.GetProperty("stocks").EnumerateArray().Select(s => s.Text("name")).ToList();
        Assert.Equal(10, names.Count);
        Assert.Equal(names.Order(StringComparer.Ordinal), names);
    }

    [Fact]
    public async Task A_row_matches_the_stored_prices()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateSeededAsync());
        await using var db = app.OpenDb();
        var stock = await db.Stocks.SingleAsync(s => s.Code == "OR01", Cancel);
        var bars = await db.Prices.Where(p => p.StockId == stock.Id).OrderBy(p => p.Date).ToListAsync(Cancel);
        var (latest, previous) = (bars[^1], bars[^2]);
        var predicted = (await db.Predictions.SingleAsync(p => p.StockId == stock.Id && p.BaseDate == latest.Date, Cancel)).PredictedClose;

        var (_, list) = await app.GetAsync("/stocks?market=오로라");
        var row = list.GetProperty("stocks").EnumerateArray().Single(s => s.Text("code") == "OR01");
        var (_, detail) = await app.GetAsync("/stocks/OR01");

        foreach (var body in new[] { row, detail })
        {
            Assert.Equal("2026-12-30", body.Text("date"));
            Assert.Equal(latest.Open, body.Number("open"));
            Assert.Equal(latest.Close, body.Number("close"));
            Assert.Equal(previous.Close, body.Number("previous_close"));
            Assert.Equal(Math.Round((latest.Close - previous.Close) / previous.Close * 100, 2), body.Number("change_rate"));
            Assert.Equal(predicted, body.Number("predicted_close"));
            Assert.Equal(predicted > latest.Close ? "up" : "down", body.Text("direction"));
        }

        var year = bars.Where(b => b.Date > new DateOnly(2025, 12, 30)).ToList();
        var yearAgo = bars.Last(b => b.Date <= new DateOnly(2025, 12, 30));
        Assert.Equal(year.Max(b => b.High), detail.Number("year_high"));
        Assert.Equal(year.Min(b => b.Low), detail.Number("year_low"));
        Assert.Equal(Math.Round((latest.Close - yearAgo.Close) / yearAgo.Close * 100, 2), detail.Number("year_change_rate"));
        Assert.Equal((long)bars.Where(b => b.Date > new DateOnly(2026, 9, 30)).Average(b => (decimal)b.Volume), detail.Number("average_volume"));
        Assert.Equal(2_460_000_000m * latest.Close, detail.Number("market_cap"));
        Assert.Equal(Math.Round(latest.Close / 3.12m, 2), detail.Number("per"));
        Assert.Equal(Math.Round(16m / latest.Close, 2), detail.Number("dividend_yield"));
        Assert.InRange(detail.Number("beta"), 0.5m, 2.5m);
        Assert.Equal(60, detail.GetProperty("score").Number("count"));
        Assert.Equal("USD", detail.Text("currency"));
    }

    [Fact]
    public async Task A_loss_has_no_price_earnings_ratio()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateSeededAsync());

        var (_, detail) = await app.GetAsync("/stocks/GR08");

        Assert.Equal(-1350, detail.Number("eps"));
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("per").ValueKind);
    }

    [Fact]
    public async Task The_chart_sets_each_day_against_the_prediction_of_the_day_before()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateSeededAsync());
        await using var db = app.OpenDb();
        var id = (await db.Stocks.SingleAsync(s => s.Code == "GR01", Cancel)).Id;
        var closes = await db.Prices.Where(p => p.StockId == id).ToDictionaryAsync(p => p.Date, p => p.Close, Cancel);
        var predictions = await db.Predictions.Where(p => p.StockId == id).ToDictionaryAsync(p => p.BaseDate, p => p.PredictedClose, Cancel);

        var (_, chart) = await app.GetAsync("/stocks/GR01/chart");
        var points = chart.EnumerateArray().ToList();

        Assert.Equal(61, points.Count);
        foreach (var point in points.SkipLast(1))
        {
            var day = DateOnly.Parse(point.Text("date"));
            var before = closes.Keys.Where(d => d < day).Max();
            Assert.Equal((closes[day], predictions[before]), (point.Number("actual"), point.Number("predicted")));
        }
        Assert.Equal("2026-12-31", points[^1].Text("date"));
        Assert.Equal(JsonValueKind.Null, points[^1].GetProperty("actual").ValueKind);
        Assert.Equal(predictions[new(2026, 12, 30)], points[^1].Number("predicted"));
    }

    [Fact]
    public async Task Unknown_names_are_not_found_and_a_missing_market_is_invalid()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateSeededAsync());

        (await app.GetAsync("/stocks/NOPE")).IsError(404, "not_found");
        (await app.GetAsync("/stocks/NOPE/chart")).IsError(404, "not_found");
        (await app.GetAsync("/stocks?market=없는시장")).IsError(404, "not_found");
        (await app.GetAsync("/stocks")).IsError(422, "validation");
        (await app.GetAsync("/stocks?market=a%00b")).IsError(422, "validation");
    }

    [Fact]
    public void Beta_compares_a_stock_with_the_average_of_its_market()
    {
        var random = new Random(3);
        var days = Enumerable.Range(0, 80).Select(i => new DateOnly(2026, 1, 1).AddDays(i)).ToList();
        Dictionary<DateOnly, decimal> calm = new() { [days[0]] = 100 }, wild = new() { [days[0]] = 100 };
        foreach (var (before, day) in days.Zip(days.Skip(1)))
        {
            var move = (decimal)(random.NextDouble() - 0.5) / 50;
            calm[day] = calm[before] * (1 + move);
            wild[day] = wild[before] * (1 + 3 * move);
        }

        // The market is the average of the two, so it moves twice as much as the calm stock.
        Assert.Equal(1.5m, Figures.Beta(wild, [calm, wild]));
        Assert.Equal(0.5m, Figures.Beta(calm, [calm, wild]));
        Assert.Null(Figures.Beta(calm, [calm]));
        Assert.Null(Figures.Beta(calm.Take(60).ToDictionary(), [calm, wild]));
    }
    [Fact]
    public void Beta_is_empty_when_too_few_days_are_shared_with_another_stock()
    {
        var days = Enumerable.Range(0, 120).Select(i => new DateOnly(2026, 1, 1).AddDays(i)).ToList();
        var older = days.ToDictionary(day => day, day => 100m + day.DayNumber % 7);
        var newer = days.TakeLast(20).ToDictionary(day => day, day => 100m + day.DayNumber % 5);

        Assert.Null(Figures.Beta(older, [older, newer]));
    }

    [Fact]
    public void Halves_are_rounded_away_from_zero()
    {
        Assert.Equal(0.13m, Figures.Change(800, 801));
        Assert.Equal(-0.13m, Figures.Change(800, 799));
        // 0.0125% off, and one hit in sixteen: 6.25%.
        var days = Enumerable.Range(0, 16).Select(i => new ScoredDay(8000, i == 0 ? 8001 : 7999, 8000 + 1));
        Assert.Equal(6.3m, Score.Of(days)!.DirectionHitRate);
        Assert.Equal(0.013m, Score.Of([new ScoredDay(8001, 8001, 8000)])!.ErrorRate);
    }

    [Fact]
    public async Task A_short_history_shows_every_day_in_the_chart()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateEmptyAsync());
        await using (var db = app.OpenDb())
        {
            var stock = new Stock { Code = "NEW", Name = "새 종목", Market = "시장", Currency = Currency.KRW, IsVirtual = false };
            stock.Prices.AddRange(new[] { 28, 29, 30 }.Select(day => new Price
            {
                Date = new(2026, 12, day),
                Open = day,
                High = day,
                Low = day,
                Close = day,
                Volume = 1,
            }));
            db.Stocks.Add(stock);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var points = (await app.GetAsync("/stocks/NEW/chart")).Body.EnumerateArray().ToList();

        Assert.Equal([28m, 29m, 30m], points.Select(p => p.Number("actual")));
    }

    [Fact]
    public async Task Each_day_tells_whether_the_direction_was_right()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateEmptyAsync());
        await using (var db = app.OpenDb())
        {
            var stock = new Stock { Code = "HIT", Name = "채점", Market = "시장", Currency = Currency.KRW, IsVirtual = false };
            // Up, up, unchanged, down. Predicted: up, down, up, nothing.
            stock.Prices.AddRange(new[] { 100, 110, 120, 120, 90 }.Select((close, i) => new Price
            {
                Date = new(2026, 12, 21 + i),
                Open = close,
                High = close,
                Low = close,
                Close = close,
                Volume = 1,
            }));
            stock.Predictions.AddRange(new[] { 101, 109, 121 }.Select((close, i) => new Prediction
            {
                StockId = 0,
                BaseDate = new(2026, 12, 21 + i),
                PredictedClose = close,
                TrainedUntil = new(2026, 12, 18),
            }));
            db.Stocks.Add(stock);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var points = (await app.GetAsync("/stocks/HIT/chart")).Body.EnumerateArray().ToList();
        var row = (await app.GetAsync("/stocks?market=시장")).Body.GetProperty("stocks")[0];

        Assert.Equal(["null", "true", "false", "null", "null"], points.Select(p => p.GetProperty("hit").GetRawText()));
        Assert.Equal("[true,false,null]", row.GetProperty("recent_hits").GetRawText());
    }
}
