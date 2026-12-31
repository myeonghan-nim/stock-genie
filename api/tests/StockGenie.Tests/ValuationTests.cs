using StockGenie.Api.Data;
using StockGenie.Api.Portfolios;

namespace StockGenie.Tests;

public sealed class ValuationTests
{
    private static readonly DateOnly Wednesday = new(2026, 12, 30);

    [Fact]
    public void Two_shares_always_add_up_to_100()
    {
        for (var quantity = 1; quantity <= 200; quantity++)
        {
            var (first, second) = Valuation.Split([Won(quantity, 1), Won(200, 1, HoldingCategory.Derivative)], p => p.Category == HoldingCategory.Stock)!.Value;
            Assert.Equal(100, first + second);
            Assert.Equal((double)quantity / (quantity + 200) * 100, (double)first, 0.0501);
        }
    }

    [Fact]
    public void A_holding_worth_less_than_a_won_still_has_a_rate_and_shares()
    {
        var tiny = new Position(Currency.KRW, HoldingCategory.Stock, 1, 0.0001m, DatedValue.Always(0.0002m), DatedValue.Always(1));

        Assert.Equal(new Totals(0, 0, 0, 100), Valuation.Total([tiny]));
        Assert.Equal((100, 0), Valuation.Split([tiny], _ => true));
    }

    [Fact]
    public void The_largest_amounts_fit()
    {
        var largest = new Position(
            Currency.USD, HoldingCategory.Stock, 1_000_000_000, 0.0001m,
            DatedValue.Always(1_000_000_000), DatedValue.Always(100_000));

        Assert.Equal(100_000_000_000_000_000_000_000m, Valuation.Total([.. Enumerable.Repeat(largest, 1000)]).ValueKrw / 1000);
    }

    [Fact]
    public void The_trend_carries_values_over_gaps_and_starts_where_every_holding_has_one()
    {
        var gappy = new Position(
            Currency.USD, HoldingCategory.Stock, 1, 1,
            [new(new(2026, 12, 22), 10), new(new(2026, 12, 28), 20)],
            [new(new(2026, 12, 1), 1000), new(new(2026, 12, 29), 2000)]);

        var trend = Valuation.Trend([gappy, Won(5, 1)], Wednesday);

        Assert.Equal(
            [(22, 10_005), (23, 10_005), (24, 10_005), (25, 10_005), (28, 20_005), (29, 40_005), (30, 40_005)],
            trend.Select(p => (p.Date.Day, (int)p.ValueKrw)));
    }

    [Fact]
    public void The_trend_covers_sixty_weekdays_and_ends_at_the_total()
    {
        foreach (var lastDay in Enumerable.Range(0, 5).Select(i => new DateOnly(2026, 12, 21).AddDays(i)))
        {
            var newer = new Position(
                Currency.KRW, HoldingCategory.Stock, 1, 1, [new(new(2026, 1, 1), 10), new(lastDay, 30)], DatedValue.Always(1));

            var trend = Valuation.Trend([newer], new DateOnly(2026, 12, 18));

            Assert.Equal((60, lastDay, 30m), (trend.Count, trend[^1].Date, trend[^1].ValueKrw));
        }
        Assert.Empty(Valuation.Trend([], Wednesday));
    }

    private static Position Won(long quantity, decimal price, HoldingCategory category = HoldingCategory.Stock) =>
        new(Currency.KRW, category, quantity, price, DatedValue.Always(price), DatedValue.Always(1));
}
