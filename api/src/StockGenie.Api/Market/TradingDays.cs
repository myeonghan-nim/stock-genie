namespace StockGenie.Api.Market;

/// <summary>Monday to Friday, without public holidays. A day counts once its market has closed.</summary>
public static class TradingDays
{
    // Korea keeps one offset all year, so no time zone database is needed.
    public static readonly TimeSpan KoreaOffset = TimeSpan.FromHours(9);
    private static readonly TimeOnly MarketClose = new(16, 0);

    public static DateOnly LastClosed(DateTimeOffset now)
    {
        var korea = now.ToOffset(KoreaOffset);
        var day = DateOnly.FromDateTime(korea.DateTime);
        if (TimeOnly.FromDateTime(korea.DateTime) < MarketClose)
            day = day.AddDays(-1);
        while (!IsTradingDay(day))
            day = day.AddDays(-1);
        return day;
    }

    public static DateOnly Next(DateOnly day)
    {
        do
            day = day.AddDays(1);
        while (!IsTradingDay(day));
        return day;
    }

    /// <summary>Both ends included.</summary>
    public static IEnumerable<DateOnly> Between(DateOnly from, DateOnly to)
    {
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (IsTradingDay(day))
                yield return day;
        }
    }

    public static DateOnly MondayOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    private static bool IsTradingDay(DateOnly day) => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
}
