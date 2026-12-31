namespace StockGenie.Api.Forecasting;

public sealed record ScoredDay(decimal BaseClose, decimal Predicted, decimal Actual)
{
    /// <summary>Whether the direction was right; null when the price did not move.</summary>
    public bool? Hit =>
        Actual == BaseClose ? null : Math.Sign(Predicted - BaseClose) == Math.Sign(Actual - BaseClose);
}

/// <summary>All rates are percentages.</summary>
/// <param name="NaiveErrorRate">The error of simply saying "tomorrow closes where today closed".</param>
/// <param name="DirectionHitRate">Null when no day moved.</param>
public sealed record Score(int Count, decimal ErrorRate, decimal NaiveErrorRate, decimal? DirectionHitRate)
{
    /// <returns>Null when there is nothing to score yet.</returns>
    public static Score? Of(IEnumerable<ScoredDay> days)
    {
        var all = days.ToList();
        if (all.Count == 0)
            return null;

        var hits = all.Select(d => d.Hit).OfType<bool>().ToList();
        return new Score(
            all.Count,
            Math.Round(100 * all.Average(d => Math.Abs(d.Predicted - d.Actual) / d.Actual), 3, MidpointRounding.AwayFromZero),
            Math.Round(100 * all.Average(d => Math.Abs(d.BaseClose - d.Actual) / d.Actual), 3, MidpointRounding.AwayFromZero),
            hits.Count == 0 ? null : Math.Round(100m * hits.Count(hit => hit) / hits.Count, 1, MidpointRounding.AwayFromZero));
    }
}
