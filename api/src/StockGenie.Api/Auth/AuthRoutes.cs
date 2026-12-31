using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StockGenie.Api.Data;
using StockGenie.Api.Http;

namespace StockGenie.Api.Auth;

public sealed record Credentials(string Username, string Password);

public sealed record TokenResponse(string Token);

public sealed record MeResponse(string Username);

public static partial class AuthRoutes
{
    public static void MapAuth(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/auth/signup", SignUpAsync);
        routes.MapPost("/auth/login", LogInAsync);
        routes.MapGet("/me", GetMeAsync).RequireAuthorization();
    }

    private static async Task<TokenResponse> SignUpAsync(
        Credentials body, Db db, Passwords passwords, Tokens tokens, TimeProvider time, CancellationToken cancel)
    {
        var username = body.Username.ToLowerInvariant();
        if (!UsernamePattern().IsMatch(username))
            throw ApiException.Invalid("아이디는 영문 소문자, 숫자, 밑줄로 4자에서 20자까지 적어 주세요.");
        if (body.Password.Length is < 8 or > 128)
            throw ApiException.Invalid("비밀번호는 8자에서 128자까지 적어 주세요.");

        var user = new User { Username = username, PasswordHash = passwords.Hash(body.Password), CreatedAt = time.GetUtcNow() };
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancel);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw ApiException.Conflict("이미 있는 아이디입니다.");
        }
        return new TokenResponse(tokens.Create(user.Id));
    }

    private static async Task<TokenResponse> LogInAsync(
        Credentials body, Db db, Passwords passwords, Tokens tokens, LoginLimiter limiter, CancellationToken cancel)
    {
        var username = body.Username.ToLowerInvariant();
        // Checked first so that made-up names cannot fill the limiter's memory or reach the database.
        if (!UsernamePattern().IsMatch(username))
            throw WrongCredentials();
        if (!limiter.TryBegin(username))
            throw ApiException.TooManyRequests("로그인을 여러 번 틀렸습니다. 15분 뒤에 다시 시도해 주세요.");

        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Username == username, cancel);
        if (!passwords.Verify(user, body.Password))
            throw WrongCredentials();

        limiter.Succeeded(username);
        return new TokenResponse(tokens.Create(user!.Id));
    }

    private static ApiException WrongCredentials() => ApiException.Unauthorized("아이디나 비밀번호가 맞지 않습니다.");

    private static async Task<MeResponse> GetMeAsync(ClaimsPrincipal principal, Db db, CancellationToken cancel)
    {
        var id = principal.UserId();
        return new MeResponse(await db.Users.Where(u => u.Id == id).Select(u => u.Username).SingleAsync(cancel));
    }

    [GeneratedRegex(@"\A[a-z0-9_]{4,20}\z")]
    private static partial Regex UsernamePattern();
}
