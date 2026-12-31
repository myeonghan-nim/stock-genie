using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Data;
using StockGenie.Api.Http;
using StockGenie.Api.Jobs;
using StockGenie.Api.Market;

namespace StockGenie.Api;

public static class App
{
    public static WebApplication Create(
        AppConfig config, TimeProvider? time = null, Action<WebApplicationBuilder>? customize = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls($"http://*:{config.Port}");
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);

        var services = builder.Services;
        services.AddSingleton(config);
        services.AddSingleton(time ?? TimeProvider.System);
        services.AddDbContext<Db>(options => options.UseNpgsql(config.DatabaseConnection));
        services.AddSingleton(new SeedData(config.SeedDir));
        services.AddScoped<DailyJob>();
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));

        customize?.Invoke(builder);
        var app = builder.Build();

        app.UseErrorResponses();
        app.MapGet("/health", () => new HealthResponse("ok"));
        return app;
    }

    private static void ConfigureJson(JsonSerializerOptions json)
    {
        json.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        json.NumberHandling = JsonNumberHandling.Strict;
        json.RespectNullableAnnotations = true;
        json.RespectRequiredConstructorParameters = true;
        json.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
    }
}

public sealed record HealthResponse(string Status);
