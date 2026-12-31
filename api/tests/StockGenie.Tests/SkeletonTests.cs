using System.Net;
using StockGenie.Api;

namespace StockGenie.Tests;

public sealed class SkeletonTests(TestDatabases databases)
{
    [Fact]
    public async Task Health_answers_and_unknown_paths_and_methods_get_error_bodies()
    {
        await using var app = await TestApp.StartAsync(await databases.CreateEmptyAsync());

        var (status, body) = await app.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("ok", body.GetProperty("status").GetString());

        (await app.GetAsync("/nowhere")).IsError(404, "not_found");
        (await app.SendAsync(HttpMethod.Delete, "/health")).IsError(405, "method_not_allowed");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0123456789012345678901234567890")]
    public void Serving_needs_a_secret_of_32_bytes(string? secret)
    {
        string? Read(string name) => name switch { "DATABASE_CONNECTION" => "Host=db", "JWT_SECRET" => secret, _ => null };

        Assert.Throws<ConfigException>(() => AppConfig.FromEnvironment(Read, needsSecret: true));
        Assert.Equal(8080, AppConfig.FromEnvironment(Read, needsSecret: false).Port);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("70000")]
    public void A_wrong_port_is_refused(string port)
    {
        string? Read(string name) => name switch { "DATABASE_CONNECTION" => "Host=db", "PORT" => port, _ => null };

        Assert.Throws<ConfigException>(() => AppConfig.FromEnvironment(Read, needsSecret: false));
    }

    [Fact]
    public async Task Serve_without_a_secret_stops_with_an_error()
    {
        Environment.SetEnvironmentVariable("DATABASE_CONNECTION", "Host=unused");
        Environment.SetEnvironmentVariable("JWT_SECRET", null);

        // Limited, because a server that does start would run forever.
        var code = await Task.Run(() => typeof(App).Assembly.EntryPoint!.Invoke(null, [new[] { "serve" }]), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        Assert.Equal(1, code);
    }
}
