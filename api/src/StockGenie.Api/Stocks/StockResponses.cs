using StockGenie.Api.Data;
using StockGenie.Api.Forecasting;

namespace StockGenie.Api.Stocks;

public enum Direction { Up, Down, Flat }

public sealed record MarketResponse(string Name, Currency Currency, int StockCount, bool IsVirtual);

public sealed record ScoreResponse(int Count, decimal ErrorRate, decimal NaiveErrorRate, decimal? DirectionHitRate)
{
    public static ScoreResponse? From(Score? score) =>
        score is null ? null : new(score.Count, score.ErrorRate, score.NaiveErrorRate, score.DirectionHitRate);
}

public sealed record StockListResponse(
    string Market, Currency Currency, bool IsVirtual, ScoreResponse? Score, IReadOnlyList<StockRow> Stocks);

/// <param name="RecentHits">Whether the last ten predicted directions were right, oldest first; null when the price did not move.</param>
public sealed record StockRow(
    string Code, string Name, DateOnly Date, decimal Open, decimal Close,
    decimal? PreviousClose, decimal? ChangeRate, decimal? PredictedClose, Direction? Direction,
    IReadOnlyList<bool?> RecentHits);

/// <param name="AverageVolume">Per day, over the last three months.</param>
public sealed record StockDetail(
    string Code, string Name, DateOnly Date, decimal Open, decimal Close,
    decimal? PreviousClose, decimal? ChangeRate, decimal? PredictedClose, Direction? Direction,
    string Market, Currency Currency, bool IsVirtual, ScoreResponse? Score,
    decimal High, decimal Low, long Volume, long AverageVolume,
    decimal YearHigh, decimal YearLow, decimal? YearChangeRate, decimal? Beta,
    decimal? SharesOutstanding, decimal? MarketCap, decimal? Eps, decimal? Per, decimal? DividendYield, decimal? Revenue);

/// <param name="Predicted">What was predicted for this day on the trading day before it.</param>
/// <param name="Hit">Whether the direction was right; null without a prediction or when the price did not move.</param>
public sealed record ChartPoint(DateOnly Date, decimal? Actual, decimal? Predicted, bool? Hit);
