using StockGenie.Api.Market;

namespace StockGenie.Api.Jobs;

/// <summary>Runs the daily job at start and then every day shortly after the market closes in Korea.</summary>
public sealed class DailyWorker(IServiceScopeFactory scopes, TimeProvider time, ILogger<DailyWorker> logger)
    : BackgroundService
{
    private static readonly TimeOnly RunAt = new(16, 10);

    protected override async Task ExecuteAsync(CancellationToken cancel)
    {
        while (true)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<DailyJob>().RunAsync(cancel);
            }
            catch (Exception e) when (!cancel.IsCancellationRequested)
            {
                logger.LogError(e, "Daily job failed; the next run will fill in what is missing");
            }
            await Task.Delay(DelayUntilNextRun(time.GetUtcNow()), time, cancel);
        }
    }

    public static TimeSpan DelayUntilNextRun(DateTimeOffset now)
    {
        var wait = RunAt.ToTimeSpan() - now.ToOffset(TradingDays.KoreaOffset).TimeOfDay;
        return wait > TimeSpan.Zero ? wait : wait + TimeSpan.FromDays(1);
    }
}
