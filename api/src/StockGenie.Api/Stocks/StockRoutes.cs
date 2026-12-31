using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Data;
using StockGenie.Api.Forecasting;
using StockGenie.Api.Http;
using StockGenie.Api.Market;

namespace StockGenie.Api.Stocks;

public static class StockRoutes
{
    private const int ScoredDays = 60;
    private const int RecentHits = 10;

    public static void MapStocks(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/markets", ListMarketsAsync);
        routes.MapGet("/stocks", ListStocksAsync);
        routes.MapGet("/stocks/{code}", GetStockAsync);
        routes.MapGet("/stocks/{code}/chart", GetChartAsync);
    }

    private static async Task<List<MarketResponse>> ListMarketsAsync(Db db, CancellationToken cancel)
    {
        var markets = await db.Stocks.GroupBy(s => new { s.Market, s.Currency, s.IsVirtual })
            .Select(g => new { g.Key, Count = g.Count(), First = g.Min(s => s.Code) })
            .ToListAsync(cancel);
        return
        [
            .. markets.OrderByDescending(m => m.Key.IsVirtual).ThenBy(m => m.First, StringComparer.Ordinal)
                .Select(m => new MarketResponse(m.Key.Market, m.Key.Currency, m.Count, m.Key.IsVirtual)),
        ];
    }

    private static async Task<StockListResponse> ListStocksAsync(Db db, CancellationToken cancel, string? market = null)
    {
        var name = Input.Text(market, "시장 이름", 50);
        var stocks = await LoadAsync(db.Stocks.Where(s => s.Market == name), ScoredDays + 1, cancel);
        if (stocks.Count == 0)
            throw ApiException.NotFound();

        var first = stocks[0].Stock;
        return new StockListResponse(
            first.Market, first.Currency, first.IsVirtual,
            ScoreResponse.From(Score.Of(stocks.SelectMany(s => s.ScoredDays()))),
            [.. stocks.Select(s => s.ToRow()).OrderBy(r => r.Name, StringComparer.Ordinal)]);
    }

    private static async Task<StockDetail> GetStockAsync(string code, Db db, CancellationToken cancel)
    {
        var stock = await FindAsync(db, code, int.MaxValue, cancel);
        var (info, bars, row) = (stock.Stock, stock.Bars, stock.ToRow());
        var latest = bars[^1];
        var year = Figures.Since(bars, latest.Date.AddYears(-1)).ToList();

        // A year and a bit: the return of the first day in the window needs the close before it.
        var from = latest.Date.AddYears(-1);
        var market = await db.Prices
            .Where(p => p.Date >= from && db.Stocks.Any(s => s.Id == p.StockId && s.Market == info.Market))
            .Select(p => new { p.StockId, p.Date, p.Close })
            .ToListAsync(cancel);
        var closes = market.GroupBy(p => p.StockId)
            .ToDictionary(g => g.Key, IReadOnlyDictionary<DateOnly, decimal> (g) => g.ToDictionary(p => p.Date, p => p.Close));

        return new StockDetail(
            row.Code, row.Name, row.Date, row.Open, row.Close,
            row.PreviousClose, row.ChangeRate, row.PredictedClose, row.Direction,
            info.Market, info.Currency, info.IsVirtual, ScoreResponse.From(Score.Of(stock.ScoredDays())),
            latest.High, latest.Low, latest.Volume,
            (long)Figures.Since(bars, latest.Date.AddMonths(-3)).Average(b => (decimal)b.Volume),
            year.Max(b => b.High), year.Min(b => b.Low), Figures.YearChange(bars),
            Figures.Beta(closes[info.Id], [.. closes.Values]),
            info.SharesOutstanding, info.SharesOutstanding * latest.Close,
            info.Eps,
            // A loss has no meaningful price-earnings ratio.
            info.Eps > 0 ? Math.Round(latest.Close / info.Eps.Value, 2, MidpointRounding.AwayFromZero) : null,
            info.Dividend is { } dividend ? Math.Round(100 * dividend / latest.Close, 2, MidpointRounding.AwayFromZero) : null,
            info.Revenue);
    }

    private static async Task<List<ChartPoint>> GetChartAsync(string code, Db db, CancellationToken cancel)
    {
        var stock = await FindAsync(db, code, ScoredDays + 1, cancel);
        var points = stock.Bars
            .Select((bar, i) => i > 0 && stock.ScoredDay(stock.Bars[i - 1], bar) is { } day
                ? new ChartPoint(bar.Date, bar.Close, day.Predicted, day.Hit)
                : new ChartPoint(bar.Date, bar.Close, null, null))
            .TakeLast(ScoredDays)
            .ToList();
        var last = stock.Bars[^1].Date;
        if (stock.PredictionFrom(last) is { } open)
            points.Add(new ChartPoint(TradingDays.Next(last), null, open, null));
        return points;
    }

    private static async Task<StockHistory> FindAsync(Db db, string code, int days, CancellationToken cancel)
    {
        var found = await LoadAsync(db.Stocks.Where(s => s.Code == code), days, cancel);
        return found.SingleOrDefault() ?? throw ApiException.NotFound();
    }

    /// <summary>Stocks without a single price are left out: there is nothing to show for them yet.</summary>
    private static async Task<List<StockHistory>> LoadAsync(IQueryable<Stock> stocks, int days, CancellationToken cancel)
    {
        var rows = await stocks.AsNoTracking()
            .Select(s => new
            {
                Stock = s,
                Bars = s.Prices.OrderByDescending(p => p.Date).Take(days)
                    .Select(p => new Bar(p.Date, p.Open, p.High, p.Low, p.Close, p.Volume)).ToList(),
                Predictions = s.Predictions.OrderByDescending(p => p.BaseDate).Take(ScoredDays + 1).ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(cancel);
        return
        [
            .. rows.Where(r => r.Bars.Count > 0).Select(r => new StockHistory(
                r.Stock,
                [.. r.Bars.OrderBy(b => b.Date)],
                r.Predictions.ToDictionary(p => p.BaseDate, p => p.PredictedClose))),
        ];
    }

    /// <param name="Bars">Oldest first, at least one.</param>
    private sealed record StockHistory(Stock Stock, IReadOnlyList<Bar> Bars, IReadOnlyDictionary<DateOnly, decimal> Predictions)
    {
        public decimal? PredictionFrom(DateOnly baseDate) =>
            Predictions.TryGetValue(baseDate, out var close) ? close : null;

        /// <returns>Null when nothing was predicted from <paramref name="before"/>.</returns>
        public ScoredDay? ScoredDay(Bar before, Bar bar) =>
            PredictionFrom(before.Date) is { } predicted ? new ScoredDay(before.Close, predicted, bar.Close) : null;

        public IEnumerable<ScoredDay> ScoredDays() => Bars.Zip(Bars.Skip(1), ScoredDay).OfType<ScoredDay>();

        public StockRow ToRow()
        {
            var latest = Bars[^1];
            var previous = Bars.Count > 1 ? Bars[^2].Close : (decimal?)null;
            var predicted = PredictionFrom(latest.Date);
            return new StockRow(
                Stock.Code, Stock.Name, latest.Date, latest.Open, latest.Close,
                previous, previous is { } from ? Figures.Change(from, latest.Close) : null,
                predicted, predicted is { } to ? DirectionOf(latest.Close, to) : null,
                [.. ScoredDays().Select(day => day.Hit).TakeLast(RecentHits)]);
        }

        private static Direction DirectionOf(decimal from, decimal to) =>
            to > from ? Direction.Up : to < from ? Direction.Down : Direction.Flat;
    }
}
