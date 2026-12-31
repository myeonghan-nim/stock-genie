using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using StockGenie.Api.Auth;
using StockGenie.Api.Data;
using StockGenie.Api.Http;
using StockGenie.Api.Import;
using StockGenie.Api.Jobs;
using StockGenie.Api.Market;
using StockGenie.Api.News;
using StockGenie.Api.Portfolios;
using StockGenie.Api.Stocks;

namespace StockGenie.Api;

public static class App
{
    public static WebApplication Create(
        AppConfig config, TimeProvider? time = null, Action<WebApplicationBuilder>? customize = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls($"http://*:{config.Port}");
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
        // Failures reach our own error log as exceptions; these also log harmless probes and taken usernames as errors.
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.None);
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Update", LogLevel.None);
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = 64 * 1024);

        time ??= TimeProvider.System;
        var services = builder.Services;
        services.AddSingleton(config);
        services.AddSingleton(time);
        services.AddDbContext<Db>(options => options.UseNpgsql(config.DatabaseConnection));
        services.AddSingleton<Passwords>();
        services.AddSingleton<LoginLimiter>();
        services.AddSingleton<Tokens>();
        Tokens.AddTo(services, config, time);
        services.AddSingleton(new SeedData(config.SeedDir));
        services.AddScoped<DailyJob>();
        services.AddScoped<PriceImporter>();
        services.AddSingleton(provider =>
        {
            var words = provider.GetRequiredService<SeedData>().ReadSentiment();
            return new Sentiment(words.Good, words.Bad);
        });
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));
        OpenApi.AddTo(services);

        customize?.Invoke(builder);
        var app = builder.Build();

        app.UseErrorResponses();
        app.UseAuthentication();
        app.UseAuthorization();
        // Tagged, or the document would name the program that runs it, which differs in tests.
        app.MapGet("/health", () => new HealthResponse("ok")).WithTags("Health");
        app.MapAuth();
        app.MapStocks();
        app.MapNews();
        app.MapPortfolios();
        app.MapOpenApiDocument();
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
