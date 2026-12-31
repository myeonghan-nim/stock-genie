using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StockGenie.Api.Data;

namespace StockGenie.Api.Auth;

public sealed class Tokens(AppConfig config, TimeProvider time)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);
    private static readonly JsonWebTokenHandler Handler = new() { SetDefaultTimesOnTokenCreation = false };

    /// <summary>
    /// When the account was made. A new database hands out the same user numbers again,
    /// so the number alone could open the account of someone who signed up later.
    /// </summary>
    private const string AccountMadeAt = "account_made_at";

    public string Create(User user)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return Handler.CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(AccountMadeAt, Stamp(user.CreatedAt)),
            ]),
            IssuedAt = now,
            Expires = now + Lifetime,
            SigningCredentials = new SigningCredentials(Key(config), SecurityAlgorithms.HmacSha256),
        });
    }

    // PostgreSQL keeps microseconds; a time that has not been stored yet is finer than that.
    private static string Stamp(DateTimeOffset time) => (time.UtcTicks / TimeSpan.TicksPerMicrosecond).ToString();

    private static SymmetricSecurityKey Key(AppConfig config) => new(Encoding.UTF8.GetBytes(config.JwtSecret));

    public static void AddTo(IServiceCollection services, AppConfig config, TimeProvider time)
    {
        services.AddAuthorization();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                IssuerSigningKey = Key(config),
                LifetimeValidator = (_, expires, _, _) => expires > time.GetUtcNow().UtcDateTime,
            };
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var db = context.HttpContext.RequestServices.GetRequiredService<Db>();
                    var id = context.Principal!.UserId();
                    var madeAt = await db.Users.Where(u => u.Id == id).Select(u => (DateTimeOffset?)u.CreatedAt)
                        .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
                    if (madeAt is null || Stamp(madeAt.Value) != context.Principal!.FindFirstValue(AccountMadeAt))
                        context.Fail("Unknown user.");
                },
            };
        });
    }
}

public static class PrincipalExtensions
{
    public static int UserId(this ClaimsPrincipal principal) =>
        int.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
