using Microsoft.EntityFrameworkCore;
using StockGenie.Api;
using StockGenie.Api.Data;

const string Usage = "Usage: StockGenie.Api serve";

try
{
    switch (args)
    {
        case ["serve"]:
            await using (var app = App.Create(Config(needsSecret: true)))
            {
                await MigrateAsync(app);
                await app.RunAsync();
            }
            return 0;
        default:
            Console.Error.WriteLine(Usage);
            return 2;
    }
}
catch (ConfigException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

static AppConfig Config(bool needsSecret) =>
    AppConfig.FromEnvironment(Environment.GetEnvironmentVariable, needsSecret);

static async Task MigrateAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<Db>().Database.MigrateAsync();
}
