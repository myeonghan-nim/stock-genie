using StockGenie.Api.Data;

namespace StockGenie.Api.Portfolios;

public sealed record PortfolioRequest(string Name);

/// <summary>
/// Either a listed stock (<paramref name="StockCode"/>) or one typed in by hand (everything after it).
/// </summary>
public sealed record HoldingRequest(
    long Quantity, decimal BuyPrice,
    string? StockCode = null,
    string? Name = null, string? Code = null, Currency? Currency = null,
    HoldingCategory? Category = null, decimal? ManualPrice = null);

public sealed record PortfolioSummary(
    int Id, string Name, DateTimeOffset CreatedAt, IReadOnlyList<string> Tags, decimal? ProfitRate);

/// <param name="FxRates">The rates used for the dollar holdings.</param>
/// <param name="Trend">What today's holdings were worth on earlier days, not what was really held then.</param>
public sealed record PortfolioDetail(
    int Id, string Name, DateTimeOffset CreatedAt, IReadOnlyList<string> Tags, decimal? ProfitRate,
    bool HasVirtual, IReadOnlyList<HoldingResponse> Holdings, Totals Totals,
    CurrencySplit? ByCurrency, CategorySplit? ByCategory,
    IReadOnlyList<FxRateResponse> FxRates, IReadOnlyList<TrendPoint> Trend);

public sealed record HoldingResponse(
    int Id, string? StockCode, string Name, string Code, Currency Currency, HoldingCategory Category,
    long Quantity, decimal BuyPrice, decimal CurrentPrice, DateOnly? PriceDate, bool IsVirtual,
    decimal BuyAmount, decimal ValueAmount, decimal BuyKrw, decimal ValueKrw, decimal ProfitKrw, decimal ProfitRate);

public sealed record Totals(decimal BuyKrw, decimal ValueKrw, decimal ProfitKrw, decimal? ProfitRate);

public sealed record CurrencySplit(decimal Krw, decimal Usd);

public sealed record CategorySplit(decimal Stock, decimal Derivative);

public sealed record FxRateResponse(bool IsVirtual, DateOnly Date, decimal UsdKrw);

public sealed record TrendPoint(DateOnly Date, decimal ValueKrw);
