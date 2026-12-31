using System.Text.Json.Serialization;

namespace StockGenie.Api.Data;

public enum Currency
{
    [JsonStringEnumMemberName("KRW")] KRW,
    [JsonStringEnumMemberName("USD")] USD,
}

public enum HoldingCategory { Stock, Derivative }

public sealed class User
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public required string PasswordHash { get; set; }
    public required DateTimeOffset CreatedAt { get; set; }
}

public sealed class Stock
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string Market { get; set; }
    public required Currency Currency { get; set; }
    public required bool IsVirtual { get; set; }
    public decimal? SharesOutstanding { get; set; }
    public decimal? Eps { get; set; }
    public decimal? Dividend { get; set; }
    public decimal? Revenue { get; set; }
    public List<Price> Prices { get; } = [];
    public List<Prediction> Predictions { get; } = [];
}

public sealed class Price
{
    public int StockId { get; set; }
    public required DateOnly Date { get; set; }
    public required decimal Open { get; set; }
    public required decimal High { get; set; }
    public required decimal Low { get; set; }
    public required decimal Close { get; set; }
    public required long Volume { get; set; }
}

/// <summary>Virtual and real rates are separate series, so one never converts the other's prices.</summary>
public sealed class FxRate
{
    public required bool IsVirtual { get; set; }
    public required DateOnly Date { get; set; }
    public required decimal UsdKrw { get; set; }
}

/// <summary>The close expected on the trading day after <see cref="BaseDate"/>, known on <see cref="BaseDate"/>.</summary>
public sealed class Prediction
{
    public required int StockId { get; set; }
    public required DateOnly BaseDate { get; set; }
    public required decimal PredictedClose { get; set; }
    public required DateOnly TrainedUntil { get; set; }
}

public sealed class NewsArticle
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public required string Summary { get; set; }
    public required DateOnly PublishedOn { get; set; }
    public int? StockId { get; set; }
    public Stock? Stock { get; set; }
}

public sealed class Portfolio
{
    public int Id { get; set; }
    public required int UserId { get; set; }
    public required string Name { get; set; }
    public required DateTimeOffset CreatedAt { get; set; }
    public List<PortfolioTag> Tags { get; } = [];
    public List<Holding> Holdings { get; } = [];
}

public sealed class PortfolioTag
{
    public int PortfolioId { get; set; }
    public required string Name { get; set; }
}

/// <summary>
/// Either a listed stock (<see cref="StockId"/> set, the typed-in columns empty)
/// or one typed in by hand (<see cref="StockId"/> empty, the typed-in columns set).
/// </summary>
public sealed class Holding
{
    public int Id { get; set; }
    public int PortfolioId { get; set; }
    public Portfolio? Portfolio { get; set; }
    public int? StockId { get; set; }
    public Stock? Stock { get; set; }
    public string? Name { get; set; }
    public string? Code { get; set; }
    public Currency? Currency { get; set; }
    public decimal? ManualPrice { get; set; }
    public required HoldingCategory Category { get; set; }
    public required long Quantity { get; set; }
    public required decimal BuyPrice { get; set; }
}
