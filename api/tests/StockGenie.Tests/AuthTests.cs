using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace StockGenie.Tests;

public sealed class AuthTests(TestDatabases databases)
{
    [Fact]
    public async Task Signing_up_and_logging_in_give_a_working_token()
    {
        await using var app = await StartAsync();

        var signup = await app.SendAsync(HttpMethod.Post, "/auth/signup", new { username = "New_User1", password = "password-1" });
        var login = await LogInAsync(app, "NEW_user1", "password-1");

        foreach (var token in new[] { signup.Body.Text("token"), login.Body.Text("token") })
            Assert.Equal("new_user1", (await app.GetAsync("/me", token)).Body.Text("username"));
        (await app.GetAsync("/me")).IsError(401, "unauthorized");
    }

    [Theory]
    [InlineData("abc", "password-1")]
    [InlineData("a_name_longer_than_20", "password-1")]
    [InlineData("한글아이디", "password-1")]
    [InlineData("name\n", "password-1")]
    [InlineData("tester", "short-1")]
    public async Task Names_and_passwords_outside_the_rules_are_invalid(string username, string password)
    {
        await using var app = await StartAsync();

        (await app.SendAsync(HttpMethod.Post, "/auth/signup", new { username, password })).IsError(422, "validation");
    }

    [Fact]
    public async Task A_malformed_body_is_a_bad_request()
    {
        await using var app = await StartAsync();

        (await app.SendAsync(HttpMethod.Post, "/auth/signup", new { username = "tester" })).IsError(400, "bad_request");
        (await app.SendAsync(HttpMethod.Post, "/auth/signup", new { username = (string?)null, password = "password-1" })).IsError(400, "bad_request");
        (await app.SendAsync(HttpMethod.Post, "/auth/signup", new { username = 1234, password = "password-1" })).IsError(400, "bad_request");
        (await app.SendAsync(HttpMethod.Post, "/auth/signup")).IsError(400, "bad_request");
    }

    [Fact]
    public async Task Of_ten_equal_signups_at_once_one_succeeds()
    {
        await using var app = await StartAsync();

        var answers = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            app.SendAsync(HttpMethod.Post, "/auth/signup", new { username = "tester", password = "password-1" })));

        Assert.Single(answers, a => a.Status == HttpStatusCode.OK);
        Assert.All(answers.Where(a => a.Status != HttpStatusCode.OK), a => a.IsError(409, "conflict"));
    }

    [Fact]
    public async Task An_unknown_name_and_a_wrong_password_look_the_same()
    {
        await using var app = await StartAsync();
        await app.SignUpAsync();

        var wrong = await LogInAsync(app, "tester", "password-2");
        var unknown = await LogInAsync(app, "nobody", "password-2");

        wrong.IsError(401, "unauthorized");
        Assert.Equal((wrong.Status, wrong.Body.GetRawText()), (unknown.Status, unknown.Body.GetRawText()));
    }

    [Fact]
    public async Task Five_wrong_passwords_close_the_name_for_fifteen_minutes()
    {
        await using var app = await StartAsync();
        await app.SignUpAsync();
        await app.SignUpAsync("other");

        // Sent together: none may slip past the limit.
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => LogInAsync(app, "tester", "password-2")));
        Assert.Equal(5, answers.Count(a => a.Status == HttpStatusCode.Unauthorized));
        Assert.Equal(3, answers.Count(a => a.Status == HttpStatusCode.TooManyRequests));

        (await LogInAsync(app, "TESTER", "password-1")).IsError(429, "too_many_requests");
        Assert.Equal(HttpStatusCode.OK, (await LogInAsync(app, "other", "password-1")).Status);

        app.Time.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(HttpStatusCode.OK, (await LogInAsync(app, "tester", "password-1")).Status);
    }

    [Fact]
    public async Task A_token_ends_after_twelve_hours()
    {
        await using var app = await StartAsync();
        var token = await app.SignUpAsync();

        app.Time.Advance(TimeSpan.FromHours(12) - TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.OK, (await app.GetAsync("/me", token)).Status);
        app.Time.Advance(TimeSpan.FromSeconds(1));
        (await app.GetAsync("/me", token)).IsError(401, "unauthorized");
    }

    [Fact]
    public async Task A_changed_token_and_the_token_of_a_missing_user_are_refused()
    {
        await using var app = await StartAsync();
        var token = await app.SignUpAsync();
        var parts = token.Split('.');
        // {"alg":"none"}
        (await app.GetAsync("/me", $"eyJhbGciOiJub25lIn0.{parts[1]}.")).IsError(401, "unauthorized");
        (await app.GetAsync("/me", $"{parts[0]}.{parts[1]}.{new string('A', parts[2].Length)}")).IsError(401, "unauthorized");
        (await app.GetAsync("/me", "nonsense")).IsError(401, "unauthorized");

        await using var db = app.OpenDb();
        await db.Users.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        (await app.GetAsync("/me", token)).IsError(401, "unauthorized");
    }

    [Fact]
    public async Task An_old_token_does_not_open_the_account_that_got_its_number_in_a_new_database()
    {
        string old;
        await using (var before = await StartAsync())
            old = await before.SignUpAsync("first");

        await using var app = await StartAsync();
        app.Time.Advance(TimeSpan.FromSeconds(1));
        var token = await app.SignUpAsync("second");

        Assert.Equal("second", (await app.GetAsync("/me", token)).Body.Text("username"));
        (await app.GetAsync("/me", old)).IsError(401, "unauthorized");
    }

    [Fact]
    public async Task Logging_in_correctly_many_times_never_closes_the_name()
    {
        await using var app = await StartAsync();
        await app.SignUpAsync();

        for (var i = 0; i < 8; i++)
            Assert.Equal(HttpStatusCode.OK, (await LogInAsync(app, "tester", "password-1")).Status);
    }

    private async Task<TestApp> StartAsync() => await TestApp.StartAsync(await databases.CreateEmptyAsync());

    private static Task<(HttpStatusCode Status, JsonElement Body)> LogInAsync(TestApp app, string username, string password) =>
        app.SendAsync(HttpMethod.Post, "/auth/login", new { username, password });
}
