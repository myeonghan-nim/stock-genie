using Microsoft.EntityFrameworkCore;
using StockGenie.Api;
using StockGenie.Api.Data;
using StockGenie.Api.Http;
using StockGenie.Api.Import;
using StockGenie.Api.Jobs;
using StockGenie.Api.Market;

const string Usage = "Usage: StockGenie.Api serve | seed | import <folder> | openapi";

try
{
    switch (args)
    {
        case ["serve"]:
            await using (var app = App.Create(
                Config(needsSecret: true),
                customize: builder => builder.Services.AddHostedService<DailyWorker>()))
            {
                await MigrateAsync(app.Services);
                await app.RunAsync();
            }
            return 0;
        case ["seed"]:
            await RunAsync(async services =>
            {
                await services.GetRequiredService<SeedData>().LoadAsync(services.GetRequiredService<Db>());
                await services.GetRequiredService<DailyJob>().RunAsync();
            });
            return 0;
        case ["import", var directory]:
            await RunAsync(async services =>
            {
                var result = await services.GetRequiredService<PriceImporter>().RunAsync(directory);
                Console.WriteLine($"종목 {result.Stocks}개, 시세 {result.Prices}건, 환율 {result.Rates}건을 넣고 예측 {result.Predictions}건을 만들었습니다.");
            });
            return 0;
        case ["openapi"]:
            await File.WriteAllTextAsync("openapi.json", await OpenApi.GenerateAsync());
            return 0;
        default:
            Console.Error.WriteLine(Usage);
            return 2;
    }
}
catch (Exception e) when (e is ConfigException or ImportException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

static AppConfig Config(bool needsSecret) =>
    AppConfig.FromEnvironment(Environment.GetEnvironmentVariable, needsSecret);

static async Task MigrateAsync(IServiceProvider services)
{
    await using var scope = services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<Db>().Database.MigrateAsync();
}

static async Task RunAsync(Func<IServiceProvider, Task> command)
{
    await using var app = App.Create(Config(needsSecret: false));
    await MigrateAsync(app.Services);
    await using var scope = app.Services.CreateAsyncScope();
    await command(scope.ServiceProvider);
}
