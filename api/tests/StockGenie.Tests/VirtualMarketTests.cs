using StockGenie.Api.Data;
using StockGenie.Api.Market;

namespace StockGenie.Tests;

public sealed class VirtualMarketTests
{
    private static readonly VirtualStock Won = new("T001", "T", Currency.KRW, 50_000, 0.02m, 1.0m, 100_000);
    private static readonly VirtualStock Dollar = Won with { Code = "T002", Currency = Currency.USD, StartPrice = 120 };

    [Theory]
    [InlineData("2026-12-18T15:59:59+09:00", "2026-12-17")]
    [InlineData("2026-12-18T16:00:00+09:00", "2026-12-18")]
    [InlineData("2026-12-20T23:00:00+09:00", "2026-12-18")]
    [InlineData("2026-12-21T09:00:00+09:00", "2026-12-18")]
    [InlineData("2026-12-18T07:00:00+00:00", "2026-12-18")]
    public void The_last_closed_day_changes_at_four_in_korea(string now, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), TradingDays.LastClosed(DateTimeOffset.Parse(now)));

    [Fact]
    public void Trading_days_skip_weekends()
    {
        var days = TradingDays.Between(new(2026, 12, 18), new(2026, 12, 22)).ToList();

        Assert.Equal([new(2026, 12, 18), new(2026, 12, 21), new(2026, 12, 22)], days);
        Assert.Equal(new DateOnly(2026, 12, 21), TradingDays.Next(new(2026, 12, 18)));
    }

    /// <summary>Written down once: a different value means everyone's virtual history changed.</summary>
    [Fact]
    public void A_day_is_the_same_on_every_machine()
    {
        var bar = VirtualMarket.NextBar(Won, new(2026, 12, 18), 50_000);

        Assert.Equal(bar, VirtualMarket.NextBar(Won, new(2026, 12, 18), 50_000));
        Assert.Equal(new Bar(new(2026, 12, 18), 50_086, 51_572, 50_085, 51_342, 107_972), bar);
    }

    [Fact]
    public void Bars_are_well_formed()
    {
        foreach (var stock in new[] { Won, Dollar })
        {
            var digits = stock.Currency == Currency.KRW ? 0 : 2;
            foreach (var bar in History(stock, 500))
            {
                Assert.True(bar.Low > 0 && bar.Low <= Math.Min(bar.Open, bar.Close), $"{bar}");
                Assert.True(bar.High >= Math.Max(bar.Open, bar.Close), $"{bar}");
                Assert.True(bar.Volume > 0, $"{bar}");
                Assert.All([bar.Open, bar.High, bar.Low, bar.Close], price => Assert.Equal(price, Math.Round(price, digits)));
            }
        }
    }

    /// <summary>The market must hold no pattern to learn: that would dress up the forecasts.</summary>
    [Fact]
    public void Yesterday_says_nothing_about_today()
    {
        var pairs = new List<(double Yesterday, double Today)>();
        for (var i = 0; i < 40; i++)
        {
            var closes = History(Won with { Code = $"R{i:000}", Market = $"M{i}" }, 500).Select(b => (double)b.Close).ToList();
            var returns = closes.Zip(closes.Skip(1), (a, b) => b / a - 1).ToList();
            pairs.AddRange(returns.Zip(returns.Skip(1)));
        }
        var mean = pairs.Average(p => p.Today);
        var variance = pairs.Average(p => (p.Today - mean) * (p.Today - mean));
        var correlation = pairs.Average(p => (p.Yesterday - mean) * (p.Today - mean)) / variance;

        // 20,000 days: three standard errors are 0.021 for the correlation and 0.0006 for the mean.
        Assert.InRange(correlation, -0.025, 0.025);
        Assert.InRange(mean, -0.0007, 0.0007);
        Assert.InRange(Math.Sqrt(variance), 0.018, 0.032);
    }

    [Fact]
    public void Stocks_of_one_market_move_together()
    {
        var a = Returns(Won with { Code = "A" });
        var b = Returns(Won with { Code = "B" });
        var other = Returns(Won with { Code = "B", Market = "other" });

        // Expected 0.008² / (0.008² + 0.02²) = 0.138 within one market and 0 across; one standard error is 0.016.
        Assert.InRange(Correlation(a, b), 0.08, 0.20);
        Assert.InRange(Correlation(a, other), -0.06, 0.06);
    }

    private static List<double> Returns(VirtualStock stock)
    {
        var closes = History(stock, 4000).Select(b => (double)b.Close).ToList();
        return closes.Zip(closes.Skip(1), (x, y) => y / x - 1).ToList();
    }

    private static double Correlation(List<double> a, List<double> b)
    {
        double ma = a.Average(), mb = b.Average();
        var covariance = a.Zip(b, (x, y) => (x - ma) * (y - mb)).Sum();
        return covariance / Math.Sqrt(a.Sum(x => (x - ma) * (x - ma)) * b.Sum(y => (y - mb) * (y - mb)));
    }

    private static List<Bar> History(VirtualStock stock, int days)
    {
        var bars = new List<Bar>();
        var close = stock.StartPrice;
        foreach (var day in TradingDays.Between(VirtualMarket.FirstDay, DateOnly.MaxValue).Take(days))
        {
            bars.Add(VirtualMarket.NextBar(stock, day, close));
            close = bars[^1].Close;
        }
        return bars;
    }
}
