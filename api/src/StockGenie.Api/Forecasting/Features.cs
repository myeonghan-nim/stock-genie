using Microsoft.ML.Data;
using StockGenie.Api.Market;

namespace StockGenie.Api.Forecasting;

/// <summary>What the model sees on a base date, and the next day's return it should learn (both in percent).</summary>
public sealed class Example
{
    public const int Size = Features.ReturnDays + 2 * Features.ShapeDays;

    [VectorType(Size)]
    public required float[] Input { get; init; }

    public float Label { get; init; }
}

public static class Features
{
    public const int ReturnDays = 20;
    public const int ShapeDays = 5;

    /// <summary>Uses the bars up to and including <paramref name="index"/>, never a later one.</summary>
    /// <returns>Null while there is not enough history before <paramref name="index"/>.</returns>
    public static float[]? At(IReadOnlyList<Bar> bars, int index)
    {
        if (index < ReturnDays)
            return null;

        var input = new float[Example.Size];
        for (var i = 0; i < ReturnDays; i++)
            input[i] = Return(bars, index - i);
        for (var i = 0; i < ShapeDays; i++)
        {
            var (bar, previous) = (bars[index - i], bars[index - i - 1]);
            input[ReturnDays + i] = 100 * MathF.Log((float)(bar.High / bar.Low));
            // One is added because an imported day can have no trades at all.
            input[ReturnDays + ShapeDays + i] = MathF.Log((bar.Volume + 1f) / (previous.Volume + 1f));
        }
        return input;
    }

    /// <summary>The logarithmic return of the day at <paramref name="index"/>, in percent.</summary>
    public static float Return(IReadOnlyList<Bar> bars, int index) =>
        100 * MathF.Log((float)(bars[index].Close / bars[index - 1].Close));
}
