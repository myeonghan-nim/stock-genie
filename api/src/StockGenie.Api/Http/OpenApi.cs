using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.OpenApi;

namespace StockGenie.Api.Http;

public static class OpenApi
{
    private const string Path = "/openapi.json";

    public static void AddTo(IServiceCollection services) => services.AddOpenApi(options =>
    {
        options.AddOperationTransformer((operation, context, _) =>
        {
            operation.Responses!["default"] = new OpenApiResponse
            {
                Description = "Error",
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/json"] = new() { Schema = new OpenApiSchemaReference(nameof(ErrorResponse), context.Document) },
                },
            };
            return Task.CompletedTask;
        });
        options.AddDocumentTransformer(async (document, context, cancel) =>
        {
            document.AddComponent(nameof(ErrorResponse), await context.GetOrCreateSchemaAsync(typeof(ErrorResponse), cancellationToken: cancel));
            document.Info = new OpenApiInfo { Title = "stock-genie", Version = "1" };
            // It would name whatever address the document was asked from.
            document.Servers = [];
        });
    });

    public static void MapOpenApiDocument(this WebApplication app) => app.MapOpenApi(Path);

    /// <summary>Starts the app on a free local port for a moment, because the document is made from its live routes.</summary>
    public static async Task<string> GenerateAsync()
    {
        var config = new AppConfig("Host=unused", new string('x', 32), 0, System.IO.Path.Combine(AppContext.BaseDirectory, "seed"));
        await using var app = App.Create(config, customize: builder =>
        {
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
        });
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient();
        return await client.GetStringAsync(address + Path) + "\n";
    }
}
