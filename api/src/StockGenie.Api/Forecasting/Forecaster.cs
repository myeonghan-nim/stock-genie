using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers;
using StockGenie.Api.Data;
using StockGenie.Api.Market;

namespace StockGenie.Api.Forecasting;

/// <param name="Bars">Oldest first.</param>
public sealed record Series(int StockId, IReadOnlyList<Bar> Bars);

/// <summary>
/// Predicts the next close with one linear model for all given stocks.
/// The model for a week is trained only on days before that week's Monday, so a prediction
/// comes out the same whether it is made that evening or filled in months later.
/// </summary>
public static class Forecaster
{
    /// <summary>Sixty days that can be compared with what happened, and the one still open.</summary>
    public const int PredictedDays = 61;
    public const int MinHistory = 60;

    // A model fed with a broken file must not produce a price that overflows. Korean stocks move 30% a day at most.
    private const float LargestMove = 30;

    private sealed record Target(Series Series, int Index);

    private sealed class Output
    {
        [ColumnName("Score")]
        public float Move { get; set; }
    }

    /// <param name="known">Predictions that already exist and are left alone.</param>
    public static List<Prediction> Predict(
        IReadOnlyList<Series> series, IReadOnlySet<(int StockId, DateOnly BaseDate)> known)
    {
        var weeks = series
            .SelectMany(s => Enumerable.Range(0, s.Bars.Count)
                .Skip(Math.Max(MinHistory - 1, s.Bars.Count - PredictedDays))
                .Where(i => !known.Contains((s.StockId, s.Bars[i].Date)))
                .Select(i => new Target(s, i)))
            .GroupBy(t => TradingDays.MondayOf(t.Series.Bars[t.Index].Date))
            .OrderBy(week => week.Key);

        return [.. weeks.SelectMany(week => PredictWeek(series, week.Key, [.. week]))];
    }

    private static IEnumerable<Prediction> PredictWeek(
        IReadOnlyList<Series> series, DateOnly monday, List<Target> targets)
    {
        var examples = new List<Example>();
        var trainedUntil = DateOnly.MinValue;
        foreach (var bars in series.Select(s => s.Bars))
        {
            // The label is the following day's return, so that day too must lie before Monday.
            for (var i = Features.ReturnDays; i + 1 < bars.Count && bars[i + 1].Date < monday; i++)
            {
                examples.Add(new Example { Input = Features.At(bars, i)!, Label = Features.Return(bars, i + 1) });
                if (bars[i + 1].Date > trainedUntil)
                    trainedUntil = bars[i + 1].Date;
            }
        }
        if (examples.Count == 0)
            yield break;

        var ml = new MLContext(seed: 1);
        var trainer = ml.Regression.Trainers.Sdca(new SdcaRegressionTrainer.Options
        {
            FeatureColumnName = nameof(Example.Input),
            L2Regularization = 0.01f,
            MaximumNumberOfIterations = 20,
            // More than one thread would make the result depend on timing.
            NumberOfThreads = 1,
        });
        var model = ml.Transforms.NormalizeMeanVariance(nameof(Example.Input), fixZero: false)
            .Append(trainer)
            .Fit(ml.Data.LoadFromEnumerable(examples));
        using var engine = ml.Model.CreatePredictionEngine<Example, Output>(model);

        foreach (var (stock, index) in targets)
        {
            var move = engine.Predict(new Example { Input = Features.At(stock.Bars, index)! }).Move;
            move = float.IsFinite(move) ? Math.Clamp(move, -LargestMove, LargestMove) : 0;
            yield return new Prediction
            {
                StockId = stock.StockId,
                BaseDate = stock.Bars[index].Date,
                PredictedClose = Math.Round(stock.Bars[index].Close * (decimal)MathF.Exp(move / 100), 4),
                TrainedUntil = trainedUntil,
            };
        }
    }
}
