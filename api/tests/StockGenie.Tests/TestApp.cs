using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using StockGenie.Api;
using StockGenie.Api.Data;

namespace StockGenie.Tests;

/// <summary>The whole API on its own database, called without opening a port.</summary>
public sealed class TestApp : IAsyncDisposable
{
    /// <summary>A Wednesday, one hour after the market closed in Korea.</summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 30, 17, 0, 0, TimeSpan.FromHours(9));

    public const string Secret = "test-secret-test-secret-test-secret";

    private readonly string _connection;

    private TestApp(string connection, WebApplication server, FakeTimeProvider time)
    {
        _connection = connection;
        Server = server;
        Time = time;
        Client = server.GetTestClient();
    }

    public WebApplication Server { get; }
    public FakeTimeProvider Time { get; }
    public HttpClient Client { get; }

    public static async Task<TestApp> StartAsync(string connection)
    {
        var time = new FakeTimeProvider(Now.ToUniversalTime());
        var config = new AppConfig(connection, Secret, 0, Path.Combine(AppContext.BaseDirectory, "seed"));
        var server = App.Create(config, time, builder =>
        {
            builder.WebHost.UseTestServer();
            builder.Logging.SetMinimumLevel(LogLevel.Critical);
        });
        await server.StartAsync();
        return new TestApp(connection, server, time);
    }

    public Db OpenDb() => TestDatabases.Open(_connection);

    public async Task<(HttpStatusCode Status, JsonElement Body)> SendAsync(
        HttpMethod method, string path, object? body = null, string? token = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (token is not null)
            request.Headers.Authorization = new("Bearer", token);
        using var response = await Client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement);
    }

    public Task<(HttpStatusCode Status, JsonElement Body)> GetAsync(string path, string? token = null) =>
        SendAsync(HttpMethod.Get, path, token: token);

    /// <returns>The new user's token.</returns>
    public async Task<string> SignUpAsync(string username = "tester")
    {
        var (status, body) = await SendAsync(HttpMethod.Post, "/auth/signup", new { username, password = "password-1" });
        Assert.Equal(HttpStatusCode.OK, status);
        return body.Text("token");
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Server.DisposeAsync();
    }
}

public static class ResponseAssertions
{
    public static void IsError(this (HttpStatusCode Status, JsonElement Body) response, int status, string code)
    {
        Assert.Equal((status, code), ((int)response.Status, response.Body.GetProperty("error").GetProperty("code").GetString()));
        Assert.NotEmpty(response.Body.GetProperty("error").GetProperty("message").GetString()!);
    }
}

public static class JsonReading
{
    public static string Text(this JsonElement body, string name) => body.GetProperty(name).GetString()!;

    public static decimal Number(this JsonElement body, string name) => body.GetProperty(name).GetDecimal();
}
