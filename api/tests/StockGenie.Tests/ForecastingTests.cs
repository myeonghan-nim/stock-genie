using StockGenie.Api.Data;
using StockGenie.Api.Forecasting;
using StockGenie.Api.Market;

namespace StockGenie.Tests;

public sealed class ForecastingTests
{
    private static readonly HashSet<(int, DateOnly)> Nothing = [];

    [Fact]
    public void Later_prices_never_change_an_earlier_prediction()
    {
        var series = Virtual(3, 200);
        var cut = series[0].Bars[^15].Date;
        var changed = series.Select(s => s with
        {
            Bars = [.. s.Bars.Select(b => b.Date <= cut ? b : b with { Open = b.Open * 3, High = b.High * 5, Low = b.Low * 2, Close = b.Close * 3, Volume = 7 })],
        }).ToList();

        var before = UpTo(cut, Forecaster.Predict(series, Nothing));
        var after = UpTo(cut, Forecaster.Predict(changed, Nothing));

        Assert.Equal(3 * 47, before.Count);
        Assert.Equal(before, after);
    }

    [Fact]
    public void Training_stops_before_the_week_of_the_base_date()
    {
        Assert.All(Forecaster.Predict(Virtual(2, 200), Nothing), p =>
        {
            Assert.True(p.TrainedUntil < TradingDays.MondayOf(p.BaseDate));
            Assert.True(p.TrainedUntil >= TradingDays.MondayOf(p.BaseDate).AddDays(-3));
        });
    }

    [Fact]
    public void A_planted_pattern_is_learned()
    {
        var random = new Random(1);
        var series = Enumerable.Range(1, 5).Select(id =>
        {
            double close = 100, move = 0;
            return new Series(id, [.. TradingDays.Between(VirtualMarket.FirstDay, DateOnly.MaxValue).Take(400).Select(day =>
            {
                move = -0.7 * move + 0.02 * (random.NextDouble() - 0.5);
                close *= Math.Exp(move);
                var price = Math.Round((decimal)close, 4);
                return new Bar(day, price, price * 1.001m, price * 0.999m, price, 1000);
            })]);
        }).ToList();

        var score = ScoreOf(series, Forecaster.Predict(series, Nothing));

        Assert.Equal(5 * 60, score.Count);
        Assert.True(score.ErrorRate < 0.85m * score.NaiveErrorRate, $"{score}");
        Assert.True(score.DirectionHitRate > 65, $"{score}");
    }

    [Fact]
    public void The_same_input_gives_the_same_predictions_and_known_ones_are_skipped()
    {
        var series = Virtual(2, 150);
        var all = Forecaster.Predict(series, Nothing);
        var known = all.Take(100).Select(p => (p.StockId, p.BaseDate)).ToHashSet();

        var rest = Forecaster.Predict(series, known);

        Assert.Equal(2 * 61, all.Count);
        Assert.Equal(all.Skip(100).Select(Values).ToHashSet(), rest.Select(Values).ToHashSet());
        Assert.Empty(Forecaster.Predict(series, all.Select(p => (p.StockId, p.BaseDate)).ToHashSet()));
    }

    [Fact]
    public void Fewer_than_sixty_days_give_no_prediction()
    {
        var series = Virtual(2, 200);
        var shortened = new List<Series> { series[0], series[1] with { Bars = [.. series[1].Bars.TakeLast(59)] } };

        Assert.DoesNotContain(Forecaster.Predict(shortened, Nothing), p => p.StockId == 2);

        shortened[1] = series[1] with { Bars = [.. series[1].Bars.TakeLast(62)] };
        Assert.Equal(3, Forecaster.Predict(shortened, Nothing).Count(p => p.StockId == 2));
    }

    [Fact]
    public void A_stock_that_never_moves_does_not_break_training()
    {
        var bars = Virtual(1, 200)[0].Bars.Select(b => new Bar(b.Date, 100, 100, 100, 100, 0)).ToList();

        Assert.All(Forecaster.Predict([new Series(1, bars)], Nothing), p => Assert.Equal(100, p.PredictedClose, 2));
    }

    [Fact]
    public void The_score_matches_a_hand_calculation()
    {
        var score = Score.Of(
        [
            new(BaseClose: 100, Predicted: 110, Actual: 125), // off 12%, naive 20%, up as predicted
            new(BaseClose: 100, Predicted: 105, Actual: 80), // off 31.25%, naive 25%, wrong direction
            new(BaseClose: 100, Predicted: 101, Actual: 100), // off 1%, naive 0%, unchanged: no direction
        ]);

        Assert.Equal(new Score(3, 14.75m, 15m, 50m), score);
        Assert.Null(Score.Of([]));
        Assert.Null(Score.Of([new(100, 101, 100)])!.DirectionHitRate);
    }

    private static Score ScoreOf(List<Series> series, List<Prediction> predictions) =>
        Score.Of(series.SelectMany(s =>
        {
            var byBase = predictions.Where(p => p.StockId == s.StockId).ToDictionary(p => p.BaseDate);
            return s.Bars.Zip(s.Bars.Skip(1)).Where(pair => byBase.ContainsKey(pair.First.Date))
                .Select(pair => new ScoredDay(pair.First.Close, byBase[pair.First.Date].PredictedClose, pair.Second.Close));
        }))!;

    private static List<(int, DateOnly, decimal, DateOnly)> UpTo(DateOnly day, List<Prediction> predictions) =>
        [.. predictions.Where(p => p.BaseDate <= day).Select(Values).Order()];

    private static (int, DateOnly, decimal, DateOnly) Values(Prediction p) =>
        (p.StockId, p.BaseDate, p.PredictedClose, p.TrainedUntil);

    private static List<Series> Virtual(int stocks, int days) =>
    [
        .. Enumerable.Range(1, stocks).Select(id =>
        {
            var stock = new VirtualStock($"F{id}", "M", Currency.KRW, 50_000, 0.02m, 1, 100_000);
            var close = stock.StartPrice;
            return new Series(id, [.. TradingDays.Between(VirtualMarket.FirstDay, DateOnly.MaxValue).Take(days).Select(day =>
            {
                var bar = VirtualMarket.NextBar(stock, day, close);
                close = bar.Close;
                return bar;
            })]);
        }),
    ];
}
