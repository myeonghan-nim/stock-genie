using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace StockGenie.Tests;

public sealed class ContractTests(TestDatabases databases)
{
    private static readonly HashSet<string> Public =
    [
        "GET /health", "GET /openapi.json", "POST /auth/signup", "POST /auth/login",
        "GET /markets", "GET /stocks", "GET /stocks/{code}", "GET /stocks/{code}/chart", "GET /news",
    ];

    [Fact]
    public async Task The_committed_document_matches_the_code()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateEmptyAsync());

        var current = await app.Client.GetStringAsync("/openapi.json", TestContext.Current.CancellationToken);

        // When this fails: dotnet run --project src/StockGenie.Api -- openapi
        Assert.Equal(await File.ReadAllTextAsync(DocumentPath(), TestContext.Current.CancellationToken), current + "\n");
    }

    [Fact]
    public void No_response_has_a_password_field()
    {
        var document = JsonDocument.Parse(File.ReadAllText(DocumentPath())).RootElement;
        var responses = document.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject())
            .Select(operation => operation.Value.GetProperty("responses"));

        var names = new HashSet<string>();
        var seen = new HashSet<string>();
        foreach (var response in responses)
            Collect(response);

        Assert.Contains("profit_rate", names);
        Assert.DoesNotContain(names, name => name.Contains("password", StringComparison.OrdinalIgnoreCase));

        void Collect(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                    Collect(item);
            }
            else if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    names.Add(property.Name);
                    if (property.Name == "$ref" && seen.Add(property.Value.GetString()!))
                        Collect(document.GetProperty("components").GetProperty("schemas").GetProperty(property.Value.GetString()!.Split('/')[^1]));
                    Collect(property.Value);
                }
            }
        }
    }

    [Fact]
    public async Task Every_route_that_is_not_public_needs_a_token()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateEmptyAsync());
        var routes = app.Server.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .SelectMany(e => e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods, (e, method) => $"{method} {Pattern(e)}")
            .Where(route => !route.StartsWith("HEAD "))
            .ToList();

        Assert.Superset(Public, routes.ToHashSet());
        var closed = routes.Where(route => !Public.Contains(route)).ToList();
        Assert.Equal(11, closed.Count);
        foreach (var route in closed.Select(r => r.Split(' ')))
        {
            var path = route[1].Replace("{id:int}", "1").Replace("{name}", "x");
            (await app.SendAsync(new HttpMethod(route[0]), path)).IsError(401, "unauthorized");
        }
    }

    private static string Pattern(RouteEndpoint endpoint) => "/" + endpoint.RoutePattern.RawText!.TrimStart('/');

    private static string DocumentPath([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "openapi.json");
}
